#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
고기 재료 GLB 6버킷 베이크 — LowPoly Food 팩 단품 추출 + hue 파생
=================================================================
[165차 Phase M-bake] 원본: Assets/새로운 glb/음식/Glb (3).zip 내부 Glb/

원본 실측 (2026-12-02):
  - 4종 단품 모두 COLOR_0 정점컬러 없음 → 233차 정점컬러 재매핑 선례 직접 적용 불가
  - 단일 공유 팔레트 텍스처 "Food_ColorGrid2" (PNG 720×720, bufferView 임베드,
    37,989 bytes), 머티리얼 "Food_ColorGrid" baseColorFactor 흰색 [1,1,1,1]
  → 채택: 팔레트 텍스처 자체 재매핑 (hue 교체). 근거:
      ① baseColorFactor 틴트는 흰 승수에 hue를 못 심고(곱셈만 가능) 팔레트
        마블링 색조를 단색으로 뭉갬 — 기각
      ② 정점컬러 COLOR_0 신설은 지오메트리/버퍼 재구성 필요, 선례와 다른
        신규 코드 + 파일 커짐 — 기각
      ③ 팔레트 재매핑은 이미지 bufferView만 교체 → 233차 write_glb
        bufferView 재구축 선례 그대로 재사용, 정점 수 불변(폴리 예산 유지)

hue 재매핑 레시피 (팔레트 실측 기반):
  - 유채 픽셀 마스크: S≥30 & V≥30 (지방/무채색 테두리 보존)
      → H를 타깃 hue로 교체, S×1.05 (255 clip), V 유지 (마블링 명암 보존)
  - 마스크 외 픽셀: 원본 그대로
  - hue 파생 3종: reptile=beef hue260°, flesh=beef hue340°, mystic=steak hue310°
  - 원색 버킷 3종(regular/poultry/slime): 복사만

서명 유일성 (233차 회귀 선례 재사용):
  - beef_2_03 파생 3종(regular/reptile/flesh)은 지오메트리가 같아 bounds 서명이
    겹침 → reptile/flesh에 미묘 morph(Y 길이/XZ 폭 승수, 정점 수 불변, 증폭 아님)
    로 분리. 충돌 시 결정론 nudge 재조정(상한 40회) — 선례 패턴.
  - 검증: 작성 후 재파싱해서 accessor min/max + POSITION 정점 양쪽에서
    bounds(h,w) F4 서명 유니크 assert.
"""
import io
import json
import math
import os
import shutil
import struct
import sys
import zipfile

import numpy as np
from PIL import Image

ZIP_PATH = '/mnt/c/Unity/code/Assets/새로운 glb/음식/Glb (3).zip'
OUT_DIR = '/mnt/c/Unity/code/Assets/Resources/Models/UserProvided'
EXTRACT_DIR = '/tmp/food_bake_zip'  # 스크립트 자체 임시 추출 (zip 무변형)
REPORT_PATH = '/mnt/c/Unity/code/TestOutput/food_rebake_bake_report.txt'
MAX_EDGE = 1024
MAX_NUDGE = 40

# 원본 GLB (zip 내부 경로)
SRC_BEEF = 'Glb/beef_2_03.glb'          # 437 verts — 마블링 고기 덩어리
SRC_CHICKEN = 'Glb/chicken_sep_01.glb'  # 1,073 verts — 조류 단품
SRC_MEATBALL = 'Glb/meatball_sep_01.glb'  # 180 verts — 유기체 블롭
SRC_STEAK = 'Glb/steak_sep.glb'         # 340 verts — 스테이크 판

# 출력 버킷: (파일명, 원본, hue도=None이면 원색 복사, morph 파라미터)
# hue도는 표준 HSV 0–360° 기준 (파생 3종만 지정)
BUCKETS = [
    ('meat_bucket_regular.glb', SRC_BEEF,    None,  None),  # 원색 — 기준 서명
    ('meat_bucket_reptile.glb', SRC_BEEF,    260.0, {'length_scale': 1.06, 'width_scale': 0.98}),
    ('meat_bucket_poultry.glb', SRC_CHICKEN, None,  None),  # 원색
    ('meat_bucket_slime.glb',   SRC_MEATBALL, None, None),  # 원색
    ('meat_bucket_flesh.glb',   SRC_BEEF,    340.0, {'length_scale': 1.03, 'width_scale': 1.02}),
    ('meat_bucket_mystic.glb',  SRC_STEAK,   310.0, None),  # steak 기반이 유일 → morph 불필요
]

# 팔레트 재매핑 상수 (선례 패턴)
MASK_S_MIN, MASK_V_MIN = 30, 30   # 유채 픽셀만 hue 교체 (지방/무채색 보존)
S_GAIN = 1.05                     # 약간의 채도 부스트 (원본과 파생 구분 강화)
HUE_TOL_DEG = 6.0                 # hue 파생 실측 허용오차 (유채 중심 vs 타깃)
MAX_NUDGE_PARAMS = dict(length_step=0.0025, width_step=0.0015)

anomalies = []


def note(msg):
    anomalies.append(msg)
    print('  [주의]', msg)


def deg_to_pil_h(deg):
    """표준 0–360° hue → PIL HSV H축 0–255"""
    return int(round(deg * 255.0 / 360.0)) % 256


def extract_sources():
    """zip에서 4종만 임시 디렉토리로 추출 (읽기 전용 — zip 무변형)"""
    if os.path.isdir(EXTRACT_DIR):
        shutil.rmtree(EXTRACT_DIR)
    os.makedirs(EXTRACT_DIR)
    wanted = {SRC_BEEF, SRC_CHICKEN, SRC_MEATBALL, SRC_STEAK}
    with zipfile.ZipFile(ZIP_PATH) as z:
        for name in wanted:
            info = z.getinfo(name)
            z.extract(name, EXTRACT_DIR)
            print(f'  추출: {name} ({info.file_size:,} bytes)')
    return {n: os.path.join(EXTRACT_DIR, n) for n in wanted}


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
    bv = js['bufferViews'][img['bufferView']]
    off = bv.get('byteOffset', 0)
    return bytes(bin_[off:off + bv['byteLength']])


def collect_basecolor_refs(js):
    """material → baseColorTexture → image index 참조 수집"""
    images = js.get('images', [])
    textures = js.get('textures', [])
    refs = []  # (material_idx, image_idx, bufferView)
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
        bv = images[src].get('bufferView')
        if bv is None:
            note(f'material#{mi}: baseColor 이미지에 bufferView 없음 (스킵)')
            continue
        refs.append((mi, src, bv))
    return refs


def remap_palette(raw, target_h):
    """팔레트 hue 재매핑 + 최대변 리사이즈(선례 패턴). 반환: (새 바이트, 원본px, 결과px, 포맷)"""
    im = Image.open(io.BytesIO(raw))
    fmt = im.format or 'PNG'
    orig_px = im.size
    w, h = im.size
    if max(w, h) > MAX_EDGE:
        r = MAX_EDGE / max(w, h)
        im = im.resize((max(1, round(w * r)), max(1, round(h * r))), Image.LANCZOS)
    rgba = im.convert('RGBA')
    hsv = np.array(rgba.convert('HSV'), dtype=np.int16)
    H, S, V = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    mask = (S >= MASK_S_MIN) & (V >= MASK_V_MIN)
    H2 = np.where(mask, target_h, H)
    S2 = np.where(mask, np.clip(S * S_GAIN, 0, 255), S)
    V2 = V  # 명도 유지 — 마블링 밝기 구조 보존
    hsv2 = np.stack([H2, S2, V2], axis=-1).astype(np.uint8)
    rgb = Image.fromarray(hsv2, mode='HSV').convert('RGB')
    out = Image.new('RGBA', rgba.size)
    out.paste(rgb, (0, 0), rgba.split()[3])  # 알파 채널 보존
    buf = io.BytesIO()
    out.save(buf, format='PNG', optimize=True)
    return buf.getvalue(), orig_px, out.size, fmt


def write_glb(js, bin_, image_map, dst):
    """bufferView 스캔 재구축 writer — 233차 herb_shape_rebake 선례 그대로.
    image_map: {bufferView_idx: 새 바이트}"""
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


def iter_position_accessors(js):
    for mesh in js.get('meshes', []):
        for prim in mesh.get('primitives', []):
            ca = prim.get('attributes', {}).get('POSITION')
            if ca is not None:
                yield ca, js['accessors'][ca]


def apply_morph(js, bin_work, params):
    """POSITION 정점 미묘 변형 — 정점 수 불변(폴리 예산 유지), 선례 apply_shape_yup
    축소판: length(Y) 승수 + width(XZ) 승수만. accessor min/max 갱신 포함."""
    length = params.get('length_scale', 1.0)
    width = params.get('width_scale', 1.0)
    touched = 0
    for ca, acc in iter_position_accessors(js):
        assert acc['type'] == 'VEC3' and acc['componentType'] == 5126, \
            f'지원 형식 아님: {acc["type"]}/{acc["componentType"]}'
        bv = js['bufferViews'][acc['bufferView']]
        stride = bv.get('byteStride') or 12  # VEC3 f32 기본값
        assert stride == 12, f'POSITION은 밀집 배열만 지원: byteStride={stride}'  # byteStride=12는 밀집과 동등 (Godot 내보내기 기입)
        base = bv.get('byteOffset', 0) + acc.get('byteOffset', 0)
        n = acc['count']
        nmin = [float('inf')] * 3
        nmax = [float('-inf')] * 3
        for i in range(n):
            o = base + i * 12
            x, y, z = struct.unpack_from('<fff', bin_work, o)
            x *= width
            z *= width
            y *= length
            struct.pack_into('<fff', bin_work, o, x, y, z)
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


def first_bounds(js):
    """첫 POSITION accessor bbox 기준 bounds — Unity 첫 매시 bounds 계약 근사"""
    ca, acc = next(iter_position_accessors(js))
    mn, mx = acc['min'], acc['max']
    h = mx[1] - mn[1]
    w = max(mx[0] - mn[0], mx[2] - mn[2])
    return h, w


def vertex_bounds(js, bin_):
    """실제 POSITION 정점에서 bounds 재계산 — importer가 정점 기반일 경우 대비 (선례)"""
    ca, acc = next(iter_position_accessors(js))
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
    """Unity 테스트와 동일 F4 정규화: h=s.y, w=max(s.x,s.z)"""
    return f'h={h:.4f} w={w:.4f}'


def vertex_count(js):
    n = 0
    for mesh in js.get('meshes', []):
        for prim in mesh.get('primitives', []):
            ca = prim.get('attributes', {}).get('POSITION')
            if ca is not None:
                n += js['accessors'][ca]['count']
    return n


def chroma_center(raw):
    """팔레트 이미지의 유채 픽셀 hue 중심(가중평균, 0–255) + 유채 비율 — 실측용"""
    pim = Image.open(io.BytesIO(raw)).convert('HSV')
    hsv = np.array(pim, dtype=np.uint8)
    H, S, V = hsv[..., 0].astype(np.float64), hsv[..., 1], hsv[..., 2]
    mask = (S >= MASK_S_MIN) & (V >= MASK_V_MIN)
    total = H.size
    ratio = mask.sum() / total
    if mask.sum() == 0:
        return None, ratio
    ang = H[mask] * 360.0 / 255.0
    rad = np.deg2rad(ang)
    m = np.rad2deg(np.arctan2(np.sin(rad).mean(), np.cos(rad).mean())) % 360.0
    return m, ratio


def main():
    print('=== [165차] 고기 6버킷 베이크 ===')
    # zip 무변형 확인용 md5 (시작/종료 재측정)
    import hashlib
    def zip_md5():
        return hashlib.md5(open(ZIP_PATH, 'rb').read()).hexdigest()
    md5_0 = zip_md5()

    srcs = extract_sources()
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(REPORT_PATH), exist_ok=True)

    # ---- 1단계: 서명 플랜 (beef 파생 3종 유니크 확보 — 충돌 시 결정론 nudge) ----
    used_sigs = {}
    plans = {}
    nudge_count = 0
    for out_name, src_key, hue_deg, morph in BUCKETS:
        js0, _ = parse_glb(srcs[src_key])
        params = dict(morph) if morph else None
        out_id = out_name.replace('.glb', '')
        if params is not None:
            for attempt in range(MAX_NUDGE):
                js = json.loads(json.dumps(js0))
                bin_work = bytearray(_)
                apply_morph(js, bin_work, params)
                h, w = first_bounds(js)
                sig = sig_str(h, w)
                if sig not in used_sigs and h > 1e-4 and w > 1e-4:
                    break
                print(f'  [재조정] {out_id}: 서명 충돌({sig}) — nudge 시도 {attempt + 2}/{MAX_NUDGE}')
                params = dict(params)
                params['length_scale'] = round(params['length_scale'] + MAX_NUDGE_PARAMS['length_step'] * (attempt + 1), 4)
                params['width_scale'] = round(params['width_scale'] + MAX_NUDGE_PARAMS['width_step'] * (attempt + 1), 4)
                nudge_count += 1
            else:
                raise RuntimeError(f'{out_id}: 서명 유니크 확보 실패 — 중단')
        else:
            h, w = first_bounds(js0)
            sig = sig_str(h, w)
            if sig in used_sigs:
                raise RuntimeError(f'{out_id}: 원색 복사인데 서명 중복({sig}) — 원본 지오메트리 검토 필요')
        used_sigs[sig] = out_id
        plans[out_name] = params
    assert len(used_sigs) == len(BUCKETS), f'플랜 서명 유니크 위반: {len(used_sigs)}/{len(BUCKETS)}'
    print(f'작성 전 서명 유니크 확보: {len(used_sigs)}/{len(BUCKETS)} (nudge {nudge_count}건)')
    for s, name in used_sigs.items():
        print(f'    {name}: {s}')

    # ---- 2단계: GLB 작성 ----
    rows = []
    for out_name, src_key, hue_deg, _ in BUCKETS:
        src_path = srcs[src_key]
        js0, bin0 = parse_glb(src_path)
        refs = collect_basecolor_refs(js0)
        params = plans[out_name]
        out_id = out_name.replace('.glb', '')

        if hue_deg is None:
            # 원색 버킷 — 원본 바이트 그대로 복사
            dst = os.path.join(OUT_DIR, out_name)
            shutil.copy2(src_path, dst)
            size = os.path.getsize(dst)
            rows.append((out_id, src_key, 'copy', size, sig_str(*first_bounds(js0)), 0))
            print(f'  [{out_id}] ← {src_key} 원색 복사  {size/1024:.1f}KB  sig={rows[-1][4]}')
            continue

        # hue 파생 — 팔레트 재매핑 + (필요시) morph
        js = json.loads(json.dumps(js0))
        bin_work = bytearray(bin0)
        n_morph = 0
        if params:
            n_morph = apply_morph(js, bin_work, params)
        target_h = deg_to_pil_h(hue_deg)
        image_map = {}
        tex_rows = []
        for _mi, img_i, bv in refs:
            if bv in image_map:
                note(f'{out_id}: bufferView#{bv} 다중 참조 — 첫 결과 유지')
                continue
            raw = get_image_bytes(js0, bin0, js0['images'][img_i])
            nb, opx, npx, fmt = remap_palette(raw, target_h)
            image_map[bv] = nb
            tex_rows.append((img_i, opx, npx, fmt, len(nb), len(raw)))
        dst = os.path.join(OUT_DIR, out_name)
        write_glb(js, bin_work, image_map, dst)
        size = os.path.getsize(dst)
        h, w = first_bounds(js)
        for img_i, opx, npx, fmt, nb, ob in tex_rows:
            print(f'  [{out_id}] hue={hue_deg}° pilH={target_h}  팔레트 {opx[0]}×{opx[1]} {fmt} '
                  f'{ob:,}→{nb:,}B  morph={params} ({n_morph} accessor)')
        rows.append((out_id, src_key, f'hue{hue_deg}', size, sig_str(h, w), len(tex_rows)))

    # ---- 3단계: 작성 후 검증 ----
    print('\n=== 작성 후 검증 ===')
    acc_sigs, vert_sigs = {}, {}
    src_vert = {}
    for src_key, path in srcs.items():
        j, b = parse_glb(path)
        src_vert[src_key] = vertex_count(j)
    for out_name, src_key, hue_deg, _ in BUCKETS:
        out_id = out_name.replace('.glb', '')
        dst = os.path.join(OUT_DIR, out_name)
        assert os.path.isfile(dst) and os.path.getsize(dst) > 0, f'{out_name}: 미생성/0바이트'
        js2, bin2 = parse_glb(dst)  # GLB 헤더 JSON 파싱 로드 가능 검증
        # meshes/accessors 정합
        n_mesh = len(js2.get('meshes', []))
        n_acc = len(js2.get('accessors', []))
        nv = vertex_count(js2)
        assert n_mesh > 0 and n_acc > 0, f'{out_name}: meshes/accessors 없음'
        assert nv == src_vert[src_key], \
            f'{out_name}: 정점 수 변형 {nv} != 원본 {src_vert[src_key]} — 증폭/축소 위반'
        h, w = first_bounds(js2)
        hv, wv = vertex_bounds(js2, bin2)
        for hh, ww in ((h, w), (hv, wv)):
            assert hh > 1e-4 and ww > 1e-4, f'{out_name}: 비정형 크기(0) 방지 위반 h={hh} w={ww}'
        sig_acc, sig_vert = sig_str(h, w), sig_str(hv, wv)
        assert sig_acc not in acc_sigs, f'{out_name}: accessor 서명 중복 == {acc_sigs.get(sig_acc)} ({sig_acc})'
        assert sig_vert not in vert_sigs, f'{out_name}: 정점 서명 중복 == {vert_sigs.get(sig_vert)} ({sig_vert})'
        acc_sigs[sig_acc] = out_id
        vert_sigs[sig_vert] = out_id
        print(f'  [{out_id}] meshes={n_mesh} accessors={n_acc} verts={nv}  sig_acc={sig_acc} sig_vert={sig_vert}')
    print(f'작성 후 서명 유니크: accessor {len(acc_sigs)}/6, 정점 {len(vert_sigs)}/6')

    # ---- 4단계: hue 파생 실측 — 팔레트 색조 중심 비교 ----
    print('\n=== hue 파생 실측 (팔레트 유채 hue 중심) ===')
    for out_name, src_key, hue_deg, _ in BUCKETS:
        if hue_deg is None:
            continue
        out_id = out_name.replace('.glb', '')
        j0, b0 = parse_glb(srcs[src_key])
        j1, b1 = parse_glb(os.path.join(OUT_DIR, out_name))
        raw0 = get_image_bytes(j0, b0, j0['images'][0])
        raw1 = get_image_bytes(j1, b1, j1['images'][0])
        c0, r0 = chroma_center(raw0)
        c1, r1 = chroma_center(raw1)
        same_bytes = raw0 == raw1
        t = hue_deg
        d = min(abs(c1 - t), 360 - abs(c1 - t))
        sep = min(abs(c1 - c0), 360 - abs(c1 - c0))
        assert not same_bytes, f'{out_id}: 팔레트가 원본과 동일 — 재매핑 실패'
        assert d <= HUE_TOL_DEG, f'{out_id}: 재매핑 중심 {c1:.1f}°가 타깃 {t}°에서 {d:.1f}° 이탈'
        print(f'  [{out_id}] 원본중심 {c0:.1f}°(유채 {r0*100:.0f}%) → 파생중심 {c1:.1f}°(유채 {r1*100:.0f}%) '
              f'타깃 {t}° 편차 {d:.1f}° 원본과 색조분리 {sep:.1f}°  팔레트바이트 동일={same_bytes}')

    # ---- 5단계: .meta 신설 — guid uuid4 + 전역 유일 grep ----
    print('\n=== .meta 생성 ===')
    META_TPL = '''fileFormatVersion: 2
guid: {guid}
ScriptedImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 2
  userData:
  assetBundleName:
  assetBundleVariant:
  script: {{fileID: 11500000, guid: 715df9372183c47e389bb6e19fbc3b52, type: 3}}
  importSettings:
    nodeNameMethod: 1
    animationMethod: 2
'''
    import uuid as _uuid
    created_metas = []
    for out_name, _src_key, _hue_deg, _morph in BUCKETS:
        meta_path = os.path.join(OUT_DIR, out_name + '.meta')
        if os.path.isfile(meta_path):
            note(f'{meta_path}: 이미 존재 — 재사용')
            continue
        while True:
            guid = str(_uuid.uuid4())
            out = os.popen(f'rg -l --glob "*.meta" "{guid}" /mnt/c/Unity/code/Assets 2>/dev/null').read()
            if not out.strip():
                break
            note('guid 전역 중복 — 재발행')
        with open(meta_path, 'w', newline='\n') as f:
            f.write(META_TPL.format(guid=guid))
        created_metas.append((out_name, guid))
        print(f'  {out_name}.meta guid={guid}')
    # 전역 유일 최종 검증
    for name, guid in created_metas:
        found = os.popen(f'rg -l --glob "*.meta" "{guid}" /mnt/c/Unity/code/Assets 2>/dev/null').read().strip().split('\n')
        found = [x for x in found if x]
        assert len(found) == 1 and found[0].endswith(name + '.meta'), \
            f'{name}: guid 전역 유일 위반 — {found}'

    md5_1 = zip_md5()
    assert md5_0 == md5_1, '원본 zip 변형 감지!'
    print(f'\n원본 zip 무변형 확인: md5={md5_1}')

    # 리포트
    with open(REPORT_PATH, 'w', encoding='utf-8') as f:
        f.write('# [165차] 고기 6버킷 베이크 리포트\n\n')
        f.write(f'- 원본 zip: {ZIP_PATH}\n- md5: {md5_1}\n\n')
        f.write('## 산출물\n')
        sig_by_id = {name: s for s, name in acc_sigs.items()}
        for out_name, src_key, hue_deg, _ in BUCKETS:
            dst = os.path.join(OUT_DIR, out_name)
            out_id = out_name.replace('.glb', '')
            f.write(f'- {dst}  {os.path.getsize(dst):,} bytes  원본={src_key} '
                    f'hue={hue_deg if hue_deg else "원색"}  sig={sig_by_id.get(out_id)}\n')
        f.write('\n## 서명 유니크\n')
        f.write(f'- accessor 기준 {len(acc_sigs)}/6, 정점 기준 {len(vert_sigs)}/6 유니크 (nudge {nudge_count}건)\n\n')
        f.write('## 채택 틴트 방식\n')
        f.write('- 팔레트 텍스처 자체 재매핑 (유채 픽셀 S>=30&V>=30 → H 교체, S×1.05, V 유지)\n')
        f.write('- 근거: COLOR_0 부재(정점컬러 선례 불가), baseColorFactor 흰색 계약(틴트 기각), 233차 write_glb 선례 재사용\n\n')
        if anomalies:
            f.write('## 주의 사항\n')
            for a in anomalies:
                f.write(f'- {a}\n')
    print(f'리포트: {REPORT_PATH}')
    print('=== 베이크 완료 ===')


if __name__ == '__main__':
    main()
