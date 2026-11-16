#!/usr/bin/env python
"""Slices Docs/아트원본/ui set sheets into Assets/Art/Final per manifest_final.json.
Run: python -I Tools/ArtCrop/slice_final.py   (writes borders to slices_final.json)

Optional post-process fields on a manifest entry (only with "scale"; all coordinates are 1x px of the
downscaled crop, applied in this order after cleanup, before scaling back up):
  "erase":     [[x, y, w, h, srcx], ...]  repaint the rect by copying column srcx (same rows) over every
                                          column of the rect. Use to remove ornaments from a plain band/card.
  "diff_only": true                       keep only the pixels that "erase" changed (the removed ornament),
                                          enclosed holes filled from the original. Gives the ornament alone.
  "post_crop": [x, y, w, h]               crop to this rect (after erase/diff_only).
  "trim":      true                       crop to the opaque bounding box."""
import json
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SRC_DIR = os.path.join(ROOT, "Docs", "아트원본", "ui set")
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


RED_MIN_R, RED_MAX_GB = 180, 60


def remove_stray_red(img):
    """Peel saturated-red fringe pixels that touch the transparent edge. Returns count removed."""
    px = img.load()
    w, h = img.size
    removed = 0
    while True:
        hit = []
        for y in range(h):
            for x in range(w):
                r, g, b, a = px[x, y]
                if a < ALPHA_CUT or not (r > RED_MIN_R and g < RED_MAX_GB and b < RED_MAX_GB):
                    continue
                for dx in (-1, 0, 1):
                    for dy in (-1, 0, 1):
                        nx, ny = x + dx, y + dy
                        if (dx or dy) and (not (0 <= nx < w and 0 <= ny < h) or px[nx, ny][3] < ALPHA_CUT):
                            hit.append((x, y))
                            break
                    else:
                        continue
                    break
        if not hit:
            return removed
        for x, y in hit:
            px[x, y] = (0, 0, 0, 0)
        removed += len(hit)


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


def erase_cols(img, rects):
    px = img.load()
    src = img.copy().load()
    for x, y, w, h, sx in rects:
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                px[xx, yy] = src[sx, yy]


def keep_diff(orig, erased):
    """Pixels of orig that differ from erased; transparent holes fully enclosed by kept pixels are refilled."""
    w, h = orig.size
    po, pe = orig.load(), erased.load()
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    pq = out.load()
    for y in range(h):
        for x in range(w):
            if po[x, y] != pe[x, y]:
                pq[x, y] = po[x, y]
    reach = [[False] * w for _ in range(h)]
    stack = [(x, y) for x in range(w) for y in (0, h - 1)] + [(x, y) for y in range(h) for x in (0, w - 1)]
    while stack:
        x, y = stack.pop()
        if not (0 <= x < w and 0 <= y < h) or reach[y][x] or pq[x, y][3] != 0:
            continue
        reach[y][x] = True
        stack += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    for y in range(h):
        for x in range(w):
            if pq[x, y][3] == 0 and not reach[y][x] and po[x, y][3] != 0:
                pq[x, y] = po[x, y]
    return out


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
        if e.get("scale"):
            num, den = e["scale"]
            assert img.width % den == 0 and img.height % den == 0, (e["out"], img.size, den)
            img = img.resize((img.width // den, img.height // den), Image.NEAREST)
            if e.get("redfix", True):
                img = cleanup(img)
                n = remove_stray_red(img)
                print("red px removed (1x):", e["out"], n)
            if e.get("erase"):
                orig = img.copy()
                erase_cols(img, e["erase"])
                if e.get("diff_only"):
                    img = keep_diff(orig, img)
            if e.get("post_crop"):
                img = img.crop(box(e["post_crop"]))
            if e.get("trim"):
                img = img.crop(img.getchannel("A").point(lambda v: 255 if v else 0).getbbox())
            img = img.resize((img.width * num, img.height * num), Image.NEAREST)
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
