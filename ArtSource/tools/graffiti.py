"""
IRON CLASH street-art branding generator (art direction: Industrial Street).

Everything is drawn from scratch: letterforms are our own stroke definitions (no fonts), the emblem is a
cog with a lightning bolt, and splatter, drips and overspray are procedural. Re-run to regenerate.

  python ArtSource/tools/graffiti.py

Writes to ArtSource/out/Graffiti/ and copies the logo into the Unity project:
  logo.png          full graffiti logo with splatter (transparent background), floor decal and title art
  logo_clean.png    logo without splatter, for UI
  tag_slash.png     side decal for robots: paint slashes with drips
  tag_ic.png        compact "IC" tag
  hazard_stripes.png  tileable yellow/black diagonal stripes, worn
"""
import math
import os
import random
import shutil

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "ArtSource", "out", "Graffiti")
UNITY_BRANDING = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Art", "Branding")

# Street palette (Art bible section 3)
INK = (14, 14, 18)
MAGENTA = (255, 45, 149)
CYAN = (33, 212, 253)
YELLOW = (255, 204, 0)
ORANGE = (255, 122, 0)
WHITE = (245, 246, 248)
STEEL = (170, 180, 195)

# Glyphs as thick strokes in a unit box (x right, y down). Our own block-graffiti alphabet.
GLYPHS = {
    "I": ([[(0.15, 0.0), (0.85, 0.0)], [(0.5, 0.0), (0.5, 1.0)], [(0.15, 1.0), (0.85, 1.0)]], 0.62),
    "R": ([[(0.12, 1.0), (0.12, 0.0), (0.68, 0.0), (0.9, 0.14), (0.9, 0.36), (0.68, 0.5), (0.12, 0.5)],
           [(0.5, 0.5), (0.92, 1.0)]], 0.82),
    "O": ([[(0.27, 0.0), (0.73, 0.0), (0.94, 0.2), (0.94, 0.8), (0.73, 1.0), (0.27, 1.0), (0.06, 0.8),
            (0.06, 0.2), (0.27, 0.0)]], 0.9),
    "N": ([[(0.12, 1.0), (0.12, 0.0), (0.88, 1.0), (0.88, 0.0)]], 0.86),
    "C": ([[(0.94, 0.14), (0.74, 0.0), (0.27, 0.0), (0.06, 0.2), (0.06, 0.8), (0.27, 1.0), (0.74, 1.0),
            (0.94, 0.86)]], 0.84),
    "L": ([[(0.14, 0.0), (0.14, 1.0), (0.9, 1.0)]], 0.72),
    "A": ([[(0.06, 1.0), (0.38, 0.0), (0.62, 0.0), (0.94, 1.0)], [(0.24, 0.64), (0.76, 0.64)]], 0.92),
    "S": ([[(0.93, 0.1), (0.74, 0.0), (0.26, 0.0), (0.08, 0.16), (0.08, 0.34), (0.26, 0.5), (0.74, 0.5),
            (0.92, 0.66), (0.92, 0.84), (0.74, 1.0), (0.26, 1.0), (0.07, 0.9)]], 0.84),
    "H": ([[(0.12, 0.0), (0.12, 1.0)], [(0.88, 0.0), (0.88, 1.0)], [(0.12, 0.5), (0.88, 0.5)]], 0.86),
    "B": ([[(0.12, 1.0), (0.12, 0.0), (0.68, 0.0), (0.88, 0.12), (0.88, 0.36), (0.68, 0.5), (0.12, 0.5)],
           [(0.68, 0.5), (0.92, 0.64), (0.92, 0.88), (0.72, 1.0), (0.12, 1.0)]], 0.82),
    "T": ([[(0.05, 0.0), (0.95, 0.0)], [(0.5, 0.0), (0.5, 1.0)]], 0.8),
    "V": ([[(0.05, 0.0), (0.5, 1.0), (0.95, 0.0)]], 0.9),
    "K": ([[(0.12, 0.0), (0.12, 1.0)], [(0.9, 0.0), (0.14, 0.55)], [(0.4, 0.42), (0.92, 1.0)]], 0.84),
    "E": ([[(0.9, 0.0), (0.12, 0.0), (0.12, 1.0), (0.9, 1.0)], [(0.12, 0.5), (0.75, 0.5)]], 0.76),
    "0": ([[(0.27, 0.0), (0.73, 0.0), (0.92, 0.2), (0.92, 0.8), (0.73, 1.0), (0.27, 1.0), (0.08, 0.8), (0.08, 0.2), (0.27, 0.0)]], 0.72),
    "1": ([[(0.2, 0.2), (0.55, 0.0), (0.55, 1.0)]], 0.55),
    "2": ([[(0.1, 0.16), (0.3, 0.0), (0.72, 0.0), (0.9, 0.16), (0.9, 0.38), (0.12, 1.0), (0.92, 1.0)]], 0.74),
    "3": ([[(0.1, 0.03), (0.9, 0.03), (0.45, 0.45), (0.72, 0.45), (0.92, 0.62), (0.92, 0.84), (0.72, 1.0), (0.1, 0.95)]], 0.74),
    "4": ([[(0.72, 1.0), (0.72, 0.0), (0.08, 0.7), (0.95, 0.7)]], 0.76),
    "5": ([[(0.9, 0.0), (0.16, 0.0), (0.12, 0.46), (0.72, 0.42), (0.92, 0.6), (0.92, 0.84), (0.72, 1.0), (0.1, 0.95)]], 0.74),
    "6": ([[(0.85, 0.05), (0.4, 0.0), (0.1, 0.35), (0.08, 0.8), (0.28, 1.0), (0.72, 1.0), (0.92, 0.8), (0.92, 0.62), (0.72, 0.45), (0.12, 0.5)]], 0.74),
    "7": ([[(0.08, 0.0), (0.92, 0.0), (0.4, 1.0)]], 0.72),
    "8": ([[(0.3, 0.5), (0.12, 0.33), (0.12, 0.14), (0.3, 0.0), (0.7, 0.0), (0.88, 0.14), (0.88, 0.33), (0.7, 0.5), (0.3, 0.5),
            (0.08, 0.68), (0.08, 0.86), (0.28, 1.0), (0.72, 1.0), (0.92, 0.86), (0.92, 0.68), (0.7, 0.5)]], 0.74),
    "9": ([[(0.88, 0.5), (0.28, 0.55), (0.08, 0.38), (0.08, 0.18), (0.28, 0.0), (0.72, 0.0), (0.92, 0.2), (0.9, 0.65), (0.6, 1.0), (0.15, 0.95)]], 0.74),
    ":": ([[(0.5, 0.22), (0.5, 0.3)], [(0.5, 0.72), (0.5, 0.8)]], 0.32),
    "P": ([[(0.12, 1.0), (0.12, 0.0), (0.7, 0.0), (0.9, 0.15), (0.9, 0.38), (0.7, 0.52), (0.12, 0.52)]], 0.8),
    "Y": ([[(0.06, 0.0), (0.5, 0.5), (0.94, 0.0)], [(0.5, 0.5), (0.5, 1.0)]], 0.86),
    "D": ([[(0.12, 0.0), (0.12, 1.0), (0.66, 1.0), (0.9, 0.78), (0.9, 0.22), (0.66, 0.0), (0.12, 0.0)]], 0.84),
    "U": ([[(0.12, 0.0), (0.12, 0.78), (0.32, 1.0), (0.68, 1.0), (0.88, 0.78), (0.88, 0.0)]], 0.84),
    "M": ([[(0.1, 1.0), (0.1, 0.0), (0.5, 0.55), (0.9, 0.0), (0.9, 1.0)]], 0.96),
    "Q": ([[(0.27, 0.0), (0.73, 0.0), (0.94, 0.2), (0.94, 0.8), (0.73, 1.0), (0.27, 1.0), (0.06, 0.8), (0.06, 0.2), (0.27, 0.0)],
           [(0.62, 0.7), (0.98, 1.05)]], 0.9),
    "G": ([[(0.92, 0.12), (0.74, 0.0), (0.27, 0.0), (0.06, 0.2), (0.06, 0.8), (0.27, 1.0), (0.74, 1.0), (0.92, 0.85), (0.92, 0.55), (0.55, 0.55)]], 0.86),
    "F": ([[(0.9, 0.0), (0.12, 0.0), (0.12, 1.0)], [(0.12, 0.5), (0.72, 0.5)]], 0.74),
}


def glyph_mask(ch, height, stroke):
    strokes, width_ratio = GLYPHS[ch]
    w = int(height * width_ratio) + stroke
    h = height + stroke
    img = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(img)
    for poly in strokes:
        pts = [(stroke / 2 + x * (w - stroke), stroke / 2 + y * (h - stroke)) for x, y in poly]
        d.line(pts, fill=255, width=stroke, joint="curve")
        for p in (pts[0], pts[-1]):  # squared-off caps with a slight round
            r = stroke / 2
            d.rectangle([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=255)
    return img


def word_mask(text, height, stroke, rng, tilt=0.0, overlap=0.12, bounce=0.06):
    """Letters placed with overlap, per-letter rotation and baseline bounce, then sheared for energy."""
    letters = []
    for ch in text:
        m = glyph_mask(ch, height, stroke)
        m = m.rotate(rng.uniform(-7, 7), resample=Image.BICUBIC, expand=True)
        scale = rng.uniform(0.92, 1.08)
        m = m.resize((int(m.width * scale), int(m.height * scale)), Image.BICUBIC)
        letters.append(m)
    total_w = sum(m.width for m in letters) - int(height * overlap) * (len(letters) - 1) + 40
    canvas = Image.new("L", (total_w, int(height * 1.8)), 0)
    x = 20
    for m in letters:
        y = int(height * 0.3 + rng.uniform(-bounce, bounce) * height)
        canvas.paste(Image.new("L", m.size, 255), (x, y), m)
        x += m.width - int(height * overlap)
    # Shear to the right (italic energy) and a small overall tilt
    shear = 0.22
    canvas = canvas.transform((canvas.width + int(canvas.height * shear), canvas.height), Image.AFFINE,
                              (1, shear, -canvas.height * shear, 0, 1, 0), resample=Image.BICUBIC)
    return canvas.rotate(tilt, resample=Image.BICUBIC, expand=True)


def gradient(size, top, bottom):
    w, h = size
    t = np.linspace(0, 1, h)[:, None, None]
    arr = (np.array(top)[None, None, :] * (1 - t) + np.array(bottom)[None, None, :] * t).repeat(w, axis=1)
    return Image.fromarray(arr.astype(np.uint8), "RGB")


def dilate(mask, px):
    out = mask
    while px > 0:
        k = min(px, 7) * 2 + 1
        out = out.filter(ImageFilter.MaxFilter(k))
        px -= min(px, 7)
    return out


def shift(mask, dx, dy):
    return ImageChops.offset(mask, dx, dy)


def styled_word(text, height, fill_top, fill_bottom, outer, rng, tilt):
    stroke = int(height * 0.27)
    core = word_mask(text, height, stroke, rng, tilt=tilt)
    pad = 120
    big = Image.new("L", (core.width + pad * 2, core.height + pad * 2), 0)
    big.paste(core, (pad, pad))
    core = big
    outline = dilate(core, int(height * 0.06))
    outer_ring = dilate(outline, int(height * 0.05))

    layer = Image.new("RGBA", core.size, (0, 0, 0, 0))
    # Outer colour stroke, then a 3D extrusion going down-right, then the black outline, then the fill.
    layer.paste(Image.new("RGBA", core.size, (*outer, 255)), (0, 0), outer_ring)
    ext = Image.new("L", core.size, 0)
    for i in range(1, int(height * 0.1)):
        ext = ImageChops.lighter(ext, shift(outline, i, i))
    layer.paste(Image.new("RGBA", core.size, (*INK, 255)), (0, 0), ext)
    layer.paste(Image.new("RGBA", core.size, (*INK, 255)), (0, 0), outline)
    fill = gradient(core.size, fill_top, fill_bottom).convert("RGBA")
    layer.paste(fill, (0, 0), core)
    # Shine: a soft diagonal highlight band clipped to the letters
    shine = Image.new("L", core.size, 0)
    sd = ImageDraw.Draw(shine)
    for i in range(0, core.width, height):
        sd.polygon([(i, 0), (i + height * 0.25, 0), (i - height * 0.4, core.height), (i - height * 0.65, core.height)], fill=70)
    shine = ImageChops.multiply(shine.filter(ImageFilter.GaussianBlur(6)), core)
    layer.paste(Image.new("RGBA", core.size, (255, 255, 255, 255)), (0, 0), shine)
    # Inner highlight lines along the top edge of each stroke
    top_edge = ImageChops.subtract(core, shift(core, 0, int(stroke * 0.18)))
    layer.paste(Image.new("RGBA", core.size, (255, 255, 255, 255)), (0, 0), top_edge.point(lambda v: v * 0.55))
    return layer, outer_ring


# ------------------------------------------------------------------ logo v2: chiselled wildstyle-lite

# Arrowhead spikes added to some stroke ends: (stroke index, "start" | "end", length in heights)
SPIKES = {"N": [(0, "end", 0.32)], "H": [(2, "end", 0.3)], "R": [(1, "end", 0.28)], "L": [(0, "end", 0.3)],
          "C": [(0, "start", 0.22)], "A": [(0, "end", 0.22)]}


def _sharp_stroke(d, pts, h, miter_limit=2.6):
    """Draws a thick polyline with mitred (sharp) corners as quads plus joint wedges."""
    P = [np.array(p, dtype=float) for p in pts]
    norms = []
    for a, b in zip(P[:-1], P[1:]):
        v = b - a
        L = float(np.hypot(*v)) or 1.0
        dv = v / L
        norms.append(np.array([-dv[1], dv[0]]))
    for (a, b), n in zip(zip(P[:-1], P[1:]), norms):
        d.polygon([tuple(a + n * h), tuple(b + n * h), tuple(b - n * h), tuple(a - n * h)], fill=255)
    for k in range(1, len(P) - 1):
        n1, n2 = norms[k - 1], norms[k]
        m = n1 + n2
        mlen = float(np.hypot(*m))
        if mlen < 1e-6:
            continue
        m = m / mlen
        cos_half = max(1e-3, float(np.dot(m, n1)))
        miter = h / cos_half
        for sgn in (1, -1):
            p0, p2 = P[k] + sgn * n1 * h, P[k] + sgn * n2 * h
            if miter <= miter_limit * h:
                d.polygon([tuple(P[k]), tuple(p0), tuple(P[k] + sgn * m * miter), tuple(p2)], fill=255)
            else:
                d.polygon([tuple(P[k]), tuple(p0), tuple(p2)], fill=255)


def glyph_mask_sharp(ch, height, stroke):
    strokes, width_ratio = GLYPHS[ch]
    room = int(height * 0.35)
    w = int(height * width_ratio) + stroke + room * 2
    h = height + stroke + room * 2
    img = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(img)
    gw, gh = w - stroke - room * 2, h - stroke - room * 2
    off = stroke / 2 + room
    for poly in strokes:
        pts = [(off + x * gw, off + y * gh) for x, y in poly]
        if pts[0] == pts[-1]:
            pts = pts + [pts[1]]  # close the loop with a proper mitred corner
        _sharp_stroke(d, pts, stroke / 2)
    for idx, end, length in SPIKES.get(ch, []):
        pts = [(off + x * gw, off + y * gh) for x, y in strokes[idx]]
        a, b = (pts[1], pts[0]) if end == "start" else (pts[-2], pts[-1])
        vx, vy = b[0] - a[0], b[1] - a[1]
        L = math.hypot(vx, vy) or 1
        vx, vy = vx / L, vy / L
        nx, ny = -vy, vx
        r = stroke * 0.5
        tip = (b[0] + vx * height * length, b[1] + vy * height * length)
        d.polygon([(b[0] + nx * r * 1.5, b[1] + ny * r * 1.5), tip, (b[0] - nx * r * 1.5, b[1] - ny * r * 1.5)], fill=255)
    return img.crop(img.getbbox())


def multi_gradient(size, stops):
    """Vertical gradient through several colour stops [(t, rgb), ...]."""
    w, h = size
    t = np.linspace(0, 1, max(1, h))
    ts = [s[0] for s in stops]
    cols = np.array([s[1] for s in stops], dtype=float)
    arr = np.stack([np.interp(t, ts, cols[:, c]) for c in range(3)], axis=1)
    arr = np.repeat(arr[:, None, :], w, axis=1)
    return Image.fromarray(arr.astype(np.uint8), "RGB")


def grunge_layer(size, rng, dark=(20, 20, 24), light=(255, 255, 255)):
    """Speckle and fine scratches over painted letters so they read as real spray paint on metal."""
    w, h = size
    g = np.random.default_rng(rng.randint(0, 1 << 30))
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    speck = (g.random((h, w)) < 0.0025).astype(np.uint8) * 140
    blob = Image.fromarray(speck, "L").filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(0.6))
    layer.paste(Image.new("RGBA", size, (*dark, 255)), (0, 0), blob)
    d = ImageDraw.Draw(layer)
    for _ in range(int(w * h / 9000)):
        x, y = rng.uniform(0, w), rng.uniform(0, h)
        ang = rng.uniform(-0.5, 0.5)
        L = rng.uniform(15, 90)
        d.line([(x, y), (x + math.cos(ang) * L, y + math.sin(ang) * L)], fill=(*light, rng.randint(40, 110)), width=1)
    return layer


def styled_word_v2(text, height, stops, outer, rng, tilt, overlap=0.06):
    stroke = int(height * 0.27)
    letters = []
    for ch in text:
        m = glyph_mask_sharp(ch, height, stroke)
        m = m.rotate(rng.uniform(-6, 6), resample=Image.BICUBIC, expand=True)
        sc = rng.uniform(0.94, 1.08)
        letters.append(m.resize((int(m.width * sc), int(m.height * sc)), Image.BICUBIC))
    pad = 160
    total_w = sum(m.width for m in letters) - int(height * overlap) * (len(letters) - 1) + pad * 2
    core = Image.new("L", (total_w, int(height * 1.9) + pad * 2), 0)
    x = pad
    for m in letters:
        y = pad + int(height * 0.15 + rng.uniform(-0.06, 0.06) * height)
        core.paste(Image.new("L", m.size, 255), (x, y), m)
        x += m.width - int(height * overlap)
    shear = 0.2
    core = core.transform((core.width + int(core.height * shear), core.height), Image.AFFINE,
                          (1, shear, -core.height * shear, 0, 1, 0), resample=Image.BICUBIC)
    core = core.rotate(tilt, resample=Image.BICUBIC, expand=True)
    core = core.point(lambda v: 255 if v > 110 else 0)  # crisp edges
    outline = dilate(core, int(height * 0.065))
    white_ring = dilate(outline, int(height * 0.025))
    outer_ring = dilate(white_ring, int(height * 0.05))

    layer = Image.new("RGBA", core.size, (0, 0, 0, 0))
    layer.paste(Image.new("RGBA", core.size, (*outer, 255)), (0, 0), outer_ring)
    layer.paste(Image.new("RGBA", core.size, (*WHITE, 255)), (0, 0), white_ring)
    depth = int(height * 0.14)   # deep extrusion, shaded from charcoal to black
    for i in range(depth, 0, -1):
        shade = int(60 * (1 - i / depth))
        layer.paste(Image.new("RGBA", core.size, (shade, shade, shade + 4, 255)), (0, 0), shift(outline, i, i))
    layer.paste(Image.new("RGBA", core.size, (*INK, 255)), (0, 0), outline)
    bbox = core.getbbox()
    band = multi_gradient((core.width, bbox[3] - bbox[1]), stops).convert("RGBA")
    fill = Image.new("RGBA", core.size, (0, 0, 0, 0))
    fill.paste(band, (0, bbox[1]))
    layer.paste(fill, (0, 0), core)
    k = max(3, int(stroke * 0.12))   # chisel bevel: light top-left, shade bottom-right
    hi = ImageChops.subtract(core, shift(core, k, k))
    lo = ImageChops.subtract(core, shift(core, -k, -k))
    layer.paste(Image.new("RGBA", core.size, (255, 255, 255, 255)), (0, 0), hi.point(lambda v: int(v * 0.7)))
    layer.paste(Image.new("RGBA", core.size, (0, 0, 0, 255)), (0, 0), lo.point(lambda v: int(v * 0.35)))
    g = grunge_layer(core.size, rng)
    g.putalpha(ImageChops.multiply(g.split()[3], core))
    layer.alpha_composite(g)
    return layer, outer_ring


def starburst(size, rng, colors):
    """Explosive spiky paint burst behind the logo, in layers, with splats around it."""
    w, h = size
    img = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx, cy = w * 0.52, h * 0.55
    for li, col in enumerate(colors):
        scale = 1.0 - li * 0.18
        pts = []
        n = 34
        for i in range(n):
            a = math.tau * i / n + rng.uniform(-0.05, 0.05)
            r = (rng.uniform(0.32, 0.5) if i % 2 == 0 else rng.uniform(0.18, 0.26)) * scale
            pts.append((cx + math.cos(a) * r * w, cy + math.sin(a) * r * h * 0.95))
        d.polygon(pts, fill=(*col, 245))
    for _ in range(60):
        col = rng.choice(colors)
        a = rng.uniform(0, math.tau)
        rr = rng.uniform(0.38, 0.6)
        x, y = cx + math.cos(a) * rr * w, cy + math.sin(a) * rr * h * 0.9
        r = rng.uniform(3, 18)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(*col, 240))
    return img.filter(ImageFilter.GaussianBlur(0.7))


def make_logo_v2(seed=21):
    rng = random.Random(seed)
    chrome = [(0.0, (252, 252, 254)), (0.40, (205, 212, 222)), (0.50, (88, 96, 110)), (0.60, (168, 176, 190)), (1.0, (238, 241, 246))]
    hot = [(0.0, (255, 238, 96)), (0.45, (255, 192, 22)), (0.56, (250, 138, 0)), (1.0, (212, 64, 0))]
    iron, _ = styled_word_v2("IRON", 270, chrome, CYAN, rng, tilt=6)
    clash, _ = styled_word_v2("CLASH", 310, hot, MAGENTA, rng, tilt=4)
    iron = iron.crop(iron.getbbox())
    clash = clash.crop(clash.getbbox())
    W = max(iron.width, clash.width) + 340
    H = iron.height + clash.height + 300
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas.alpha_composite(starburst((W, H), rng, [MAGENTA, CYAN, INK]))
    canvas.alpha_composite(splatter((W, H), rng, [MAGENTA, CYAN, YELLOW], count=40, drips=18))
    ix, iy = int(W * 0.5 - iron.width * 0.58), 200
    cx_, cy_ = int(W * 0.5 - clash.width * 0.44), iy + int(iron.height * 0.72)
    canvas.alpha_composite(clash, (cx_, cy_))
    canvas.alpha_composite(iron, (ix, iy))
    # Gold crown over the first letters, as in the owner's concept art
    c = crown(230)
    canvas.alpha_composite(c, (max(0, ix + int(iron.width * 0.12)), max(0, iy - int(c.height * 0.72))))
    return canvas.crop(canvas.getbbox())


def crown(size, tilt=-8):
    """Gold crown (owner's concept art): five points with ball tips, a jewelled band, gold gradient, black outline."""
    W, H = int(size * 1.3), size
    mask = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(mask)
    base_y, top_y = H * 0.86, H * 0.18
    pts = [(W * 0.08, base_y)]
    peaks = 5
    for i in range(peaks):
        x_peak = W * (0.08 + 0.84 * i / (peaks - 1))
        y_peak = top_y if i % 2 == 0 else top_y + H * 0.1
        if i > 0:
            pts.append((W * (0.08 + 0.84 * (i - 0.5) / (peaks - 1)), H * 0.55))
        pts.append((x_peak, y_peak))
    pts.append((W * 0.92, base_y))
    d.polygon(pts, fill=255)
    for i in range(peaks):
        x_peak = W * (0.08 + 0.84 * i / (peaks - 1))
        y_peak = top_y if i % 2 == 0 else top_y + H * 0.1
        r = H * 0.07
        d.ellipse([x_peak - r, y_peak - r * 1.6, x_peak + r, y_peak + r * 0.4], fill=255)
    d.rectangle([W * 0.06, base_y - H * 0.16, W * 0.94, base_y + H * 0.04], fill=255)
    gold = multi_gradient((W, H), [(0.0, (255, 240, 150)), (0.45, (250, 196, 40)), (0.7, (205, 130, 10)), (1.0, (150, 85, 5))]).convert("RGBA")
    out = Image.new("RGBA", (W + 40, H + 40), (0, 0, 0, 0))
    big = Image.new("L", out.size, 0)
    big.paste(mask, (20, 20))
    out.paste(Image.new("RGBA", out.size, (*INK, 255)), (0, 0), dilate(big, 7))
    gl = Image.new("RGBA", out.size, (0, 0, 0, 0))
    gl.paste(gold, (20, 20))
    out.paste(gl, (0, 0), big)
    od = ImageDraw.Draw(out)
    band_y = 20 + base_y - H * 0.06
    for k, col in enumerate([(220, 30, 60), (40, 120, 255), (220, 30, 60)]):   # jewels on the band
        cx = 20 + W * (0.3 + 0.2 * k)
        od.ellipse([cx - H * 0.06, band_y - H * 0.06, cx + H * 0.06, band_y + H * 0.06], fill=col, outline=INK, width=3)
    hi = ImageChops.subtract(big, shift(big, 4, 4))
    out.paste(Image.new("RGBA", out.size, (255, 255, 255, 255)), (0, 0), hi.point(lambda v: int(v * 0.6)))
    return out.rotate(tilt, resample=Image.BICUBIC, expand=True)


def emblem(size):
    """Original emblem: a cog with a lightning bolt through it."""
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = size / 2
    teeth, r_out, r_in = 10, size * 0.46, size * 0.36
    pts = []
    for i in range(teeth * 2):
        a0 = math.pi * 2 * i / (teeth * 2)
        r = r_out if i % 2 == 0 else r_in
        for da in (-0.11, 0.11):
            a = a0 + da
            pts.append((c + math.cos(a) * r, c + math.sin(a) * r))
    d.polygon(pts, fill=(*INK, 255))
    inner = [(c + math.cos(a) * (r_in - size * 0.05), c + math.sin(a) * (r_in - size * 0.05)) for a in np.linspace(0, 2 * math.pi, 48)]
    d.polygon(inner, fill=(*YELLOW, 255))
    bolt = [(0.56, 0.12), (0.3, 0.55), (0.48, 0.55), (0.4, 0.9), (0.72, 0.42), (0.53, 0.42), (0.64, 0.12)]
    d.polygon([(x * size, y * size) for x, y in bolt], fill=(*INK, 255))
    bolt_in = [(0.55, 0.19), (0.37, 0.51), (0.52, 0.51), (0.46, 0.78), (0.66, 0.46), (0.5, 0.46), (0.59, 0.19)]
    d.polygon([(x * size, y * size) for x, y in bolt_in], fill=(*WHITE, 255))
    return img


def splatter(size, rng, colors, count=90, drips=22):
    """Paint splash behind the logo: a clustered central splat, short tapered flicks, and drips that run
    down from under the letters (tapering, with a bead at the end)."""
    w, h = size
    img = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx, cy = w * 0.5, h * 0.55
    # Central splat: overlapping circles in a few colours
    for _ in range(count):
        col = rng.choice(colors)
        ang = rng.uniform(0, math.tau)
        dist = abs(rng.gauss(0, 0.16)) * w
        x, y = cx + math.cos(ang) * dist, cy + math.sin(ang) * dist * 0.5
        r = max(3, rng.expovariate(1 / (w * 0.018)) * (1.4 - min(1.0, dist / (w * 0.4))))
        d.ellipse([x - r, y - r, x + r, y + r], fill=(*col, 240))
        # Short tapered flick pointing away from the centre
        if rng.random() < 0.25 and dist > w * 0.12:
            L = r * rng.uniform(2.5, 5)
            nx, ny = math.cos(ang), math.sin(ang) * 0.5
            px, py = -ny, nx
            d.polygon([(x + px * r * 0.6, y + py * r * 0.6), (x + nx * L, y + ny * L), (x - px * r * 0.6, y - py * r * 0.6)],
                      fill=(*col, 230))
    # Drips from the bottom edge of the splash zone
    for _ in range(drips):
        col = rng.choice(colors)
        x = cx + rng.uniform(-0.27, 0.27) * w
        y0 = cy + rng.uniform(0.1, 0.18) * h
        length = rng.uniform(0.03, 0.09) * h
        wt = rng.uniform(16, 32)
        d.polygon([(x - wt / 2, y0), (x + wt / 2, y0), (x + wt * 0.28, y0 + length), (x - wt * 0.28, y0 + length)], fill=(*col, 240))
        b = wt * 0.45
        d.ellipse([x - b, y0 + length - b, x + b, y0 + length + b * 1.3], fill=(*col, 240))
    return img.filter(ImageFilter.GaussianBlur(0.8))


def overspray(mask, color, rng, amount=0.5):
    """Fine spray-can speckle just outside a shape's edge."""
    halo = ImageChops.subtract(dilate(mask, 24), mask)
    noise = Image.fromarray((np.random.default_rng(rng.randint(0, 1 << 30)).random((mask.height, mask.width)) < 0.06 * amount).astype(np.uint8) * 255, "L")
    dots = ImageChops.multiply(halo, noise).filter(ImageFilter.MaxFilter(3))
    layer = Image.new("RGBA", mask.size, (*color, 0))
    layer.putalpha(dots)
    return layer


def make_logo(with_splatter=True, seed=7):
    rng = random.Random(seed)
    iron, iron_ring = styled_word("IRON", 260, WHITE, STEEL, CYAN, rng, tilt=6)
    clash, clash_ring = styled_word("CLASH", 300, YELLOW, ORANGE, MAGENTA, rng, tilt=4)
    W = max(iron.width, clash.width) + 500
    H = iron.height + clash.height + 260
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    if with_splatter:
        canvas.alpha_composite(splatter((W, H), rng, [MAGENTA, CYAN, YELLOW]))
    ix, iy = int(W * 0.5 - iron.width * 0.62), 150
    cx_, cy_ = int(W * 0.5 - clash.width * 0.42), iy + int(iron.height * 0.58)
    if with_splatter:
        ring_all = Image.new("L", (W, H), 0)
        ring_all.paste(iron_ring, (ix, iy))
        tmp = Image.new("L", (W, H), 0)
        tmp.paste(clash_ring, (cx_, cy_))
        ring_all = ImageChops.lighter(ring_all, tmp)
        canvas.alpha_composite(overspray(ring_all, MAGENTA, rng))
    canvas.alpha_composite(iron, (ix, iy))
    canvas.alpha_composite(clash, (cx_, cy_))
    # Emblem tucked against the top-left of the I, overlapping the outline slightly
    e = emblem(300)
    left, top = iron.getbbox()[:2]
    canvas.alpha_composite(e, (max(0, ix + left - 150), max(0, iy + top - 150)))
    bbox = canvas.getbbox()
    return canvas.crop(bbox)


def make_flame_decal(stops, seed=13, W=1400, H=520):
    """Original hot-rod flame paint job: separate curling licks running back from the nose, each with its
    own black outline so overlapping licks read individually. Hot colour at the nose (right), team colour
    at the tips (left)."""
    rng = random.Random(seed)
    ts = [s[0] for s in stops]
    cols = np.array([s[1] for s in stops], dtype=float)
    tt = np.linspace(1, 0, W)
    row = np.stack([np.interp(tt, ts, cols[:, c]) for c in range(3)], axis=1)
    grad = Image.fromarray(np.repeat(row[None, :, :], H, axis=0).astype(np.uint8), "RGB").convert("RGBA")
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    licks = 6
    order = list(range(licks))
    rng.shuffle(order)
    for i in order:
        y0 = H * (0.22 + 0.56 * i / (licks - 1)) + rng.uniform(-10, 10)
        L = W * rng.uniform(0.5, 0.9)
        w = H * rng.uniform(0.11, 0.15)
        amp = rng.uniform(0.9, 1.6) * w * (1 if i % 2 else -1)
        x0 = W * rng.uniform(0.84, 0.9)
        top, bot = [], []
        for k in range(61):
            t = k / 60
            cx = x0 - t * L
            sway = amp * math.sin(t * math.pi * 1.6)          # S-curve
            curl = -abs(amp) * 0.8 * t ** 3                    # tips flick upward
            half = w * (1 - t) ** 0.7 * (1.15 if t < 0.15 else 1.0)
            cy = y0 + sway + curl
            top.append((cx, cy - half))
            bot.append((cx, cy + half))
        m = Image.new("L", (W, H), 0)
        md = ImageDraw.Draw(m)
        md.polygon(top + bot[::-1], fill=255)
        md.ellipse([x0 - w * 1.1, y0 - w * 1.1, x0 + w * 1.1, y0 + w * 1.1], fill=255)  # rounded nose end
        m = m.filter(ImageFilter.GaussianBlur(1.0)).point(lambda v: 255 if v > 120 else 0)
        out.paste(Image.new("RGBA", (W, H), (*INK, 255)), (0, 0), dilate(m, 6))
        out.paste(grad, (0, 0), m)
        hi = ImageChops.subtract(m, shift(m, 0, 5))
        out.paste(Image.new("RGBA", (W, H), (255, 255, 255, 255)), (0, 0), hi.point(lambda v: int(v * 0.55)))
    return out.crop(out.getbbox())


def make_slash_tag(color_a, color_b, seed=3):
    """Side decal for robots: two fast paint slashes with drips and a small cog."""
    rng = random.Random(seed)
    W, H = 1024, 384
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for k, col in enumerate((color_a, color_b)):
        y = 120 + k * 110
        pts = []
        for i in range(12):
            x = 60 + i * 80
            pts.append((x, y - i * 6 + rng.uniform(-6, 6)))
        d.line(pts, fill=(*col, 255), width=58 - k * 14, joint="curve")
        tip = pts[-1]
        d.polygon([tip, (tip[0] + 90, tip[1] - 30), (tip[0] - 10, tip[1] + 28)], fill=(*col, 255))
        for _ in range(5):
            x = rng.uniform(100, 800)
            dl = rng.uniform(30, 90)
            d.line([(x, y + 20), (x, y + 20 + dl)], fill=(*col, 255), width=9)
            d.ellipse([x - 7, y + 14 + dl, x + 7, y + 30 + dl], fill=(*col, 255))
    base = img.split()[3]
    outline = dilate(base, 8)
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    out.paste(Image.new("RGBA", (W, H), (*INK, 255)), (0, 0), outline)
    out.alpha_composite(img)
    return out.crop(out.getbbox())


def make_ic_tag(seed=11):
    rng = random.Random(seed)
    layer, _ = styled_word("IC", 220, YELLOW, ORANGE, CYAN, rng, tilt=8)
    return layer.crop(layer.getbbox())


def make_hazard(size=512, seed=5):
    """Tileable 45-degree yellow/black stripes with worn paint."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:size, 0:size]
    period = size / 4
    stripe = (((xx + yy) % period) < period / 2)
    img = np.where(stripe[..., None], np.array(YELLOW), np.array((24, 24, 26))).astype(np.float32)
    # Tileable wear: low-frequency noise built from wrapped random grids
    wear = np.zeros((size, size))
    for freq, amp in ((4, 0.6), (16, 0.3), (64, 0.15)):
        g = rng.random((freq, freq))
        g = np.kron(g, np.ones((size // freq, size // freq)))
        wear += amp * np.roll(np.roll(g, size // (2 * freq), 0), size // (2 * freq), 1)
    wear = (wear - wear.min()) / (wear.max() - wear.min())
    bare = (wear > 0.72)[..., None]
    img = np.where(bare, np.array((92, 90, 86)), img)  # chipped to bare steel
    img *= (0.85 + 0.15 * wear)[..., None]
    return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), "RGB")


def make_crowd(w=2048, h=512, seed=9):
    """Crowd for the stands: packed rows of fans with realistic proportions (small heads, broad shoulders),
    shirts in team blue and red plus neutrals, some raised arms, phone screens and hand-made signs.
    Players only see the crowd from a distance, so painted silhouettes are enough (art bible section 7)."""
    rng = random.Random(seed)
    img = Image.new("RGB", (w, h), (12, 12, 16))
    d = ImageDraw.Draw(img)
    shirts = [(30, 70, 190), (35, 90, 220), (190, 30, 25), (210, 45, 35), (220, 220, 225), (60, 60, 66), (35, 35, 40),
              (230, 180, 30), (25, 25, 28), (120, 120, 128)]
    skins = [(224, 180, 150), (190, 140, 105), (140, 95, 65), (95, 62, 42), (240, 205, 175)]
    rows = 9
    for r in range(rows):
        base = int(h * (0.12 + r * 0.105))
        light_k = 0.55 + 0.45 * (r / (rows - 1))  # front rows brighter
        x = rng.uniform(-8, 8)
        while x < w:
            sw = rng.uniform(18, 26) * (0.85 + r * 0.04)
            hr = sw * 0.2
            shirt = tuple(int(c * light_k) for c in rng.choice(shirts))
            skin = tuple(int(c * light_k * 0.9) for c in rng.choice(skins))
            hair = tuple(int(c * light_k) for c in rng.choice([(20, 15, 10), (60, 40, 20), (120, 90, 50), (30, 30, 30)]))
            cx = x + sw / 2
            d.rounded_rectangle([x, base - sw * 0.55, x + sw, base + sw * 0.6], radius=int(sw * 0.28), fill=shirt)
            d.ellipse([cx - hr, base - sw * 0.55 - hr * 2.1, cx + hr, base - sw * 0.55 + hr * 0.1], fill=skin)
            d.chord([cx - hr, base - sw * 0.55 - hr * 2.2, cx + hr, base - sw * 0.55 - hr * 0.6], 180, 360, fill=hair)
            if rng.random() < 0.18:  # raised arm
                side = rng.choice((-1, 1))
                ax = cx + side * sw * 0.45
                d.line([(ax, base - sw * 0.35), (ax + side * sw * 0.15, base - sw * 1.4)], fill=shirt, width=max(3, int(sw * 0.18)))
                d.ellipse([ax + side * sw * 0.15 - 3, base - sw * 1.5, ax + side * sw * 0.15 + 3, base - sw * 1.36], fill=skin)
            if rng.random() < 0.04:  # phone screen
                px, py = cx + sw * 0.2, base - sw * 1.2
                d.rectangle([px, py, px + 5, py + 9], fill=(210, 230, 255))
            if rng.random() < 0.012:  # hand-made sign in team colours
                col = rng.choice([(40, 110, 255), (230, 40, 30), (255, 210, 40)])
                d.rectangle([x, base - sw * 1.9, x + sw * 2.4, base - sw * 0.95], fill=col, outline=(240, 240, 240), width=2)
            x += sw * rng.uniform(0.78, 0.92)
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    make_crowd().save(os.path.join(OUT, "crowd.png"))
    make_logo(True).save(os.path.join(OUT, "logo_v1.png"))
    logo = make_logo_v2()
    logo.save(os.path.join(OUT, "logo.png"))
    make_logo(False).save(os.path.join(OUT, "logo_clean.png"))
    make_flame_decal([(0.0, (235, 250, 255)), (0.35, (70, 200, 255)), (1.0, (20, 70, 235))]).save(os.path.join(OUT, "flames_blue.png"))
    make_flame_decal([(0.0, (255, 238, 120)), (0.35, (255, 150, 0)), (1.0, (215, 25, 8))], seed=17).save(os.path.join(OUT, "flames_red.png"))
    make_slash_tag(CYAN, WHITE).save(os.path.join(OUT, "tag_slash_blue.png"))
    make_slash_tag(YELLOW, ORANGE).save(os.path.join(OUT, "tag_slash_red.png"))
    make_ic_tag().save(os.path.join(OUT, "tag_ic.png"))
    make_hazard().save(os.path.join(OUT, "hazard_stripes.png"))

    # Preview on concrete grey so the transparent art can be reviewed
    prev = Image.new("RGBA", (logo.width + 80, logo.height + 80), (58, 60, 64, 255))
    prev.alpha_composite(logo, (40, 40))
    prev.convert("RGB").save(os.path.join(OUT, "logo_preview.png"))

    os.makedirs(UNITY_BRANDING, exist_ok=True)
    for name in ("logo.png", "logo_clean.png", "tag_ic.png"):
        shutil.copy(os.path.join(OUT, name), os.path.join(UNITY_BRANDING, "IronClash_" + name))
    print("written to", OUT)


if __name__ == "__main__":
    main()
