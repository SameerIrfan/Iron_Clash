"""Mastery badges (README Appendix A, 7b): one for each title, in the style of the achievement badges (a bolted steel
hexagon with hazard stripes) with rank insignia on a dark plate, bronze, silver or gold by tier.

    python -I make_mastery_art.py <project root>

Writes IronClash/Assets/_Game/Resources/UI/Mastery_<tier>.png (256 x 256), tier 1 Driver to 6 Master.
"""
import math
import os
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

S = 1024          # drawn big, then shrunk for smooth edges
OUT = 256
C = S / 2

BRONZE = ((240, 170, 110), (150, 85, 40))
SILVER = ((245, 248, 252), (120, 128, 140))
GOLD = ((255, 226, 120), (170, 115, 20))

# tier: (insignia metal, frame metal, insignia)
TIERS = {
    1: ("driver", BRONZE, "steel", ["chevron1"]),
    2: ("pilot", BRONZE, "steel", ["chevron2"]),
    3: ("veteran", SILVER, "steel", ["chevron3"]),
    4: ("ace", SILVER, "steel", ["star_top", "chevron2_low"]),
    5: ("champion", GOLD, "steel", ["star_big", "laurels"]),
    6: ("master", GOLD, "gold", ["crown", "laurels", "star_small"]),
}


def hexagon(r, cx=C, cy=C):
    return [(cx + r * math.sin(math.radians(a)), cy - r * math.cos(math.radians(a))) for a in range(0, 360, 60)]


def mask_of(draw_fn):
    m = Image.new("L", (S, S), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def gradient(top, bottom, angle=0.0):
    """A linear gradient from top to bottom, turned by angle (degrees)."""
    g = Image.linear_gradient("L").resize((S, S))
    if angle:
        g = g.rotate(angle, resample=Image.BICUBIC, expand=False, fillcolor=128)
    r = g.point(lambda v: int(top[0] + (bottom[0] - top[0]) * v / 255))
    gg = g.point(lambda v: int(top[1] + (bottom[1] - top[1]) * v / 255))
    b = g.point(lambda v: int(top[2] + (bottom[2] - top[2]) * v / 255))
    return Image.merge("RGB", (r, gg, b))


def brushed(img, rnd, strength=18):
    """Fine horizontal streaks, as on brushed steel."""
    noise = Image.effect_noise((S // 8, S), 60).resize((S, S), Image.BILINEAR).filter(ImageFilter.GaussianBlur(1))
    noise = noise.point(lambda v: 128 + (v - 128) * strength // 60)
    grey = Image.merge("RGB", (noise, noise, noise))
    return ImageChops.overlay(img, grey)


def scratches(img, rnd, n=60, tone=255, alpha=40):
    layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for _ in range(n):
        x, y = rnd.uniform(0, S), rnd.uniform(0, S)
        a = rnd.uniform(0, math.pi)
        ln = rnd.uniform(15, 70)
        d.line([x, y, x + math.cos(a) * ln, y + math.sin(a) * ln], fill=(tone, tone, tone, alpha), width=2)
    out = img.convert("RGBA")
    out.alpha_composite(layer)
    return out.convert("RGB")


def bevel(mask, light=70, dark=90, width=10):
    """Light along the upper left edges and shade along the lower right, inside the mask."""
    m = mask.filter(ImageFilter.GaussianBlur(width))
    up = ImageChops.subtract(m, ImageChops.offset(m, width, width))
    down = ImageChops.subtract(m, ImageChops.offset(m, -width, -width))
    up = ImageChops.multiply(up, mask).point(lambda v: min(255, v * light // 40))
    down = ImageChops.multiply(down, mask).point(lambda v: min(255, v * dark // 40))
    return up, down


def apply_bevel(base, mask, light=70, dark=90, width=10):
    up, down = bevel(mask, light, dark, width)
    out = base.convert("RGBA")
    out.alpha_composite(Image.merge("RGBA", (up.point(lambda v: 255), up.point(lambda v: 255), up.point(lambda v: 255), up)))
    out.alpha_composite(Image.merge("RGBA", (down.point(lambda v: 0), down.point(lambda v: 0), down.point(lambda v: 0), down)))
    return out


def paste_shadow(canvas, mask, offset=(10, 14), blur=12, alpha=170):
    sh = mask.filter(ImageFilter.GaussianBlur(blur)).point(lambda v: v * alpha // 255)
    sh = ImageChops.offset(sh, *offset)
    canvas.alpha_composite(Image.merge("RGBA", (sh.point(lambda v: 0),) * 3 + (sh,)))


def metal_layer(colours, mask, rnd, angle=-30):
    top, bottom = colours
    body = gradient(top, bottom, angle)
    # A bright band across, as a polished metal catches the light
    band = Image.new("L", (S, S), 0)
    ImageDraw.Draw(band).polygon([(0, S * 0.32), (S, S * 0.18), (S, S * 0.3), (0, S * 0.44)], fill=90)
    band = band.filter(ImageFilter.GaussianBlur(40))
    body = Image.composite(Image.new("RGB", (S, S), (255, 255, 255)), body, band)
    body = brushed(body, rnd, 10)
    layer = apply_bevel(body, mask, 90, 110, 9)
    layer.putalpha(mask)
    return layer


# ------------------------------------------------------------------ insignia shapes

def chevron(d, cx, cy, w, h, t):
    """A rank chevron pointing up, centred on (cx, cy)."""
    d.polygon([(cx - w / 2, cy + h / 2), (cx, cy - h / 2), (cx + w / 2, cy + h / 2),
               (cx + w / 2, cy + h / 2 + t * 0.15), (cx + w / 2 - t * 0.95, cy + h / 2 + t * 0.15),
               (cx, cy - h / 2 + t * 1.25), (cx - w / 2 + t * 0.95, cy + h / 2 + t * 0.15),
               (cx - w / 2, cy + h / 2 + t * 0.15)], fill=255)


def star(d, cx, cy, r, inner=0.45):
    pts = []
    for i in range(10):
        a = math.radians(-90 + i * 36)
        rr = r if i % 2 == 0 else r * inner
        pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    d.polygon(pts, fill=255)


def laurels(d, cx, cy, r):
    """Two laurel branches rising up the sides from the bottom."""
    for side in (-1, 1):
        stem = []
        for i in range(8):
            a = math.radians(172 - i * 17)  # measured from the top, clockwise; 180 is the bottom
            x, y = cx + side * r * math.sin(a), cy - r * math.cos(a)
            stem.append((x, y))
            tang = math.atan2(math.sin(a), side * math.cos(a))  # along the branch, upward
            size = 1.0 - i * 0.05
            for out in (-1, 1):
                ang = tang + out * math.radians(38)
                lx, ly = 46 * size, 17 * size
                ox, oy = x + math.cos(ang) * lx * 0.9, y + math.sin(ang) * lx * 0.9
                pts = []
                for k in range(18):
                    t = 2 * math.pi * k / 18
                    px, py = lx * math.cos(t), ly * math.sin(t) * (1.0 if math.cos(t) < 0 else 0.6)
                    pts.append((ox + px * math.cos(ang) - py * math.sin(ang), oy + px * math.sin(ang) + py * math.cos(ang)))
                d.polygon(pts, fill=255)
        d.line(stem, fill=255, width=12, joint="curve")


def crown(d, cx, cy, w, h):
    b = cy + h / 2
    t = cy - h / 2
    pts = [(cx - w / 2, b), (cx - w / 2 - 10, t + h * 0.15), (cx - w / 4, t + h * 0.55), (cx, t),
           (cx + w / 4, t + h * 0.55), (cx + w / 2 + 10, t + h * 0.15), (cx + w / 2, b)]
    d.polygon(pts, fill=255)
    d.rectangle([cx - w / 2, b + 10, cx + w / 2, b + 44], fill=255)
    for x, y in ((cx - w / 2 - 10, t + h * 0.15), (cx, t), (cx + w / 2 + 10, t + h * 0.15)):
        d.ellipse([x - 20, y - 20, x + 20, y + 20], fill=255)


def insignia_mask(parts):
    def draw(d):
        for p in parts:
            if p == "chevron1":
                chevron(d, C, C + 10, 330, 170, 90)
            elif p == "chevron2":
                chevron(d, C, C - 60, 330, 150, 80)
                chevron(d, C, C + 85, 330, 150, 80)
            elif p == "chevron3":
                for k, y in enumerate((-110, 15, 140)):
                    chevron(d, C, C + y, 320, 130, 70)
            elif p == "star_top":
                star(d, C, C - 95, 105)
            elif p == "chevron2_low":
                chevron(d, C, C + 55, 300, 115, 62)
                chevron(d, C, C + 160, 300, 115, 62)
            elif p == "star_big":
                star(d, C, C - 15, 135)
            elif p == "laurels":
                laurels(d, C, C + 5, 215)
            elif p == "crown":
                crown(d, C, C + 20, 190, 130)
            elif p == "star_small":
                star(d, C, C - 125, 46)
    return mask_of(draw)


def stripes(mask):
    """Yellow and black hazard stripes, cut to the mask."""
    layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for k in range(-S, 2 * S, 56):
        d.polygon([(k, 0), (k + 28, 0), (k + 28 - S, S), (k - S, S)], fill=(242, 196, 27, 255))
    under = Image.new("RGBA", (S, S), (24, 24, 26, 255))
    under.alpha_composite(layer)
    under.putalpha(mask)
    return under


def badge(tier, rnd):
    name, metal, frame_metal, parts = TIERS[tier]
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    outer = mask_of(lambda d: d.polygon(hexagon(470), fill=255))
    inner = mask_of(lambda d: d.polygon(hexagon(355), fill=255))
    paste_shadow(img, outer, (0, 16), 18, 150)

    # The frame: brushed steel (or gold for the Master), bevelled, with scratches
    fm = GOLD if frame_metal == "gold" else ((214, 218, 224), (92, 98, 108))
    frame = gradient(fm[0], fm[1], -20)
    frame = brushed(frame, rnd, 26)
    frame = scratches(frame, rnd, 80, 255, 50)
    frame = apply_bevel(frame, outer, 110, 120, 14)
    frame.putalpha(outer)
    img.alpha_composite(frame)

    # Hazard stripes on the two lower edges of the frame
    for a0 in (120, 180):
        p0 = hexagon(440)[a0 // 60]
        p1 = hexagon(440)[(a0 // 60 + 1) % 6]
        q0 = hexagon(395)[a0 // 60]
        q1 = hexagon(395)[(a0 // 60 + 1) % 6]

        def lerp(a, b, t):
            return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
        seg = mask_of(lambda d: d.polygon([lerp(p0, p1, 0.28), lerp(p0, p1, 0.72), lerp(q0, q1, 0.72), lerp(q0, q1, 0.28)], fill=255))
        st = stripes(seg)
        img.alpha_composite(apply_bevel(st, seg, 40, 80, 4))

    # The plate: dark gunmetal, sunk into the frame
    ring = ImageChops.subtract(mask_of(lambda d: d.polygon(hexagon(385), fill=255)), inner)
    dark_ring = Image.new("RGBA", (S, S), (18, 20, 24, 255))
    dark_ring.putalpha(ring)
    img.alpha_composite(dark_ring)
    plate = gradient((58, 64, 74), (28, 31, 37), 0)
    plate = brushed(plate, rnd, 14)
    plate = scratches(plate, rnd, 40, 200, 25).convert("RGBA")
    # inner shadow from the frame's lip
    lip = ImageChops.subtract(inner, ImageChops.offset(inner, 14, 18)).filter(ImageFilter.GaussianBlur(16))
    sh = Image.new("RGBA", (S, S), (0, 0, 0, 255))
    sh.putalpha(lip.point(lambda v: min(255, v * 2)))
    plate.alpha_composite(sh)
    plate.putalpha(inner)
    img.alpha_composite(plate)

    # Bolts at the six corners
    for (x, y) in hexagon(418):
        bm = mask_of(lambda d: d.ellipse([x - 30, y - 30, x + 30, y + 30], fill=255))
        paste_shadow(img, bm, (4, 6), 5, 160)
        b = gradient((235, 238, 242), (70, 74, 82), -35).convert("RGBA")
        b = apply_bevel(b, bm, 120, 120, 5)
        d = ImageDraw.Draw(b)
        hx = [(x + 13 * math.cos(math.radians(30 + 60 * k)), y + 13 * math.sin(math.radians(30 + 60 * k))) for k in range(6)]
        d.polygon(hx, fill=(45, 48, 54, 255))
        b.putalpha(bm)
        img.alpha_composite(b)

    # The insignia, raised off the plate
    im = insignia_mask(parts)
    im = ImageChops.multiply(im, inner)
    paste_shadow(img, im, (8, 12), 10, 200)
    img.alpha_composite(metal_layer(metal, im, rnd))
    return img.resize((OUT, OUT), Image.LANCZOS)


def main():
    root = sys.argv[1]
    out = os.path.join(root, "IronClash/Assets/_Game/Resources/UI")
    rnd = random.Random(11)
    random.seed(11)
    for tier in TIERS:
        badge(tier, rnd).save(os.path.join(out, f"Mastery_{tier}.png"))
        print("Mastery_%d (%s)" % (tier, TIERS[tier][0]))


if __name__ == "__main__":
    main()
