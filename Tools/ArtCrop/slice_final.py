#!/usr/bin/env python
"""Slices Docs/ui 문서/ui set sheets into Assets/Art/Final per manifest_final.json.
Run: python -I Tools/ArtCrop/slice_final.py   (writes borders to slices_final.json)"""
import json
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SRC_DIR = os.path.join(ROOT, "Docs", "ui 문서", "ui set")
OUT_DIR = os.path.join(ROOT, "Assets", "Art", "Final")
ALPHA_CUT = 40
MIN_ISLAND = 6


def box(r):
    return (r[0], r[1], r[0] + r[2], r[1] + r[3])


def despeckle(ap, w, h, min_px):
    seen = [[False] * w for _ in range(h)]
    for sy in range(h):
        for sx in range(w):
            if ap[sx, sy] == 0 or seen[sy][sx]:
                continue
            comp = [(sx, sy)]
            seen[sy][sx] = True
            i = 0
            while i < len(comp):
                x, y = comp[i]
                i += 1
                for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1), (x + 1, y + 1), (x - 1, y - 1), (x + 1, y - 1), (x - 1, y + 1)):
                    if 0 <= nx < w and 0 <= ny < h and ap[nx, ny] != 0 and not seen[ny][nx]:
                        seen[ny][nx] = True
                        comp.append((nx, ny))
            if len(comp) < min_px:
                for x, y in comp:
                    ap[x, y] = 0


def cleanup(img):
    img = img.convert("RGBA")
    px = img.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            if px[x, y][3] < ALPHA_CUT:
                px[x, y] = (0, 0, 0, 0)
    alpha = img.getchannel("A")
    ap = alpha.load()
    despeckle(ap, w, h, MIN_ISLAND)
    for y in range(h):
        for x in range(w):
            if ap[x, y] == 0:
                px[x, y] = (0, 0, 0, 0)
    return img


def main():
    with open(os.path.join(HERE, "manifest_final.json"), encoding="utf-8") as f:
        manifest = json.load(f)
    cache = {}
    borders = {}
    results = []
    for e in manifest:
        src = cache.get(e["src"])
        if src is None:
            src = cache[e["src"]] = Image.open(os.path.join(SRC_DIR, e["src"])).convert("RGBA")
        if e.get("clear"):
            # neighbouring pieces overlap this rect on the sheet; erase them from a copy before cropping
            src = src.copy()
            for r in e["clear"]:
                src.paste((0, 0, 0, 0), box(r))
        if e.get("op") == "hslice":
            L = src.crop(box(e["capL"]))
            R = src.crop(box(e["capR"]))
            h = L.height
            mid_w = e["out_w"] - L.width - R.width
            mid = src.crop(box(e["mid"])).resize((mid_w, h), Image.NEAREST)
            img = Image.new("RGBA", (e["out_w"], h))
            img.paste(L, (0, 0))
            img.paste(mid, (L.width, 0))
            img.paste(R, (L.width + mid_w, 0))
        else:
            img = src.crop(box(e["rect"]))
        img = cleanup(img)
        path = os.path.join(OUT_DIR, e["out"])
        os.makedirs(os.path.dirname(path), exist_ok=True)
        img.save(path)
        results.append((e["out"], img.size))
        if e.get("border"):
            borders[e["out"]] = e["border"]
    # Final has its own border file: Sample and Final share relative paths but not sizes.
    sp = os.path.join(HERE, "slices_final.json")
    with open(sp, "w", encoding="utf-8", newline="\n") as f:
        json.dump(borders, f, indent=2, sort_keys=True, ensure_ascii=False)
        f.write("\n")
    print("sprites written:", len(results))
    for o, s in results:
        print(o, s)


main()
