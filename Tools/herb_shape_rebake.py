#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
약초 40종 GLB 재베이크 — nature 풀/식물 10원본 × 4속성색 hue 재매핑 파생 GLB 생성
===============================================================================
원본 10종 (/mnt/c/Unity/code/Assets/새로운 glb/nature/)의 baseColorTexture에
속성 밴드 hue 재매핑을 적용해 a1~a10 / p1~p10 / m1~m10 / h1~h10 GLB를
/mnt/c/Unity/code/Assets/Resources/Models/UserProvided/ 에 덮어쓴다.
파일명 동일 유지 → Unity 코드/meta 수정 0건.

재매핑 레시피 (POC 검증분, PIL HSV H축 0~255):
  - 선택 마스크: H∈[55,140] & S>20 (녹색 계열 픽셀만)
      → H를 대상 밴드 hue로 교체, S×1.15+15 (255 clip), V×1.25 (255 clip)
  - 마스크 외 픽셀: hue 유지, V×1.15 (아이콘 가독성용 전역 밝기 상향)
  - 알파 채널 보존, 텍스처 최대 변 1024 리사이즈(LANCZOS)
  - baseColorTexture 참조 이미지만 재매핑, 나머지 이미지는 원본 그대로 복사

[162-2차 회귀 수리] 밴드별 고유 지오메트리 morph 추가:
  - 기존에는 4밴드(A/P/M/H)가 같은 10원본에 hue만 다르게 재매핑되어 지오메트리가
    밴드 간 동일 → HerbShape_MeshBounds_AllFortyUnique 실패 ("M1 == A1" 등 20쌍 중복,
    서명 유니크 10/40).
  - Tools/derivative_shape.py의 apply_shape 로직(POSITION 변형: length_scale z축 승수,
    width_scale x/y 승수, twist_deg, taper_top, bend, spread, pinch, bulb)을 복제해
    적용한다. 단, 원본 nature GLB는 높이축이 Y(Y-up, y∈[0,높이])인 반면 apply_shape는
    길이축=Z 전제이므로 축 매핑 복제(z→y 높이축, x/y→x/z 반경축, 트위스트 축 Z→Y)만
    적용하고 수학 공식은 동일 유지. derivative_shape.find_position은 import 재사용.
  - morph 설계: 결정론 배분 — idx 1~10 기본 변화 + 밴드 단계 오프셋(A=0, P=+1, M=+2,
    H=+3) → 길이/폭/테이퍼/트위스트 조합이 40개 모두 상이. 변형폭은 미묘한 수준으로
    유지해 실루엣 10종 인지성 보존.
  - 자체 검증: 40종 GLB 작성 전/후 bounds(h,w) 서명(Unity 계약 규약: h=s.y,
    w=max(s.x,s.z), F4 정규화)을 계산해 유니크 assert — 충돌 시 길이/폭 결정론
    재조정(상한 40회, 무한반복 없음).
  - hue 재매핑/밝기 레시피는 기존 스크립트 그대로 (이번 수리는 지오메트리만 추가).
"""
import copy
import io
import json
import math
import os
import shutil
import struct
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import derivative_shape as dshape  # noqa: E402  기존 형태 유지 도구 (find_position 재사용)

NATURE_DIR = '/mnt/c/Unity/code/Assets/새로운 glb/nature'
OUT_DIR = '/mnt/c/Unity/code/Assets/Resources/Models/UserProvided'
BACKUP_DIR = '/mnt/c/Unity/code/TestOutput/herb_rebake_backup'
REPORT_PATH = '/mnt/c/Unity/code/TestOutput/herb_rebake_bake_report.txt'
MAX_EDGE = 1024
MAX_NUDGE = 40  # 서명 충돌 재조정 상한 (무한반복 방지)

# idx 1~10 순서 고정 (주의: 10번은 angular- 접두 없음)
SOURCES = [
    'angular-common-nature-broad-blade-grass-clump-streamline-normal.glb',
    'angular-common-nature-tufted-meadow-grass-patch-heritage-normal.glb',
    'angular-common-nature-dry-prairie-grass-tuft-streamline-normal.glb',
    'angular-common-nature-broad-fern-clump-streamline-normal.glb',
    'angular-common-nature-fern-patch-full.glb',
    'angular-common-nature-bluebell-flower-cluster-heritage-normal.glb',
    'angular-common-nature-flowering-daisy-clump-streamline-normal.glb',
    'angular-common-nature-tulip-flower-clump-cottage-normal.glb',
    'angular-common-nature-berry-bush-heritage-normal.glb',
    'common-nature-hanging-vine-root-clump-cottage-normal.glb',
]

# 속성 접두(소문자 파일명) → 대상 hue (PIL HSV H축 0~255)
ATTRS = [
    ('a', 253),  # A 공격성 = 적
    ('p', 149),  # P 물리성 = 청
    ('m', 202),  # M 정신성 = 보라
    ('h', 85),   # H 회복성 = 녹
]

# 밴드 지오메트리 morph 단계 오프셋 (요구사항: A=0, P=+1, M=+2, H=+3)
BAND_STEP = {'a': 0, 'p': 1, 'm': 2, 'h': 3}

MASK_H_LO, MASK_H_HI, MASK_S_MIN = 55, 140, 20
S_GAIN, S_ADD = 1.15, 15
V_IN_GAIN, V_OUT_GAIN = 1.25, 1.15

anomalies = []


def note(msg):
    anomalies.append(msg)
    print('  [주의]', msg)


def parse_glb(path):
    data = open(path, 'rb').read()
    magic, ver, ln = struct.unpack('<III', data[:12])
    if magic != 0x46546C67:
        raise ValueError(f'not glTF: {path}')
    off, js, bin_ = 12, None, None
    while off < ln:
        clen, ctype = struct.unpack('<II', data[off:off + 8])
        ch = data[off + 8:off + 8 + clen]
        if ctype == 0x4E4F534A:
            js = json.loads(ch.decode('utf-8'))
        elif ctype == 0x004E4942:
            bin_ = ch
        off += 8 + clen
    return js, bin_


def get_image_bytes(js, bin_, img):
    """이미지 1장의 원본 바이트와 포맷 반환 (bufferView 임베드 전제, uri는 예외)"""
    if 'uri' in img:
        raise ValueError('external-uri image not supported')
    bv = js['bufferViews'][img['bufferView']]
    off = bv.get('byteOffset', 0)
    return bytes(bin_[off:off + bv['byteLength']])


def collect_roles(js):
    """image index → 'basecolor' | 'other' 역할 분류 (+참조 경로 수집)"""
    images = js.get('images', [])
    textures = js.get('textures', [])
    roles = {i: 'other' for i in range(len(images))}
    refs = []  # (material_idx, image_idx)
    for mi, mat in enumerate(js.get('materials', [])):
        pbr = mat.get('pbrMetallicRoughness', {})
        bct = pbr.get('baseColorTexture')
        if bct is None:
            continue
        tex = textures[bct['index']]
        src = tex.get('source')
        if src is None and 'extensions' in tex:
            src = tex['extensions'].get('KHR_texture_basisu', {}).get('source')
        if src is None:
            note(f'material#{mi}: baseColorTexture에 source 없음 (스킵)')
            continue
        roles[src] = 'basecolor'
        refs.append((mi, src))
    return roles, refs


def remap_texture(raw, target_h):
    """hue 재매핑 + 최대변 1024 리사이즈. 반환: (새 바이트, 원본px, 결과px, 포맷)"""
    im = Image.open(io.BytesIO(raw))
    fmt = im.format or 'PNG'
    orig_px = im.size
    w, h = im.size
    m = max(w, h)
    if m > MAX_EDGE:
        r = MAX_EDGE / m
        im = im.resize((max(1, round(w * r)), max(1, round(h * r))), Image.LANCZOS)
    rgba = im.convert('RGBA')
    hsv = np.array(rgba.convert('HSV'), dtype=np.int16)
    H, S, V = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    mask = (H >= MASK_H_LO) & (H <= MASK_H_HI) & (S > MASK_S_MIN)
    H2 = np.where(mask, target_h, H)
    S2 = np.where(mask, np.clip(S * S_GAIN + S_ADD, 0, 255), S)
    V2 = np.where(mask, np.clip(V * V_IN_GAIN, 0, 255), np.clip(V * V_OUT_GAIN, 0, 255))
    hsv2 = np.stack([H2, S2, V2], axis=-1).astype(np.uint8)
    rgb = Image.fromarray(hsv2, mode='HSV').convert('RGB')
    out = Image.new('RGBA', rgba.size)
    out.paste(rgb, (0, 0), rgba.split()[3])  # 알파 채널 보존
    buf = io.BytesIO()
    if fmt == 'JPEG':
        out.convert('RGB').save(buf, format='JPEG', quality=90)  # 알파 없는 원포맷 유지
    else:
        out.save(buf, format='PNG', optimize=True)
    return buf.getvalue(), orig_px, out.size, fmt


def write_glb(js, bin_, image_map, dst):
    """bufferView 스캔 재구축 writer (POC 검증 로직). image_map: {bv_idx: new_bytes}"""
    if len(js.get('buffers', [])) != 1:
        raise ValueError(f'multi-buffer unsupported: {dst}')
    buf = bytearray()
    for i, bv in enumerate(js['bufferViews']):
        off0 = bv.get('byteOffset', 0)
        chunk = image_map.get(i) or bytes(bin_[off0:off0 + bv['byteLength']])
        bv['byteOffset'] = len(buf)
        bv['byteLength'] = len(chunk)
        buf += chunk
        while len(buf) % 4:
            buf += b'\x00'
    js['buffers'][0]['byteLength'] = len(buf)
    json_bytes = json.dumps(js, separators=(',', ':')).encode('utf-8')
    while len(json_bytes) % 4:
        json_bytes += b' '
    bin_chunk = bytes(buf)
    while len(bin_chunk) % 4:
        bin_chunk += b'\x00'
    total = 12 + 8 + len(json_bytes) + 8 + len(bin_chunk)
    with open(dst, 'wb') as f:
        f.write(struct.pack('<III', 0x46546C67, 2, total))
        f.write(struct.pack('<II', len(json_bytes), 0x4E4F534A))
        f.write(json_bytes)
        f.write(struct.pack('<II', len(bin_chunk), 0x004E4942))
        f.write(bin_chunk)


def ensure_backup():
    """덮어쓰기 전 기존 40종 GLB 백업 보증 (없으면 생성) — 기존 백업은 절대 건드리지 않음"""
    os.makedirs(BACKUP_DIR, exist_ok=True)
    missing = []
    for prefix, _ in ATTRS:
        for i in range(1, 11):
            name = f'{prefix}{i}.glb'
            src = os.path.join(OUT_DIR, name)
            dst = os.path.join(BACKUP_DIR, name)
            if os.path.isfile(src) and not os.path.isfile(dst):
                shutil.copy2(src, dst)
                missing.append(name)
    if missing:
        print(f'백업 신규 복사 {len(missing)}개: {missing[:3]}...')
    n = sum(1 for x in os.listdir(BACKUP_DIR) if x.endswith('.glb'))
    if n < 40:
        raise RuntimeError(f'백업 불완전: {n}/40 — 중단')
    print(f'백업 확인: {BACKUP_DIR} ({n}개)')


# ===================== [162-2차 수리] 밴드별 고유 지오메트리 morph =====================

def iter_position_accessors(js):
    """모든 mesh primitive의 POSITION accessor 나열 (본 프로젝트 원본은 단일 prim)"""
    for mesh in js.get('meshes', []):
        for prim in mesh.get('primitives', []):
            ca = prim.get('attributes', {}).get('POSITION')
            if ca is not None:
                yield ca, js['accessors'][ca]


def morph_params(idx, step):
    """결정론 morph 배분 — idx 1~10 기본 변화 + 밴드 단계(step 0~3) 오프셋.
    길이/폭/테이퍼/트위스트 조합이 40종 모두 상이 → bounds(h,w) 서명 유니크.
    실루엣 인지성 유지 범위: 길이 1.035~1.485, 폭 0.780~1.068,
    테이퍼(상단) 0.058~0.166, 트위스트 0.9~15.6° (모두 미묘한 변형)."""
    return dict(
        length_scale=round(1.0 + 0.035 * idx + 0.045 * step, 4),
        width_scale=round(1.0 - 0.022 * idx + 0.030 * step, 4),
        taper_top=round(0.05 + 0.008 * idx + 0.012 * step, 4),
        twist_deg=round(0.9 * idx + 2.2 * step, 3),
        bend=0.0, spread=0.0, pinch=0.0, bulb=0.0,
    )


def nudge_params(params, k):
    """서명 충돌 시 결정론 재조정 (k번째 시도) — 길이/폭을 소폭 밀어냄. 상한 MAX_NUDGE."""
    p = dict(params)
    p['length_scale'] = round(params['length_scale'] + 0.004 * k, 4)
    p['width_scale'] = round(params['width_scale'] + 0.0025 * k, 4)
    return p


def apply_shape_yup(js, bin_chunk, params):
    """POSITION 정점 변형(모든 mesh primitive) + accessor min/max 갱신.
    derivative_shape.apply_shape 로직 복제 — 원본 nature GLB는 높이축=Y(Y-up)이므로
    축 매핑만 조정(z→y 높이축 / x,y→x,z 반경축 / 트위스트 축 Z→Y), 수학 공식은 동일:
      length_scale : y 승수 (높이축)
      width_scale  : x/z 승수 (반경)
      taper_top    : 상단 반경 축소 radial×(1-taper×t)
      twist_deg    : y 기반 Y축 회전(최대각, t×angle)
      bend         : x += bend×t²
      spread       : 상단 반경 확장 radial×(1+spread×t²)
      pinch        : 중간 좁힘 radial×(1-pinch×sin(πt))
      bulb         : 중간 볼록 radial×(1+bulb×sin(πt))
    t = (y - ymin)/(ymax - ymin)  (0=밑동, 1=꼭대기)
    반환: 적용한 accessor 수."""
    length = params.get('length_scale', 1.0)
    width = params.get('width_scale', 1.0)
    taper = params.get('taper_top', 0.0)
    twist = math.radians(params.get('twist_deg', 0.0))
    bend = params.get('bend', 0.0)
    spread = params.get('spread', 0.0)
    pinch = params.get('pinch', 0.0)
    bulb = params.get('bulb', 0.0)

    touched = 0
    for _ca, acc in iter_position_accessors(js):
        assert acc['type'] == 'VEC3' and acc['componentType'] == 5126, \
            f'지원 형식 아님: {acc["type"]}/{acc["componentType"]}'
        bv = js['bufferViews'][acc['bufferView']]
        assert not bv.get('byteStride'), 'interleaved bufferView 미지원'
        base = bv.get('byteOffset', 0)
        n = acc['count']

        ymin = min(acc['min'][1], acc['max'][1])
        ymax = max(acc['min'][1], acc['max'][1])
        yspan = (ymax - ymin) or 1.0

        nmin = [float('inf')] * 3
        nmax = [float('-inf')] * 3
        for i in range(n):
            o = base + i * 12
            x, y, z = struct.unpack_from('<fff', bin_chunk, o)
            t = (y - ymin) / yspan  # 0=밑동(ymin), 1=꼭대기(ymax)
            radial = width * (1.0 - taper * t) * (1.0 + spread * t * t)
            if pinch > 0.0:
                radial *= (1.0 - pinch * math.sin(math.pi * t))
            if bulb > 0.0:
                radial *= (1.0 + bulb * math.sin(math.pi * t))
            x *= radial
            z *= radial
            y *= length
            if twist != 0.0:
                a = twist * t
                c_, s_ = math.cos(a), math.sin(a)
                x, z = x * c_ - z * s_, x * s_ + z * c_
            if bend != 0.0:
                x += bend * t * t
            struct.pack_into('<fff', bin_chunk, o, x, y, z)
            if x < nmin[0]: nmin[0] = x
            if y < nmin[1]: nmin[1] = y
            if z < nmin[2]: nmin[2] = z
            if x > nmax[0]: nmax[0] = x
            if y > nmax[1]: nmax[1] = y
            if z > nmax[2]: nmax[2] = z
        acc['min'] = [round(v, 7) for v in nmin]
        acc['max'] = [round(v, 7) for v in nmax]
        touched += 1
    assert touched > 0, 'POSITION accessor 없음'
    return touched


def bounds_signature(js):
    """Unity 계약 규약 서명 — HerbShape_MeshBounds_AllFortyUnique:
    첫 MeshFilter sharedMesh.bounds.size → h=s.y, w=max(s.x,s.z).
    원본/출력 GLB는 단일 노드(TRS 없음) 단일 prim이므로 accessor bbox와 동일."""
    ca, acc, _prim = dshape.find_position(js)
    assert acc is not None, 'POSITION accessor 없음'
    mn, mx = acc['min'], acc['max']
    h = mx[1] - mn[1]
    w = max(mx[0] - mn[0], mx[2] - mn[2])
    return h, w


def vertex_signature(js, bin_):
    """작성 후 검증용 — accessor min/max가 아니라 실제 POSITION 정점에서 bounds 재계산
    (importer가 min/max 대신 정점으로 bounds를 구하는 경우 대비)."""
    ca, acc, _prim = dshape.find_position(js)
    bv = js['bufferViews'][acc['bufferView']]
    base = bv.get('byteOffset', 0)
    nmin = [float('inf')] * 3
    nmax = [float('-inf')] * 3
    for i in range(acc['count']):
        x, y, z = struct.unpack_from('<fff', bin_, base + i * 12)
        if x < nmin[0]: nmin[0] = x
        if y < nmin[1]: nmin[1] = y
        if z < nmin[2]: nmin[2] = z
        if x > nmax[0]: nmax[0] = x
        if y > nmax[1]: nmax[1] = y
        if z > nmax[2]: nmax[2] = z
    h = nmax[1] - nmin[1]
    w = max(nmax[0] - nmin[0], nmax[2] - nmin[2])
    return h, w


def sig_str(h, w):
    """Unity 테스트와 동일 F4 정규화: $\"h={s.y:F4} w={max(s.x,s.z):F4}\""""
    return f'h={h:.4f} w={w:.4f}'


def main():
    ensure_backup()
    os.makedirs(OUT_DIR, exist_ok=True)
    report = ['# 약초 40종 재베이크 리포트', '']
    results = []
    morph_rows = []  # (out_id, params, sig, size)

    # ---- 1단계: morph 플랜 — 작성 전 40종 서명 유니크 확보 (충돌 시 결정론 재조정) ----
    plan = {}       # (prefix, idx) -> params
    used_sigs = {}  # sig -> out_id
    nudge_count = 0
    for idx, src_name in enumerate(SOURCES, start=1):
        src_path = os.path.join(NATURE_DIR, src_name)
        js0, bin0 = parse_glb(src_path)
        for prefix, hue in ATTRS:
            step = BAND_STEP[prefix]
            params = morph_params(idx, step)
            out_id = f'{prefix}{idx}'
            for attempt in range(MAX_NUDGE):
                js = copy.deepcopy(js0)
                bin_work = bytearray(bin0)
                apply_shape_yup(js, bin_work, params)
                h, w = bounds_signature(js)
                sig = sig_str(h, w)
                if sig not in used_sigs and h > 1e-4 and w > 1e-4:
                    break
                print(f'  [재조정] {out_id}: 서명 충돌({sig}) — 길이/폭 결정론 재조정 시도 {attempt + 2}/{MAX_NUDGE}')
                params = nudge_params(params, attempt + 1)
                nudge_count += 1
            else:
                raise RuntimeError(f'{out_id}: 서명 유니크 확보 실패 (재조정 {MAX_NUDGE}회 초과) — 중단')
            used_sigs[sig] = out_id
            plan[(prefix, idx)] = params
    assert len(used_sigs) == 40, f'작성 전 서명 유니크 위반: {len(used_sigs)}/40'
    print(f'작성 전 서명 유니크 확보: 40/40 (재조정 {nudge_count}건)')

    # ---- 2단계: GLB 작성 (지오메트리 morph + 기존 hue 재매핑 레시피 그대로) ----
    for idx, src_name in enumerate(SOURCES, start=1):
        src_path = os.path.join(NATURE_DIR, src_name)
        js0, bin0 = parse_glb(src_path)
        roles, refs = collect_roles(js0)
        images = js0.get('images', [])
        if len(images) > 1:
            note(f'[{idx}] {src_name}: 다중 이미지 {len(images)}장 (baseColor만 재매핑)')
        bc_images = sorted({s for _, s in refs})
        if not bc_images:
            note(f'[{idx}] {src_name}: baseColorTexture 없음 — 색 재매핑 스킵됨')

        # 원본 텍스처 실측
        tex_info = []
        for ii, im in enumerate(images):
            raw = get_image_bytes(js0, bin0, im)
            pim = Image.open(io.BytesIO(raw))
            role = roles[ii]
            tex_info.append({'img': ii, 'role': role, 'fmt': pim.format,
                             'px': pim.size, 'bytes': len(raw), 'bv': im.get('bufferView')})
        bc_info = [t for t in tex_info if t['role'] == 'basecolor']
        print(f'[{idx}/10] {src_name}')
        print(f'    images={len(images)} baseColor참조={len(refs)} materials={len(js0.get("materials", []))}')

        for prefix, hue in ATTRS:
            params = plan[(prefix, idx)]
            js = copy.deepcopy(js0)
            bin_work = bytearray(bin0)
            n_acc = apply_shape_yup(js, bin_work, params)
            h, w = bounds_signature(js)
            image_map = {}
            new_tex_info = []
            for t in tex_info:
                im = images[t['img']]
                if t['role'] == 'basecolor':
                    raw = get_image_bytes(js0, bin0, im)
                    nb, orig_px, new_px, fmt = remap_texture(raw, hue)
                    bv = t['bv']
                    if bv is None:
                        note(f'{src_name}: baseColor 이미지에 bufferView 없음 — 스킵')
                        continue
                    if bv in image_map:
                        note(f'{src_name}: bufferView#{bv} 다중 이미지 공유 — 첫 처리 결과 유지')
                    else:
                        image_map[bv] = nb
                    new_tex_info.append((orig_px, new_px, fmt, len(nb)))
                # role == other → 원본 그대로 (image_map 미등록)
            dst = os.path.join(OUT_DIR, f'{prefix}{idx}.glb')
            write_glb(js, bin_work, image_map, dst)
            size = os.path.getsize(dst)
            for op, np_, fmt, nb in new_tex_info:
                results.append((f'{prefix}{idx}', src_name, op, np_, fmt, nb, size))
            morph_rows.append((f'{prefix}{idx}', params, sig_str(h, w), size, n_acc))
            print(f'    → {prefix}{idx}.glb  {size/1024:.0f}KB  morph L={params["length_scale"]} W={params["width_scale"]} T={params["taper_top"]} R={params["twist_deg"]}°  sig={sig_str(h, w)}' if new_tex_info else f'    → {prefix}{idx}.glb  {size/1024:.0f}KB (재매핑 텍스처 없음)')

    # ---- 3단계: 작성 후 검증 — 파일 재파싱, accessor/정점 양쪽에서 40종 유니크 assert ----
    acc_sigs, vert_sigs = {}, {}
    for prefix, _ in ATTRS:
        for idx in range(1, 11):
            dst = os.path.join(OUT_DIR, f'{prefix}{idx}.glb')
            js2, bin2 = parse_glb(dst)
            h, w = bounds_signature(js2)
            hv, wv = vertex_signature(js2, bin2)
            for hh, ww in ((h, w), (hv, wv)):
                assert hh > 1e-4 and ww > 1e-4, f'비정형 크기(0) 방지 위반: {prefix}{idx} h={hh} w={ww}'
            sig_acc, sig_vert = sig_str(h, w), sig_str(hv, wv)
            assert sig_acc not in acc_sigs, f'작성 후(accessor) 서명 중복: {prefix}{idx} == {acc_sigs.get(sig_acc)} ({sig_acc})'
            assert sig_vert not in vert_sigs, f'작성 후(정점) 서명 중복: {prefix}{idx} == {vert_sigs.get(sig_vert)} ({sig_vert})'
            acc_sigs[sig_acc] = f'{prefix}{idx}'
            vert_sigs[sig_vert] = f'{prefix}{idx}'
            assert sig_acc == morph_rows[4 * (idx - 1) + ATTRS.index((prefix, _))][2], \
                f'플랜/작성 결과 서명 불일치: {prefix}{idx}'
    print(f'작성 후 서명 유니크: accessor 기준 {len(acc_sigs)}/40, 정점 기준 {len(vert_sigs)}/40')

    # 리포트 작성
    report.append('## 원본별 텍스처 실측 (리사이즈 전/후)')
    seen = {}
    for out_id, src_name, op, np_, fmt, nb, _ in results:
        key = (src_name, op)
        if key not in seen:
            seen[key] = f'{op[0]}×{op[1]} → {np_[0]}×{np_[1]} ({fmt}, {nb//1024}KB)'
    for (src_name, _), v in seen.items():
        report.append(f'- {src_name}: {v}')
    report.append('')
    report.append('## 모양 morph 파라미터 (40종 — 밴드 단계 A=0/P=+1/M=+2/H=+3)')
    for out_id, params, sig, size, n_acc in morph_rows:
        report.append(
            f'- {out_id}: length_scale={params["length_scale"]} width_scale={params["width_scale"]} '
            f'taper_top={params["taper_top"]} twist_deg={params["twist_deg"]} '
            f'(accessor {n_acc}개) → {sig}  [{size:,} bytes]')
    report.append('')
    report.append('## 서명 유니크 검증 (Unity 규약 h=s.y, w=max(s.x,s.z), F4)')
    report.append(f'- 작성 전 플랜: {len(used_sigs)}/40 유니크 (재조정 {nudge_count}건)')
    report.append(f'- 작성 후 accessor min/max 기준: {len(acc_sigs)}/40 유니크')
    report.append(f'- 작성 후 POSITION 정점 재계산 기준: {len(vert_sigs)}/40 유니크')
    report.append('')
    report.append('## 생성 파일 40개')
    import collections
    last = {}
    for out_id, src_name, op, np_, fmt, nb, size in results:
        last[out_id] = (src_name, size)
    for out_id in sorted(last, key=lambda x: (x[0], int(x[1:]))):
        src_name, size = last[out_id]
        report.append(f'- {out_id}.glb  {size:,} bytes  ← {src_name}')
    report.append('')
    report.append('## 이상 항목')
    report += [f'- {a}' for a in anomalies] or ['- 없음']
    with open(REPORT_PATH, 'w', encoding='utf-8') as f:
        f.write('\n'.join(report) + '\n')
    print(f'\n리포트: {REPORT_PATH}')
    print(f'완료: GLB 40개 생성, 이상 {len(anomalies)}건, 서명 유니크 40/40 (accessor/정점 양쪽 검증)')


if __name__ == '__main__':
    main()
