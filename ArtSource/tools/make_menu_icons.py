"""Menu icons drawn for features that the bought icon pack has no icon for, in the style of its icons (bolted, brushed
steel, hazard stripes, grime):

- Icon_calendar (the events calendar, README Appendix A 7g): a steel calendar with hazard stripes across its header, two
  binder rings and a grid of raised days, today's lit in hazard yellow.
- Icon_mail (the inbox, 7h): a steel envelope, its flap bevelled, sealed with a hazard-yellow bolt.
- Icon_flag (weekend events, 7k): a steel pole with a bolted cap, flying a waving hazard-striped flag.
- Icon_medal_bronze, Icon_medal_silver, Icon_medal_gold (skill trials, 7j): a polished medal on two hazard-striped ribbon
  straps, a sunk ring round a raised star, held by a steel clasp.

    python -I make_menu_icons.py <project root>

Writes those icons to IronClash/Assets/_Game/Resources/UI (256 x 256).
"""
import os
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_mastery_art import (S, OUT, BRONZE, SILVER, GOLD, mask_of, gradient, brushed, scratches, apply_bevel, paste_shadow, stripes,  # noqa: E402
                              metal_layer, star)

YELLOW = ((255, 222, 90), (196, 140, 12))


def rounded(box, r):
    return mask_of(lambda d: d.rounded_rectangle(box, radius=r, fill=255))


def steel(mask, rnd, top=(214, 218, 224), bottom=(92, 98, 108), angle=-20, light=110, dark=120, width=12):
    m = gradient(top, bottom, angle)
    m = brushed(m, rnd, 26)
    m = scratches(m, rnd, 70, 255, 45)
    m = apply_bevel(m, mask, light, dark, width)
    m.putalpha(mask)
    return m


def bolt(img, x, y, r=26):
    bm = mask_of(lambda d: d.ellipse([x - r, y - r, x + r, y + r], fill=255))
    paste_shadow(img, bm, (4, 6), 5, 160)
    b = gradient((235, 238, 242), (70, 74, 82), -35).convert("RGBA")
    b = apply_bevel(b, bm, 120, 120, 5)
    d = ImageDraw.Draw(b)
    d.line([x - r * 0.5, y - r * 0.5, x + r * 0.5, y + r * 0.5], fill=(45, 48, 54, 255), width=7)
    b.putalpha(bm)
    img.alpha_composite(b)


def icon(rnd):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    outer = rounded([90, 150, S - 90, S - 70], 90)
    paste_shadow(img, outer, (0, 16), 18, 150)
    img.alpha_composite(steel(outer, rnd))

    # The header: hazard stripes in a sunk band
    head = rounded([140, 196, S - 140, 330], 34)
    img.alpha_composite(apply_bevel(stripes(head), head, 40, 90, 6))

    # The page: dark gunmetal, sunk into the frame
    inner = rounded([140, 360, S - 140, S - 120], 40)
    plate = gradient((58, 64, 74), (28, 31, 37), 0)
    plate = brushed(plate, rnd, 14)
    plate = scratches(plate, rnd, 40, 200, 25).convert("RGBA")
    lip = ImageChops.subtract(inner, ImageChops.offset(inner, 14, 18)).filter(ImageFilter.GaussianBlur(16))
    sh = Image.new("RGBA", (S, S), (0, 0, 0, 255))
    sh.putalpha(lip.point(lambda v: min(255, v * 2)))
    plate.alpha_composite(sh)
    plate.putalpha(inner)
    img.alpha_composite(plate)

    # The days: a grid of raised steel squares, today's in hazard yellow
    cols, rows = 4, 3
    x0, y0, x1, y1 = 180, 395, S - 180, S - 160
    cw, rh = (x1 - x0) / cols, (y1 - y0) / rows
    for r in range(rows):
        for c in range(cols):
            bx, by = x0 + c * cw + 12, y0 + r * rh + 12
            box = [bx, by, bx + cw - 24, by + rh - 24]
            m = rounded(box, 14)
            today = (r, c) == (1, 2)
            paste_shadow(img, m, (5, 7), 5, 180)
            if today:
                img.alpha_composite(steel(m, rnd, YELLOW[0], YELLOW[1], -30, 120, 120, 6))
            else:
                img.alpha_composite(steel(m, rnd, (190, 196, 204), (96, 102, 112), -30, 90, 110, 6))

    # Two binder rings over the header
    for x in (330, S - 330):
        ring = rounded([x - 34, 104, x + 34, 262], 34)
        hole = rounded([x - 14, 124, x + 14, 200], 14)
        ring = ImageChops.subtract(ring, hole)
        paste_shadow(img, ring, (5, 8), 6, 190)
        img.alpha_composite(steel(ring, rnd, (240, 242, 246), (84, 90, 100), -40, 120, 120, 6))

    for (x, y) in ((150, S - 128), (S - 150, S - 128)):
        bolt(img, x, y)
    return grime(img, rnd).resize((OUT, OUT), Image.LANCZOS)


def grime(img, rnd):
    """Worn, as the other icons are: blotchy dirt darkening the steel, heavier towards the bottom."""
    noise = Image.effect_noise((S // 16, S // 16), 90).resize((S, S), Image.BICUBIC).filter(ImageFilter.GaussianBlur(10))
    fine = Image.effect_noise((S // 3, S // 3), 70).resize((S, S), Image.BILINEAR)
    low = gradient((255, 255, 255), (215, 215, 215), 0).convert("L")
    dirt = ImageChops.multiply(ImageChops.multiply(noise.point(lambda v: 190 + v * 65 // 255), fine.point(lambda v: 220 + v * 35 // 255)), low)
    rgb = ImageChops.multiply(img.convert("RGB"), Image.merge("RGB", (dirt, dirt, dirt)))
    rgb = rgb.convert("RGBA")
    rgb.putalpha(img.getchannel("A"))
    return rgb


def mail(rnd):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    l, t, r, b = 90, 230, S - 90, S - 170
    body = rounded([l, t, r, b], 60)
    paste_shadow(img, body, (0, 16), 18, 150)
    img.alpha_composite(steel(body, rnd))

    # The back of the envelope, sunk: dark gunmetal inside a steel rim
    inner = rounded([l + 46, t + 46, r - 46, b - 46], 30)
    plate = gradient((58, 64, 74), (28, 31, 37), 0)
    plate = brushed(plate, rnd, 14)
    plate = scratches(plate, rnd, 40, 200, 25).convert("RGBA")
    lip = ImageChops.subtract(inner, ImageChops.offset(inner, 14, 18)).filter(ImageFilter.GaussianBlur(16))
    sh = Image.new("RGBA", (S, S), (0, 0, 0, 255))
    sh.putalpha(lip.point(lambda v: min(255, v * 2)))
    plate.alpha_composite(sh)
    plate.putalpha(inner)
    img.alpha_composite(plate)

    # The bottom folds: two raised steel triangles meeting in the middle
    cx = S / 2
    folds = mask_of(lambda d: d.polygon([(l + 46, b - 46), (cx - 10, (t + b) / 2 + 50), (cx + 10, (t + b) / 2 + 50), (r - 46, b - 46)], fill=255))
    folds = ImageChops.multiply(folds, inner)
    paste_shadow(img, folds, (0, -8), 8, 150)
    img.alpha_composite(steel(folds, rnd, (176, 182, 190), (88, 94, 104), -10, 80, 110, 6))

    # The flap: a bevelled steel triangle from the top edge, with hazard stripes along its rim
    flap = mask_of(lambda d: d.polygon([(l + 20, t + 20), (r - 20, t + 20), (cx + 40, (t + b) / 2 + 20), (cx - 40, (t + b) / 2 + 20)], fill=255))
    flap = ImageChops.multiply(flap, rounded([l + 14, t + 14, r - 14, b - 14], 50))
    paste_shadow(img, flap, (6, 14), 12, 190)
    img.alpha_composite(steel(flap, rnd, (226, 230, 236), (104, 110, 120), -25, 110, 120, 9))
    rim = mask_of(lambda d: d.polygon([(l + 70, t + 46), (r - 70, t + 46), (r - 110, t + 92), (l + 110, t + 92)], fill=255))
    img.alpha_composite(apply_bevel(stripes(rim), rim, 40, 90, 5))

    # The seal: a hazard-yellow disc with a bolt head
    sy = (t + b) / 2 + 10
    seal = mask_of(lambda d: d.ellipse([cx - 78, sy - 78, cx + 78, sy + 78], fill=255))
    paste_shadow(img, seal, (5, 9), 8, 200)
    img.alpha_composite(steel(seal, rnd, YELLOW[0], YELLOW[1], -30, 120, 120, 8))
    hexm = mask_of(lambda d: d.regular_polygon((cx, sy, 40), 6, rotation=30, fill=255))
    paste_shadow(img, hexm, (3, 5), 4, 200)
    img.alpha_composite(steel(hexm, rnd, (232, 236, 240), (90, 96, 106), -35, 120, 120, 5))
    return grime(img, rnd).resize((OUT, OUT), Image.LANCZOS)


def medal(rnd, metal):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    cx, cy, R = S / 2, S * 0.62, 300

    # Two ribbon straps from the top, crossing into a V behind the medal, hazard-striped with a dark edge
    for side in (-1, 1):
        strap = mask_of(lambda d: d.polygon([(cx + side * 70, 40), (cx + side * 260, 40), (cx + side * 130, cy - 120), (cx - side * 40, cy - 120)], fill=255))
        paste_shadow(img, strap, (6, 10), 10, 170)
        img.alpha_composite(apply_bevel(stripes(strap), strap, 50, 110, 8))

    # The clasp: a bevelled steel bar where the straps meet the medal
    clasp = rounded([cx - 150, cy - R - 70, cx + 150, cy - R + 30], 30)
    paste_shadow(img, clasp, (5, 9), 8, 190)
    img.alpha_composite(steel(clasp, rnd, (232, 236, 240), (90, 96, 106), -30, 120, 120, 8))

    # The medal: a polished disc, a sunk ring, a raised star
    disc = mask_of(lambda d: d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=255))
    paste_shadow(img, disc, (0, 18), 20, 190)
    img.alpha_composite(metal_layer(metal, disc, rnd))
    ring = ImageChops.subtract(mask_of(lambda d: d.ellipse([cx - R + 46, cy - R + 46, cx + R - 46, cy + R - 46], fill=255)),
                               mask_of(lambda d: d.ellipse([cx - R + 70, cy - R + 70, cx + R - 70, cy + R - 70], fill=255)))
    dark = tuple(int(c * 0.55) for c in metal[1])
    groove = Image.new("RGBA", (S, S), dark + (255,))
    groove = apply_bevel(groove, ring, 20, 90, 4)
    groove.putalpha(ring)
    img.alpha_composite(groove)
    st = mask_of(lambda d: star(d, cx, cy + 10, R * 0.56))
    paste_shadow(img, st, (6, 10), 8, 200)
    img.alpha_composite(metal_layer(metal, st, rnd, angle=-50))
    a = img.getchannel("A")
    img = scratches(img.convert("RGB"), rnd, 40, 255, 30).convert("RGBA")
    img.putalpha(a)
    return img


def flag(rnd):
    import math
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    # The cloth: a wave along its length, hazard stripes with a dark hem
    x0, x1, top, h = 300, S - 110, 170, 380
    pts_top, pts_bot = [], []
    for k in range(41):
        t = k / 40
        x = x0 + (x1 - x0) * t
        dy = math.sin(t * math.pi * 1.6) * 46 * t
        pts_top.append((x, top + dy + t * 20))
        pts_bot.append((x, top + h + dy - t * 30))
    cloth = mask_of(lambda d: d.polygon(pts_top + pts_bot[::-1], fill=255))
    paste_shadow(img, cloth, (10, 16), 14, 160)
    layer = apply_bevel(stripes(cloth), cloth, 50, 110, 8)
    # Folds: light and shade across the wave
    fold = Image.new("L", (S, S), 0)
    fd = ImageDraw.Draw(fold)
    for k in range(40):
        t = k / 40
        x = x0 + (x1 - x0) * t
        v = int(70 + 60 * math.cos(t * math.pi * 1.6))
        fd.rectangle([x, 0, x + (x1 - x0) / 40 + 1, S], fill=v)
    fold = fold.filter(ImageFilter.GaussianBlur(18))
    shade = Image.new("RGBA", (S, S), (0, 0, 0, 255))
    shade.putalpha(ImageChops.multiply(fold.point(lambda v: max(0, 120 - v)), cloth))
    layer.alpha_composite(shade)
    img.alpha_composite(layer)

    # The pole and its cap
    pole = rounded([240, 120, 300, S - 70], 26)
    paste_shadow(img, pole, (8, 12), 10, 180)
    img.alpha_composite(steel(pole, rnd, (236, 240, 244), (86, 92, 102), -80, 120, 120, 8))
    cap = mask_of(lambda d: d.ellipse([214, 70, 326, 182], fill=255))
    paste_shadow(img, cap, (6, 10), 8, 190)
    img.alpha_composite(steel(cap, rnd, YELLOW[0], YELLOW[1], -30, 120, 120, 8))
    base = rounded([170, S - 130, 370, S - 60], 24)
    paste_shadow(img, base, (6, 10), 8, 190)
    img.alpha_composite(steel(base, rnd))
    for x in (205, 335):
        bolt(img, x, S - 95, 18)
    return grime(img, rnd).resize((OUT, OUT), Image.LANCZOS)


def medal_full(rnd, metal):
    return grime(medal(rnd, metal), rnd).resize((OUT, OUT), Image.LANCZOS)


def main():
    root = sys.argv[1]
    out = os.path.join(root, "IronClash/Assets/_Game/Resources/UI")
    rnd = random.Random(23)
    random.seed(23)
    icon(rnd).save(os.path.join(out, "Icon_calendar.png"))
    print("Icon_calendar")
    rnd = random.Random(29)
    random.seed(29)
    mail(rnd).save(os.path.join(out, "Icon_mail.png"))
    print("Icon_mail")
    rnd = random.Random(43)
    random.seed(43)
    flag(rnd).save(os.path.join(out, "Icon_flag.png"))
    print("Icon_flag")
    for name, metal, seed in (("bronze", BRONZE, 31), ("silver", SILVER, 37), ("gold", GOLD, 41)):
        rnd = random.Random(seed)
        random.seed(seed)
        medal_full(rnd, metal).save(os.path.join(out, "Icon_medal_%s.png" % name))
        print("Icon_medal_" + name)


if __name__ == "__main__":
    main()
