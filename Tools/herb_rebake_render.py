#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""약초 40종 재베이크 검증 렌더 — 실루엣 육안 확인용 8열×5행 그리드 생성.

각 파생 GLB(a1~h10)를 소프트웨어 렌더(직교 투영, 깊이 정렬 flat shade)해
512×576 타일로 TestOutput/herb_rebake/herb_{id}.png 에 갱신하고,
라벨 A1~H10 을 붙인 8열×5행 그리드를 TestOutput/herb_rebake_grid.png 에 작성한다.
[162-2차 회귀 수리] 지오메트리 morph 추가 후에도 실루엣이 여전히 10종으로
인지되는지 확인하는 용도. 색 레시피 검증은 아니며 밴드 틴트만 실루엣에 반영.
"""
import json
import math
import os
import struct
import sys

import numpy as np
import matplotlib
matplotlib.use('Agg')
import matplotlib.font_manager  # noqa: E402
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.collections import PolyCollection  # noqa: E402
from PIL import Image, ImageDraw, ImageFont  # noqa: E402

OUT_DIR = '/mnt/c/Unity/code/Assets/Resources/Models/UserProvided'
TILE_DIR = '/mnt/c/Unity/code/TestOutput/herb_rebake'
GRID_PATH = '/mnt/c/Unity/code/TestOutput/herb_rebake_grid.png'
BANDS = 'apmh'
TILE_W, TILE_H = 512, 576
COLS, ROWS = 8, 5
PAD = 10
LABEL_H = 46
BG = (238, 238, 238)
YAW_DEG, PITCH_DEG = -35.0, -12.0
MARGIN = 48

# 밴드별 실루엣 틴트 (어두운 실루엣 톤 — 기존 렌더 스타일 유지)
BAND_TINT = {
    'a': (0.42, 0.20, 0.20),   # 적 계열
    'p': (0.22, 0.30, 0.48),   # 청 계열
    'm': (0.32, 0.22, 0.44),   # 보라 계열
    'h': (0.26, 0.40, 0.26),   # 녹 계열
}


def parse_glb(path):
    data = open(path, 'rb').read()
    magic, _ver, ln = struct.unpack('<III', data[:12])
    assert magic == 0x46546C67, f'not glTF: {path}'
    off, js, bin_ = 12, None, None
    while off < ln:
        clen, ctype = struct.unpack('<II', data[off:off + 8])
        off += 8
        ch = data[off:off + clen]
        off += clen
        if ctype == 0x4E4F534A:
            js = json.loads(ch)
        elif ctype == 0x004E4942:
            bin_ = ch
    return js, bin_


def mesh_arrays(js, bin_):
    """첫 mesh primitive의 (정점, 삼각형) 반환."""
    prim = js['meshes'][0]['primitives'][0]
    pa = prim['attributes']['POSITION']
    acc = js['accessors'][pa]
    bv = js['bufferViews'][acc['bufferView']]
    off = bv.get('byteOffset', 0)
    verts = np.frombuffer(bin_, dtype='<f4', count=acc['count'] * 3, offset=off) \
        .reshape(-1, 3).astype(np.float64)
    ia = prim.get('indices')
    if ia is None:
        tris = np.arange(acc['count'], dtype=np.int64).reshape(-1, 3)
    else:
        iacc = js['accessors'][ia]
        ibv = js['bufferViews'][iacc['bufferView']]
        ioff = ibv.get('byteOffset', 0) + iacc.get('byteOffset', 0)
        dt = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32}[iacc['componentType']]
        idx = np.frombuffer(bin_, dtype=dt, count=iacc['count'], offset=ioff).astype(np.int64)
        tris = idx.reshape(-1, 3)
    return verts, tris


def render_tile(verts, tris, band, out_path):
    yaw = math.radians(YAW_DEG)
    pitch = math.radians(PITCH_DEG)
    cy, sy = math.cos(yaw), math.sin(yaw)
    cp, sp = math.cos(pitch), math.sin(pitch)
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    Rx = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]])
    v = verts @ Ry.T @ Rx.T

    xy = v[:, :2]
    mn, mx = xy.min(0), xy.max(0)
    span = np.maximum(mx - mn, 1e-9)
    scale = min((TILE_W - 2 * MARGIN) / span[0], (TILE_H - 2 * MARGIN - LABEL_H) / span[1])
    xy_t = (xy - (mn + mx) / 2) * scale
    xy_t[:, 1] = -xy_t[:, 1]  # 이미지 y축 하향 반전
    polys = xy_t[tris]  # (M,3,2)

    v3 = verts[tris]
    n = np.cross(v3[:, 1] - v3[:, 0], v3[:, 2] - v3[:, 0])
    nlen = np.linalg.norm(n, axis=1)
    nlen[nlen == 0] = 1.0
    n = n / nlen[:, None]
    light = np.array([-0.4, 0.8, 0.45])
    light = light / np.linalg.norm(light)
    inten = 0.55 + 0.45 * np.clip(n @ light, 0, None)  # 0.55~1.0
    tint = np.array(BAND_TINT[band])
    # 어두운 실루엣 + 은은한 음영 (기존 렌더 스타일)
    shade = np.clip(tint[None, :] * (0.35 + 1.35 * inten[:, None]), 0, 1)

    depth = v[tris][:, :, 2].mean(1)
    order = np.argsort(depth)  # 먼 것부터 (painter's algorithm)

    fig = plt.figure(figsize=(TILE_W / 100, TILE_H / 100), dpi=100)
    ax = fig.add_axes((0, 0, 1, 1))
    ax.set_facecolor(tuple(c / 255 for c in BG))
    ax.axis('off')
    ax.set_xlim(-TILE_W / 2, TILE_W / 2)
    ax.set_ylim(-TILE_H / 2, TILE_H / 2)
    pc = PolyCollection(polys[order], facecolors=shade[order], edgecolors='none',
                        antialiaseds=False)
    ax.add_collection(pc)
    fig.savefig(out_path, dpi=100, facecolor=tuple(c / 255 for c in BG))
    plt.close(fig)


def main():
    os.makedirs(TILE_DIR, exist_ok=True)
    ids = [(b, i) for b in BANDS for i in range(1, 11)]
    grid_w = COLS * TILE_W + (COLS + 1) * PAD
    grid_h = ROWS * TILE_H + (ROWS + 1) * PAD + ROWS * LABEL_H
    grid = Image.new('RGB', (grid_w, grid_h), BG)
    draw = ImageDraw.Draw(grid)
    font_path = matplotlib.font_manager.findfont('DejaVu Sans')
    label_font = ImageFont.truetype(font_path, 30)

    for k, (band, idx) in enumerate(ids):
        out_id = f'{band}{idx}'
        js, bin_ = parse_glb(os.path.join(OUT_DIR, f'{out_id}.glb'))
        verts, tris = mesh_arrays(js, bin_)
        tile_path = os.path.join(TILE_DIR, f'herb_{out_id}.png')
        render_tile(verts, tris, band, tile_path)

        col, row = k % COLS, k // COLS
        x = PAD + col * (TILE_W + PAD)
        y = PAD + row * (TILE_H + LABEL_H + PAD)
        tile = Image.open(tile_path).convert('RGB').resize((TILE_W, TILE_H))
        grid.paste(tile, (x, y))
        label = f'{band.upper()}{idx}'
        draw.text((x + 8, y + TILE_H + 6), label, fill=(60, 60, 60), font=label_font)
        print(f'[{k + 1}/40] {out_id}: verts={len(verts)} tris={len(tris)} → {tile_path}')

    grid.save(GRID_PATH)
    print(f'\n그리드: {GRID_PATH} ({grid_w}×{grid_h}, {COLS}열×{ROWS}행, 라벨 A1~H10)')


if __name__ == '__main__':
    main()
