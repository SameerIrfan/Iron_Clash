"""
Battle call-out plate and paint splash, in the look of the HUD banners (FIGHT!, PERFECT...): a bolted gunmetal plate
with hazard-stripe tabs at both ends and a dark inset for the lettering, and a magenta and cyan paint burst behind it.

    python ArtSource/tools/make_callout_plate.py

Writes IronClash/Assets/_Game/Resources/UI/Slice_callout.png (stretches sideways between its ends; borders in
UI/slices.txt) and IronClash/Assets/_Game/Resources/HUD/Callout_splash.png. Drawn from scratch; seeded, so it
redraws the same.
"""
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RES = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources")
S = 4  # supersampling

W, H = 512, 128
END = 100      # the fixed end pieces (slice border) left and right
CUT = 22       # cut corners


def plate():
    w, h = W * S, H * S
    rnd = random.Random(7)
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))

    def poly(inset):
        i, c = inset * S, (CUT - inset * 0.6) * S
        return [(i + c, i), (w - i - c, i), (w - i, i + c), (w - i, h - i - c), (w - i - c, h - i), (i + c, h - i), (i, h - i - c), (i, i + c)]

    # Brushed gunmetal: a vertical light-to-dark ramp with fine horizontal streaks
    metal = Image.new("RGBA", (w, h))
    px = metal.load()
    for y in range(h):
        t = y / (h - 1)
        base = (int(92 - 50 * t), int(99 - 52 * t), int(108 - 54 * t))
        for x in range(0, w):
            px[x, y] = base + (255,)
    streaks = Image.new("L", (w, h), 0)
    sd = ImageDraw.Draw(streaks)
    for _ in range(900):
        y = rnd.randrange(h)
        x = rnd.randrange(w)
        sd.line([(x, y), (x + rnd.randrange(40 * S, 180 * S), y)], fill=rnd.randrange(10, 38), width=1)
    metal = Image.composite(Image.new("RGBA", (w, h), (190, 198, 208, 255)), metal, streaks)

    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(poly(3), fill=255)
    img.paste(metal, (0, 0), mask)

    d = ImageDraw.Draw(img)
    # Dark rim, then a bright bevel along the top edge and a dark one along the bottom
    d.polygon(poly(1.5), outline=(10, 12, 15, 255), width=4 * S)
    d.line([(CUT * S + 6 * S, 7 * S), (w - CUT * S - 6 * S, 7 * S)], fill=(200, 208, 216, 200), width=2 * S)
    d.line([(CUT * S + 6 * S, h - 8 * S), (w - CUT * S - 6 * S, h - 8 * S)], fill=(12, 14, 18, 220), width=2 * S)

    # The dark inset the lettering sits on (stretches with the plate)
    x0, x1, y0, y1 = (END - 10) * S, w - (END - 10) * S, 22 * S, h - 22 * S
    inset = [(x0 + 10 * S, y0), (x1 - 10 * S, y0), (x1, y0 + 10 * S), (x1, y1 - 10 * S), (x1 - 10 * S, y1), (x0 + 10 * S, y1), (x0, y1 - 10 * S), (x0, y0 + 10 * S)]
    d.polygon(inset, fill=(17, 19, 23, 255), outline=(6, 7, 9, 255), width=3 * S)
    d.line([(x0 + 10 * S, y1 + 2 * S), (x1 - 10 * S, y1 + 2 * S)], fill=(150, 158, 168, 150), width=2 * S)  # lit lower lip

    # Hazard-stripe tabs on both ends
    for side in (0, 1):
        tx0 = (20 if side == 0 else W - 20 - 58) * S
        ty0, tw, th = 32 * S, 58 * S, 64 * S
        tab = Image.new("RGBA", (tw, th), (24, 24, 24, 255))
        td = ImageDraw.Draw(tab)
        step = 16 * S
        for k in range(-th, tw + th, step):
            td.polygon([(k, th), (k + step / 2, th), (k + step / 2 + th, 0), (k + th, 0)], fill=(245, 184, 0, 255))
        tm = Image.new("L", (tw, th), 0)
        ImageDraw.Draw(tm).polygon([(6 * S, 0), (tw, 0), (tw - 6 * S, th), (0, th)] if side == 0 else [(0, 0), (tw - 6 * S, 0), (tw, th), (6 * S, th)], fill=255)
        img.paste(tab, (tx0, ty0), tm)
        d.polygon([(tx0 + (6 * S if side == 0 else 0), ty0), (tx0 + tw - (0 if side == 0 else 6 * S), ty0),
                   (tx0 + tw - (6 * S if side == 0 else 0), ty0 + th), (tx0 + (0 if side == 0 else 6 * S), ty0 + th)],
                  outline=(8, 9, 11, 255), width=3 * S)

    # Bolts in the corners
    for bx, by in ((34, 18), (W - 34, 18), (34, H - 18), (W - 34, H - 18)):
        cx, cy, r = bx * S, by * S, 6 * S
        d.ellipse([cx - r - S, cy - r - S, cx + r + S, cy + r + S], fill=(8, 9, 11, 255))
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(118, 126, 136, 255))
        d.ellipse([cx - r * 0.55, cy - r * 0.75, cx + r * 0.25, cy - r * 0.05], fill=(210, 216, 222, 255))
        d.line([(cx - r * 0.6, cy + r * 0.6), (cx + r * 0.6, cy - r * 0.6)], fill=(40, 44, 50, 255), width=2 * S)

    # Wear: a few scratches and chips on the metal
    for _ in range(70):
        x, y = rnd.randrange(CUT * S, w - CUT * S), rnd.randrange(10 * S, h - 10 * S)
        if x0 < x < x1 and y0 < y < y1:
            continue
        a = rnd.uniform(-0.4, 0.4)
        l = rnd.randrange(4 * S, 18 * S)
        d.line([(x, y), (x + l * math.cos(a), y + l * math.sin(a))], fill=(205, 212, 220, rnd.randrange(60, 140)), width=S)

    return img.resize((W, H), Image.LANCZOS)


def splash():
    w, h = 512 * S, 192 * S
    rnd = random.Random(11)
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))

    def swipe(colour, cx, cy, length, thick, angle):
        layer = Image.new("L", (w, h), 0)
        ld = ImageDraw.Draw(layer)
        # A brush stroke: many overlapping rough dabs along a line, thinning at the ends
        n = 70
        for i in range(n):
            t = i / (n - 1)
            x = cx + (t - 0.5) * length * math.cos(angle)
            y = cy + (t - 0.5) * length * math.sin(angle)
            r = thick * (0.35 + 0.65 * math.sin(math.pi * t) ** 0.6) * rnd.uniform(0.8, 1.15)
            pts = []
            for k in range(10):
                a = k / 10 * math.tau
                rr = r * rnd.uniform(0.7, 1.1)
                pts.append((x + rr * math.cos(a) * 1.4, y + rr * math.sin(a) * 0.9))
            ld.polygon(pts, fill=255)
        # Bristle drag marks and spatter off the ends
        for _ in range(26):
            t = rnd.uniform(0.85, 1.05)
            x = cx + (t - 0.5) * length * math.cos(angle)
            y = cy + (t - 0.5) * length * math.sin(angle) + rnd.uniform(-thick, thick)
            ld.line([(x, y), (x + rnd.uniform(20, 70) * S * math.cos(angle), y + rnd.uniform(-3, 3) * S)], fill=255, width=rnd.randrange(S, 3 * S))
        for _ in range(40):
            x, y = cx + rnd.uniform(-0.6, 0.6) * length, cy + rnd.uniform(-1.6, 1.6) * thick
            r = rnd.uniform(1.0, 4.5) * S
            ld.ellipse([x - r, y - r, x + r, y + r], fill=255)
        layer = layer.filter(ImageFilter.GaussianBlur(S * 0.7))
        img.paste(Image.new("RGBA", (w, h), colour), (0, 0), layer)

    swipe((236, 30, 132, 235), w * 0.40, h * 0.58, w * 0.56, 50 * S, -0.10)   # magenta, lower left
    swipe((20, 205, 228, 225), w * 0.63, h * 0.40, w * 0.50, 40 * S, -0.07)   # cyan, upper right
    swipe((245, 184, 0, 210), w * 0.50, h * 0.78, w * 0.30, 12 * S, -0.12)     # a thin yellow flick
    return img.resize((512, 192), Image.LANCZOS)


if __name__ == "__main__":
    p = plate()
    p.save(os.path.join(RES, "UI", "Slice_callout.png"))
    s = splash()
    s.save(os.path.join(RES, "HUD", "Callout_splash.png"))
    print("plate", p.size, "splash", s.size)
