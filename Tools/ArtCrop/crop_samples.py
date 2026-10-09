#!/usr/bin/env python
"""Regenerates every placeholder sprite under Assets/Art/Sample from the AI mockups in Docs/ui 문서.

Run from anywhere:   python -I Tools/ArtCrop/crop_samples.py
Reads manifest.json (same folder), writes the PNGs and Tools/ArtCrop/slices.json.

Manifest entry:
  {"out": "UI/ui_x.png", "src": "shopphase/shop_buying.png", "rect": [x, y, w, h],
   "op": "crop|hslice|fill_interior|colorkey|quadrant", ...params, "border": [L, B, R, T] | null}

All rects are in source-image pixel coordinates unless noted.
Common optional params (crop / fill_interior / colorkey), applied on the source copy BEFORE cropping:
  "fills":   [{"rect": [x,y,w,h], "from": [sx,sy]}]      solid fill with median of a 5x5 patch at "from";
             or {"rect": [x,y,w,h], "mode": "interp|interp_h|interp_v", "blur": px}   smooth fill blended from the pixels just outside the rect (optionally blurred)
  "patches": [{"src": [x,y,w,h], "dst": [x,y], "flip": "h|v|hv|null"}]   copy a region (optionally mirrored)
Ops:
  crop          plain crop of rect
  fill_interior crop, then fill "inner" (relative to rect) with the colour sampled at "from" (absolute src point)
  hslice        text-free stretchable piece: capL + mid (stretched to out_w - caps) + capR.
                "capL","mid","capR" are src rects; "mirror": "R" -> capR = flipped capL, "L" -> capL = flipped capR
  colorkey      crop, then make pixels near "key" ([r,g,b], or sampled at "from") transparent. "tol" = RGB distance,
                "flood" (default true) only removes key-coloured pixels connected to the crop border,
                "erode" (default 1) = px of near-key halo peeled off the silhouette ("halo" = radius factor, default 2.2), "despeckle" (default 10) = drop opaque islands smaller than N px, "soft": [t0,t1] = luminance ramp keying for black backgrounds
  (any op)      "mask": "ellipse" multiplies the alpha by the inscribed ellipse (round knobs / coins)
  quadrant      split the image 2x2, "grid": [col,row], "sub": [x,y,w,h] relative to that quadrant
"""
import json
import os
import sys
from collections import deque

from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
DOCS = os.path.join(ROOT, "Docs", "ui 문서")
OUT_ROOT = os.path.join(ROOT, "Assets", "Art", "Sample")

_cache = {}


def load(src):
    if src not in _cache:
        _cache[src] = Image.open(os.path.join(DOCS, *src.split("/"))).convert("RGBA")
    return _cache[src].copy()


def box(r):
    return (r[0], r[1], r[0] + r[2], r[1] + r[3])


def median_color(img, pt, half=2):
    xs, ys = pt
    px = []
    for y in range(ys - half, ys + half + 1):
        for x in range(xs - half, xs + half + 1):
            if 0 <= x < img.width and 0 <= y < img.height:
                px.append(img.getpixel((x, y)))
    return tuple(sorted(p[c] for p in px)[len(px) // 2] for c in range(4))


def flip(im, mode):
    if mode in ("h", "hv"):
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    if mode in ("v", "hv"):
        im = im.transpose(Image.FLIP_TOP_BOTTOM)
    return im


def interp_fill(img, ref, r, mode="interp", blur=0):
    x0, y0, w, h = r
    W, H = ref.size

    def at(x, y):
        return ref.getpixel((min(max(x, 0), W - 1), min(max(y, 0), H - 1)))

    for j in range(h):
        for i in range(w):
            fx = (i + 1) / float(w + 1)
            fy = (j + 1) / float(h + 1)
            l, rr = at(x0 - 1, y0 + j), at(x0 + w, y0 + j)
            t, b = at(x0 + i, y0 - 1), at(x0 + i, y0 + h)
            hz = [l[c] * (1 - fx) + rr[c] * fx for c in range(4)]
            vt = [t[c] * (1 - fy) + b[c] * fy for c in range(4)]
            if mode == "interp_h":
                px = tuple(int(round(hz[c])) for c in range(4))
            elif mode == "interp_v":
                px = tuple(int(round(vt[c])) for c in range(4))
            else:
                px = tuple(int(round((hz[c] + vt[c]) / 2.0)) for c in range(4))
            img.putpixel((x0 + i, y0 + j), px)
    if blur:
        region = img.crop((x0, y0, x0 + w, y0 + h)).filter(ImageFilter.GaussianBlur(blur))
        img.paste(region, (x0, y0))


def pre_edit(img, e):
    ref = img.copy()
    for f in e.get("fills", []):
        if f.get("mode") in ("interp", "interp_h", "interp_v"):
            interp_fill(img, ref, f["rect"], f["mode"], f.get("blur", 0))
            continue
        col = median_color(ref, f["from"])
        img.paste(Image.new("RGBA", (f["rect"][2], f["rect"][3]), col), (f["rect"][0], f["rect"][1]))
    for p in e.get("patches", []):
        piece = flip(ref.crop(box(p["src"])), p.get("flip"))
        img.paste(piece, tuple(p["dst"]))
    return img


def op_crop(e):
    img = pre_edit(load(e["src"]), e)
    return img.crop(box(e["rect"]))


def op_fill_interior(e):
    img = pre_edit(load(e["src"]), e)
    ref = load(e["src"])
    out = img.crop(box(e["rect"]))
    inner = e.get("inner")
    if inner:
        col = median_color(ref, e["from"])
        out.paste(Image.new("RGBA", (inner[2], inner[3]), col), (inner[0], inner[1]))
    return out


def op_hslice(e):
    img = load(e["src"])
    mirror = e.get("mirror")
    capL = box(e["capL"]) if e.get("capL") else None
    capR = box(e["capR"]) if e.get("capR") else None
    L = img.crop(capL) if capL else flip(img.crop(capR), "h")
    R = img.crop(capR) if capR else flip(img.crop(capL), "h")
    if mirror == "R":
        R = flip(L, "h")
    if mirror == "L":
        L = flip(R, "h")
    h = L.height
    mid = img.crop(box(e["mid"]))
    mid_w = e["out_w"] - L.width - R.width
    mid = mid.resize((mid_w, h), Image.NEAREST)
    out = Image.new("RGBA", (e["out_w"], h))
    out.paste(L, (0, 0))
    out.paste(mid, (L.width, 0))
    out.paste(R, (L.width + mid_w, 0))
    return out


def dist(a, b):
    return ((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 + (a[2] - b[2]) ** 2) ** 0.5


def erode_alpha(alpha, n):
    w, h = alpha.size
    for _ in range(n):
        padded = Image.new("L", (w + 2, h + 2), 0)
        padded.paste(alpha, (1, 1))
        # replicate the border so the crop edge itself never erodes
        for x in range(w + 2):
            padded.putpixel((x, 0), alpha.getpixel((min(max(x - 1, 0), w - 1), 0)))
            padded.putpixel((x, h + 1), alpha.getpixel((min(max(x - 1, 0), w - 1), h - 1)))
        for y in range(h + 2):
            padded.putpixel((0, y), alpha.getpixel((0, min(max(y - 1, 0), h - 1))))
            padded.putpixel((w + 1, y), alpha.getpixel((w - 1, min(max(y - 1, 0), h - 1))))
        alpha = padded.filter(ImageFilter.MinFilter(3)).crop((1, 1, w + 1, h + 1))
    return alpha


def op_colorkey(e):
    img = pre_edit(load(e["src"]), e)
    ref = load(e["src"])
    out = img.crop(box(e["rect"]))
    w, h = out.size
    px = out.load()
    if e.get("soft"):
        t0, t1 = e["soft"]
        for y in range(h):
            for x in range(w):
                r, g, b, _ = px[x, y]
                m = max(r, g, b)
                a = max(0.0, min(1.0, (m - t0) / float(t1 - t0)))
                if a <= 0:
                    px[x, y] = (0, 0, 0, 0)
                else:
                    f = 1.0 / a
                    px[x, y] = (min(255, int(r * f)), min(255, int(g * f)), min(255, int(b * f)), int(a * 255))
        return out
    key = tuple(e["key"]) if e.get("key") else median_color(ref, e["from"])[:3]
    tol = e.get("tol", 40)
    kill = [[dist(px[x, y], key) <= tol for x in range(w)] for y in range(h)]
    if e.get("flood", True):
        seen = [[False] * w for _ in range(h)]
        dq = deque()
        border_pts = [(x, y) for x in range(w) for y in (0, h - 1)] + [(x, y) for y in range(h) for x in (0, w - 1)]
        for x, y in border_pts:
            if kill[y][x] and not seen[y][x]:
                seen[y][x] = True
                dq.append((x, y))
        while dq:
            x, y = dq.popleft()
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= nx < w and 0 <= ny < h and kill[ny][nx] and not seen[ny][nx]:
                    seen[ny][nx] = True
                    dq.append((nx, ny))
        kill = seen
    alpha = Image.new("L", (w, h), 255)
    ap = alpha.load()
    for y in range(h):
        for x in range(w):
            if kill[y][x]:
                ap[x, y] = 0
    # halo removal: peel up to "erode" px off the silhouette, but only pixels that are still close to the key colour
    # (anti-aliased edge pixels), so thin dark outlines and dark item faces survive
    peel = key_peel = e.get("erode", 1)
    rad = tol * e.get("halo", 2.2)
    for _ in range(peel):
        edge = []
        for y in range(h):
            for x in range(w):
                if ap[x, y] == 0:
                    continue
                for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                    if 0 <= nx < w and 0 <= ny < h and ap[nx, ny] == 0 and dist(px[x, y], key) <= rad:
                        edge.append((x, y))
                        break
        for x, y in edge:
            ap[x, y] = 0
    despeckle(ap, w, h, e.get("despeckle", 10))
    out.putalpha(alpha)
    return out


def despeckle(ap, w, h, min_px):
    """Removes opaque islands smaller than min_px (leftover row-separator lines, stray text pixels)."""
    if not min_px:
        return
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


def op_quadrant(e):
    img = load(e["src"])
    qw, qh = img.width // 2, img.height // 2
    c, r = e["grid"]
    q = img.crop((c * qw, r * qh, c * qw + qw, r * qh + qh))
    return q.crop(box(e["sub"]))


OPS = {
    "crop": op_crop,
    "fill_interior": op_fill_interior,
    "hslice": op_hslice,
    "colorkey": op_colorkey,
    "quadrant": op_quadrant,
}


def main():
    with open(os.path.join(HERE, "manifest.json"), encoding="utf-8") as f:
        manifest = json.load(f)
    slices = {}
    for e in manifest:
        out = OPS[e["op"]](e)
        if e.get("mask") == "ellipse":
            from PIL import ImageDraw
            m = Image.new("L", out.size, 0)
            ImageDraw.Draw(m).ellipse((0, 0, out.width - 1, out.height - 1), fill=255)
            a = out.getchannel("A")
            from PIL import ImageChops
            out.putalpha(ImageChops.multiply(a, m))
        path = os.path.join(OUT_ROOT, *e["out"].split("/"))
        os.makedirs(os.path.dirname(path), exist_ok=True)
        out.save(path)
        if e.get("border"):
            slices[e["out"]] = e["border"]
    with open(os.path.join(HERE, "slices.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(slices, f, indent=2, ensure_ascii=False, sort_keys=True)
        f.write("\n")
    print("wrote %d sprites, %d slice entries" % (len(manifest), len(slices)))


if __name__ == "__main__":
    sys.exit(main())
