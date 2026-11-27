#!/usr/bin/env python
"""Slices the 11/26 additions of Docs/아트원본/UI ASSET확장 사이즈.png into Assets/Art/Final.
Run: python -I Tools/ArtCrop/slice_ui_v2.py

Only writes the pieces listed below; existing Final sprites made by slice_final.py are left alone.
The sheet is 3x pixel art (grid aligned at 0 mod 3), so every rect is cut, shrunk to 1x with NEAREST,
then written at 2x like the rest of Final/UI. 9-slice borders (2x px, Unity order L, B, R, T) are merged
into slices_final.json so ISD/Art/Apply Import Settings picks them up."""
import json
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SRC = os.path.join(ROOT, "Docs", "아트원본", "UI ASSET확장 사이즈.png")
OUT_DIR = os.path.join(ROOT, "Assets", "Art", "Final")
ALPHA_CUT = 40
OUT_SCALE = 2

# The plain ornate frame (no baked shields) doubles as the night gauge panel and the business sales board.
FRAME = (2130, 723, 906, 282)
FRAME_BORDER = [66, 54, 66, 54]

PIECES = [
    ("Combat/ui_gauge_panel.png", FRAME, FRAME_BORDER),
    ("Business/ui_sales_board.png", FRAME, FRAME_BORDER),
    ("Business/ui_sales_board_title.png", (2190, 1143, 630, 105), [32, 12, 32, 12]),
    ("Combat/icon_adventurers.png", (2454, 1482, 72, 84), None),
    ("Combat/icon_monsters.png", (2565, 1482, 72, 84), None),
]

# Win/lose crests differ in size. Both go on one 166x84 (1x) canvas, offset so their wooden name plates
# line up; then one label rect in the night screen fits either sprite.
RESULT_CANVAS = (166, 84)
RESULTS = [
    ("Combat/ui_combat_result_win.png", (2376, 105, 498, 240), (0, 4)),
    ("Combat/ui_combat_result_lose.png", (2412, 414, 420, 243), (13, 1)),
]


def to_1x(sheet, rect):
    x, y, w, h = rect
    assert x % 3 == 0 and y % 3 == 0 and w % 3 == 0 and h % 3 == 0, rect
    img = sheet.crop((x, y, x + w, y + h)).resize((w // 3, h // 3), Image.NEAREST)
    px = img.load()
    for yy in range(img.height):
        for xx in range(img.width):
            if px[xx, yy][3] < ALPHA_CUT:
                px[xx, yy] = (0, 0, 0, 0)
    return img


def save(img, rel):
    img = img.resize((img.width * OUT_SCALE, img.height * OUT_SCALE), Image.NEAREST)
    path = os.path.join(OUT_DIR, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save(path)
    print(rel, img.size)


def main():
    sheet = Image.open(SRC).convert("RGBA")
    borders = {}
    for rel, rect, border in PIECES:
        save(to_1x(sheet, rect), rel)
        if border:
            borders[rel] = border
    for rel, rect, offset in RESULTS:
        canvas = Image.new("RGBA", RESULT_CANVAS, (0, 0, 0, 0))
        canvas.alpha_composite(to_1x(sheet, rect), offset)
        save(canvas, rel)

    sp = os.path.join(HERE, "slices_final.json")
    with open(sp, encoding="utf-8") as f:
        merged = json.load(f)
    merged.update(borders)
    with open(sp, "w", encoding="utf-8", newline="\n") as f:
        json.dump(merged, f, indent=2, sort_keys=True, ensure_ascii=False)
        f.write("\n")


main()
