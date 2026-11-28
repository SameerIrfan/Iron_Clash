"""
Battle HUD mock-up in the Industrial Street style, composited over the gameplay style frame.
Shows the in-game branding direction: brushed-metal plates, hazard stripes, team colours, graffiti
letterforms, portraits from the 3D renders, and mobile touch controls.

  python ArtSource/tools/hud_mock.py
Writes ArtSource/out/StyleIndustrial/hud_mock.png
"""
import os
import random
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import graffiti as G  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DIR = os.path.join(ROOT, "ArtSource", "out", "StyleIndustrial")
BLUE = (30, 110, 255)
BLUE_LIGHT = (90, 200, 255)
RED = (230, 30, 20)
RED_LIGHT = (255, 120, 60)


def text_layer(text, height, fill_top, fill_bottom, outer, tilt=0.0):
    """Steady (non-bouncing) text in our letterforms: fill gradient, black outline, coloured outer stroke."""
    stroke = int(height * 0.24)
    gap = int(height * 0.08)
    masks = [G.glyph_mask(ch, height, stroke) if ch != " " else Image.new("L", (int(height * 0.4), height + stroke), 0) for ch in text]
    w = sum(m.width for m in masks) + gap * (len(masks) - 1) + 60
    core = Image.new("L", (w, height + stroke + 60), 0)
    x = 30
    for m in masks:
        core.paste(m, (x, 30), m)
        x += m.width + gap
    shear = 0.18
    core = core.transform((core.width + int(core.height * shear), core.height), Image.AFFINE,
                          (1, shear, -core.height * shear, 0, 1, 0), resample=Image.BICUBIC)
    if tilt:
        core = core.rotate(tilt, resample=Image.BICUBIC, expand=True)
    outline = G.dilate(core, max(2, int(height * 0.07)))
    outer_ring = G.dilate(outline, max(2, int(height * 0.05)))
    layer = Image.new("RGBA", core.size, (0, 0, 0, 0))
    layer.paste(Image.new("RGBA", core.size, (*outer, 255)), (0, 0), outer_ring)
    layer.paste(Image.new("RGBA", core.size, (*G.INK, 255)), (0, 0), outline)
    layer.paste(G.gradient(core.size, fill_top, fill_bottom).convert("RGBA"), (0, 0), core)
    return layer.crop(layer.getbbox())


def brushed_metal(size, base=(46, 49, 56), seed=1):
    w, h = size
    rng = np.random.default_rng(seed)
    streaks = rng.normal(0, 1, (h, 1)) * 6 + rng.normal(0, 1, (h, w)) * 3
    streaks = np.cumsum(streaks, axis=1) * 0.02
    t = np.linspace(1.15, 0.8, h)[:, None]
    arr = np.clip(np.array(base)[None, None, :] * t[..., None] + streaks[..., None], 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGB")


def plate(size, points, accent, flip=False):
    """Angled metal plate with a light bevel on top, team accent along the bottom and rivets."""
    w, h = size
    pts = [(w - x, y) for x, y in points] if flip else points
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    # Thick chrome bevel frame around a dark glossy panel, team colour glow line along the bottom
    layer.paste(G.multi_gradient(size, CHROME).convert("RGBA"), (0, 0), mask)
    inner = Image.new("L", size, 0)
    inset = 7
    ImageDraw.Draw(inner).polygon([(x + (inset if x < w / 2 else -inset), y + (inset if y < h / 2 else -inset)) for x, y in pts], fill=255)
    layer.paste(brushed_metal(size, base=(22, 24, 30)).convert("RGBA"), (0, 0), inner)
    gloss = Image.new("L", size, 0)
    ImageDraw.Draw(gloss).rectangle([0, 0, w, int(h * 0.45)], fill=38)
    layer.paste(Image.new("RGBA", size, (255, 255, 255, 255)), (0, 0), ImageChops.multiply(gloss, inner))
    glow = ImageChops.subtract(inner, ImageChops.offset(inner, 0, -4))
    layer.paste(Image.new("RGBA", size, (*accent, 255)), (0, 0), glow)
    border = ImageChops.subtract(G.dilate(mask, 2), mask)
    layer.paste(Image.new("RGBA", size, (*G.INK, 255)), (0, 0), border)
    return layer


def hazard_strip(w, h):
    tile = Image.open(os.path.join(ROOT, "ArtSource", "out", "Graffiti", "hazard_stripes.png")).resize((h * 4, h * 4))
    strip = Image.new("RGB", (w, h))
    for x in range(0, w, tile.width):
        strip.paste(tile.crop((0, 0, tile.width, h)), (x, 0))
    return strip.convert("RGBA")


def health_bar(size, fill, color, light, flip=False):
    w, h = size
    slant = h
    pts = [(slant, 0), (w, 0), (w - slant, h), (0, h)]
    if flip:
        pts = [(w - x, y) for x, y in pts]
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    bar = Image.new("RGBA", size, (0, 0, 0, 0))
    bar.paste(Image.new("RGBA", size, (12, 12, 16, 235)), (0, 0), mask)
    fw = int(w * fill)
    fill_mask = Image.new("L", size, 0)
    if flip:
        ImageDraw.Draw(fill_mask).rectangle([w - fw, 0, w, h], fill=255)
    else:
        ImageDraw.Draw(fill_mask).rectangle([0, 0, fw, h], fill=255)
    fill_mask = ImageChops.multiply(fill_mask, mask)
    bar.paste(G.gradient(size, light, color).convert("RGBA"), (0, 0), fill_mask)
    # Recent-damage chip in white just past the fill
    chip = Image.new("L", size, 0)
    if flip:
        ImageDraw.Draw(chip).rectangle([w - fw - int(w * 0.06), 0, w - fw, h], fill=200)
    else:
        ImageDraw.Draw(chip).rectangle([fw, 0, fw + int(w * 0.06), h], fill=200)
    bar.paste(Image.new("RGBA", size, (255, 255, 255, 255)), (0, 0), ImageChops.multiply(chip, mask))
    d = ImageDraw.Draw(bar)
    for i in range(1, 10):  # 10% segment ticks
        x = int(w * i / 10)
        d.line([(x + slant * 0.5 - (slant if flip else 0) * 0, 2), (x - slant * 0.5, h - 2)], fill=(0, 0, 0, 120), width=2)
    # Chrome border around the bar
    ring = ImageChops.subtract(G.dilate(mask, 4), mask)
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(G.multi_gradient((w, h), CHROME).convert("RGBA"), (0, 0), ring)
    out.alpha_composite(bar)
    return out


def health_colors(hp):
    """Universal read: green above 60%, yellow above 30%, red below. Team colour stays on plates and frames."""
    if hp >= 0.6:
        return (40, 175, 45), (140, 240, 80)
    if hp >= 0.3:
        return (230, 150, 0), (255, 225, 70)
    return (200, 25, 20), (255, 110, 70)


CHROME = [(0.0, (245, 247, 250)), (0.45, (170, 176, 188)), (0.5, (70, 76, 88)), (0.62, (150, 157, 170)), (1.0, (215, 220, 228))]


def chrome_plate(size, points):
    w, h = size
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).polygon(points, fill=255)
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    layer.paste(G.multi_gradient(size, CHROME).convert("RGBA"), (0, 0), mask)
    inner = Image.new("L", size, 0)
    inset = [(x + (6 if x < w / 2 else -6), y + (6 if y < h / 2 else -6)) for x, y in points]
    ImageDraw.Draw(inner).polygon(inset, fill=255)
    layer.paste(brushed_metal(size, base=(28, 30, 36)).convert("RGBA"), (0, 0), inner)
    border = ImageChops.subtract(G.dilate(mask, 2), mask)
    layer.paste(Image.new("RGBA", size, (*G.INK, 255)), (0, 0), border)
    d = ImageDraw.Draw(layer)
    for (bx, by) in ((points[0][0] + 10, 10), (points[1][0] - 12, 10)):
        d.ellipse([bx - 3, by - 3, bx + 3, by + 3], fill=(225, 228, 235), outline=G.INK)
    return layer


def portrait(path, size, accent):
    img = Image.open(path).convert("RGBA").resize((size, size), Image.LANCZOS)
    c = int(size * 0.18)
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).polygon([(c, 0), (size, 0), (size, size - c), (size - c, size), (0, size), (0, c)], fill=255)
    pad = 12
    out = Image.new("RGBA", (size + pad * 2, size + pad * 2), (0, 0, 0, 0))
    big = Image.new("L", out.size, 0)
    big.paste(mask, (pad, pad))
    chrome_ring = G.dilate(big, 9)
    out.paste(G.multi_gradient(out.size, CHROME).convert("RGBA"), (0, 0), chrome_ring)
    out.paste(Image.new("RGBA", out.size, (*accent, 255)), (0, 0), G.dilate(big, 3))
    framed = Image.new("RGBA", out.size, (0, 0, 0, 0))
    framed.paste(img, (pad, pad), mask)
    out.alpha_composite(framed)
    d = ImageDraw.Draw(out)
    for (bx, by) in ((pad + 14, 6), (out.width - 7, pad + 14), (out.width - pad - 14, out.height - 7), (6, out.height - pad - 14)):
        d.ellipse([bx - 4, by - 4, bx + 4, by + 4], fill=(230, 232, 238), outline=G.INK)
    return out


def button(radius, top, bottom, icon):
    s = radius * 2 + 20
    layer = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    m = Image.new("L", (s, s), 0)
    ImageDraw.Draw(m).ellipse([10, 10, s - 10, s - 10], fill=255)
    layer.paste(Image.new("RGBA", (s, s), (*G.INK, 230)), (0, 0), G.dilate(m, 5))
    layer.paste(G.gradient((s, s), top, bottom).convert("RGBA"), (0, 0), m)
    hl = Image.new("L", (s, s), 0)
    ImageDraw.Draw(hl).ellipse([24, 16, s - 24, s // 2], fill=70)
    layer.paste(Image.new("RGBA", (s, s), (255, 255, 255, 255)), (0, 0), hl.filter(ImageFilter.GaussianBlur(6)))
    d = ImageDraw.Draw(layer)
    c = s / 2
    if icon == "hammer":
        d.rectangle([c - 8, c - 10, c + 8, c + radius * 0.6], fill=G.INK)
        d.polygon([(c - radius * 0.55, c - radius * 0.55), (c + radius * 0.55, c - radius * 0.55),
                   (c + radius * 0.5, c - 6), (c - radius * 0.5, c - 6)], fill=G.INK)
    elif icon == "boost":
        for k in (-1, 0, 1):
            y = c + k * radius * 0.28
            d.line([(c - radius * 0.35, y + radius * 0.18), (c, y - radius * 0.12), (c + radius * 0.35, y + radius * 0.18)], fill=G.INK, width=9)
    elif icon == "bolt":
        pts = [(0.56, 0.2), (0.34, 0.55), (0.5, 0.55), (0.42, 0.82), (0.68, 0.44), (0.52, 0.44), (0.62, 0.2)]
        d.polygon([(10 + x * (s - 20), 10 + y * (s - 20)) for x, y in pts], fill=G.INK)
    return layer


def main():
    rng = random.Random(4)
    base = Image.open(os.path.join(DIR, "arena.png")).convert("RGBA")
    W, H = base.size
    hud = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # Player (blue, left) and opponent (red, right) plates
    for side, name, accent, light, hp, por in (("L", "BOLT", BLUE, BLUE_LIGHT, 0.78, "portrait_blue.png"),
                                                ("R", "ANVIL", RED, RED_LIGHT, 0.52, "portrait_red.png")):
        flip = side == "R"
        pw, ph = 560, 132
        pl = plate((pw, ph), [(0, 0), (pw, 0), (pw - 60, ph), (0, ph)], accent, flip=flip)
        px = 18 if not flip else W - pw - 18
        hud.alpha_composite(pl, (px, 16))
        hz = hazard_strip(26, ph - 10)
        hud.alpha_composite(hz, (px + (6 if not flip else pw - 32), 21))
        pr = portrait(os.path.join(DIR, por), 100, accent)
        hud.alpha_composite(pr, (px + (40 if not flip else pw - 40 - pr.width), 22))
        label = text_layer(name, 38, G.WHITE, (214, 218, 226), (18, 18, 22))
        lx = px + 170 if not flip else px + pw - 170 - label.width
        hud.alpha_composite(label, (lx, 26))
        dark_c, light_c = health_colors(hp)
        bar = health_bar((340, 30), hp, dark_c, light_c, flip=flip)
        bx = px + 168 if not flip else px + pw - 168 - 340
        hud.alpha_composite(bar, (bx, 80))
        en = health_bar((220, 10), 0.7 if not flip else 0.45, (20, 160, 255), (140, 230, 255), flip=flip)
        hud.alpha_composite(en, (bx + (0 if not flip else 120), 116))

    # Timer: chrome frame, white digits, arena name on a small plate below
    tw, th = 300, 92
    tx = (W - tw) // 2
    hud.alpha_composite(chrome_plate((tw, th), [(0, 0), (tw, 0), (tw - 34, th), (34, th)]), (tx, 10))
    timer = text_layer("01:45", 52, G.WHITE, (205, 210, 220), (18, 18, 22))
    hud.alpha_composite(timer, (tx + (tw - timer.width) // 2, 18))
    lw, lh = 230, 34
    lx = (W - lw) // 2
    hud.alpha_composite(plate((lw, lh), [(0, 0), (lw, 0), (lw - 16, lh), (16, lh)], G.YELLOW), (lx, 10 + th - 2))
    arena_label = text_layer("SCRAP YARD", 18, G.YELLOW, G.ORANGE, (18, 18, 22))
    hud.alpha_composite(arena_label, (lx + (lw - arena_label.width) // 2, 10 + th + 1))
    em = G.emblem(40)
    hud.alpha_composite(em, (tx - 46, 34))
    hud.alpha_composite(em, (tx + tw + 6, 34))

    # Touch controls: joystick bottom left, attack / boost / special bottom right
    js = Image.new("RGBA", (220, 220), (0, 0, 0, 0))
    d = ImageDraw.Draw(js)
    d.ellipse([10, 10, 210, 210], outline=(255, 255, 255, 110), width=6, fill=(0, 0, 0, 70))
    d.ellipse([70, 50, 170, 150], fill=(255, 255, 255, 150), outline=G.INK, width=5)
    hud.alpha_composite(js, (60, H - 260))
    hud.alpha_composite(button(84, (255, 140, 40), (220, 40, 20), "hammer"), (W - 250, H - 250))
    hud.alpha_composite(button(50, (120, 220, 255), (20, 110, 230), "boost"), (W - 370, H - 140))
    hud.alpha_composite(button(50, (255, 230, 90), (240, 160, 0), "bolt"), (W - 160, H - 380))

    out = base.copy()
    shadow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    shadow.putalpha(hud.split()[3].filter(ImageFilter.GaussianBlur(6)).point(lambda v: int(v * 0.6)))
    out.alpha_composite(shadow, (4, 6))
    out.alpha_composite(hud)
    out.convert("RGB").save(os.path.join(DIR, "hud_mock.png"))
    print(os.path.join(DIR, "hud_mock.png"))


if __name__ == "__main__":
    main()
