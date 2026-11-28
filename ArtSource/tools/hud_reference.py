"""
Battle HUD in the owner's concept-art layout, over the concept-matched scene:
  top-left   red corner: hexagonal chrome portrait frame, name, long slanted green health bar
  top-right  blue corner: mirrored
  top-centre chrome timer frame with the time and the round label underneath

  python ArtSource/tools/hud_reference.py
Writes ArtSource/out/StyleReference/hud_reference.png
"""
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import graffiti as G  # noqa: E402
import hud_mock as H  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DIR = os.path.join(ROOT, "ArtSource", "out", "StyleReference")
RED = (225, 30, 20)
BLUE = (30, 110, 255)


def hex_portrait(path, size, accent):
    """Portrait in a chunky hexagonal chrome frame with a team-colour inner ring and corner bolts."""
    pad = 16
    S = size + pad * 2
    c = int(S * 0.2)
    outer = [(c, 0), (S - c, 0), (S, c), (S, S - c), (S - c, S), (c, S), (0, S - c), (0, c)]
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).polygon(outer, fill=255)
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    out.paste(G.multi_gradient((S, S), H.CHROME).convert("RGBA"), (0, 0), mask)
    inner = Image.new("L", (S, S), 0)
    ci = c - 4
    i0 = pad
    inner_pts = [(i0 + ci, i0), (S - i0 - ci, i0), (S - i0, i0 + ci), (S - i0, S - i0 - ci), (S - i0 - ci, S - i0),
                 (i0 + ci, S - i0), (i0, S - i0 - ci), (i0, i0 + ci)]
    ImageDraw.Draw(inner).polygon(inner_pts, fill=255)
    out.paste(Image.new("RGBA", (S, S), (*accent, 255)), (0, 0), G.dilate(inner, 3))
    img = Image.open(path).convert("RGBA").resize((S, S), Image.LANCZOS)
    pic = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    pic.paste(img, (0, 0), inner)
    out.alpha_composite(pic)
    border = ImageChops.subtract(G.dilate(mask, 3), mask)
    out.paste(Image.new("RGBA", (S, S), (*G.INK, 255)), (0, 0), border)
    d = ImageDraw.Draw(out)
    for (bx, by) in ((c + 8, 8), (S - c - 8, 8), (c + 8, S - 8), (S - c - 8, S - 8)):
        d.ellipse([bx - 4, by - 4, bx + 4, by + 4], fill=(235, 237, 242), outline=G.INK)
    return out


def name_plate(w, h, accent, flip):
    """Dark angled plate behind the name, with a team-colour edge line."""
    pts = [(0, 0), (w, 0), (w - h * 0.9, h), (0, h)]
    if flip:
        pts = [(w - x, y) for x, y in pts]
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    layer.paste(H.brushed_metal((w, h), base=(16, 17, 21)).convert("RGBA"), (0, 0), mask)
    layer.putalpha(ImageChops.multiply(layer.split()[3], Image.new("L", (w, h), 225)))
    edge = ImageChops.subtract(mask, ImageChops.offset(mask, 0, -3))
    layer.paste(Image.new("RGBA", (w, h), (*accent, 255)), (0, 0), edge)
    return layer


def long_bar(w, h, fill, flip):
    """Long slanted health bar: chrome frame, black well, bright green fill with a highlight band."""
    slant = int(h * 1.2)
    pts = [(slant, 0), (w, 0), (w - slant, h), (0, h)] if not flip else [(0, 0), (w - slant, 0), (w, h), (slant, h)]
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    pad = 6
    W, Hh = w + pad * 2, h + pad * 2
    big = Image.new("L", (W, Hh), 0)
    big.paste(mask, (pad, pad))
    out = Image.new("RGBA", (W, Hh), (0, 0, 0, 0))
    out.paste(G.multi_gradient((W, Hh), H.CHROME).convert("RGBA"), (0, 0), G.dilate(big, 5))
    out.paste(Image.new("RGBA", (W, Hh), (*G.INK, 255)), (0, 0), G.dilate(big, 1))
    out.paste(Image.new("RGBA", (W, Hh), (10, 12, 10, 255)), (0, 0), big)
    fw = int(w * fill)
    fm = Image.new("L", (W, Hh), 0)
    if flip:
        ImageDraw.Draw(fm).rectangle([pad + w - fw, 0, W, Hh], fill=255)
    else:
        ImageDraw.Draw(fm).rectangle([0, 0, pad + fw, Hh], fill=255)
    fm = ImageChops.multiply(fm, big)
    out.paste(G.multi_gradient((W, Hh), [(0.0, (190, 255, 120)), (0.45, (70, 220, 40)), (1.0, (25, 140, 20))]).convert("RGBA"), (0, 0), fm)
    hl = Image.new("L", (W, Hh), 0)
    ImageDraw.Draw(hl).rectangle([0, pad, W, pad + h * 0.3], fill=70)
    out.paste(Image.new("RGBA", (W, Hh), (255, 255, 255, 255)), (0, 0), ImageChops.multiply(hl, fm))
    return out


def main():
    base = Image.open(os.path.join(DIR, "arena.png")).convert("RGBA")
    W, Hh = base.size
    hud = Image.new("RGBA", (W, Hh), (0, 0, 0, 0))

    for side, name, accent, hp, por in (("L", "ROBORAGE", RED, 0.82, "portrait_red.png"),
                                         ("R", "IRONCRUSHER", BLUE, 0.88, "portrait_blue.png")):
        flip = side == "R"
        pr = hex_portrait(os.path.join(DIR, por), 120, accent)
        px = 14 if not flip else W - 14 - pr.width
        np_w = 470
        plate = name_plate(np_w, 46, accent, flip)
        nx = px + pr.width - 20 if not flip else px + 20 - np_w
        hud.alpha_composite(plate, (nx, 22))
        label = H.text_layer(name, 30, G.WHITE, (222, 226, 232), (16, 16, 20))
        lx = nx + 30 if not flip else nx + np_w - 30 - label.width
        hud.alpha_composite(label, (lx, 22))
        bar = long_bar(470, 30, hp, flip)
        bx = px + pr.width - 26 if not flip else px + 26 - bar.width
        hud.alpha_composite(bar, (bx, 74))
        hud.alpha_composite(pr, (px, 8))

    # Timer: chrome frame, big white digits, round label plate underneath
    tw, th = 300, 92
    tx = (W - tw) // 2
    hud.alpha_composite(H.chrome_plate((tw, th), [(0, 0), (tw, 0), (tw - 30, th), (30, th)]), (tx, 8))
    timer = H.text_layer("01:45", 52, G.WHITE, (214, 218, 228), (16, 16, 20))
    hud.alpha_composite(timer, (tx + (tw - timer.width) // 2, 14))
    lw, lh = 200, 40
    lx = (W - lw) // 2
    hud.alpha_composite(H.chrome_plate((lw, lh), [(0, 0), (lw, 0), (lw - 18, lh), (18, lh)]), (lx, 8 + th - 4))
    rnd = H.text_layer("ROUND 1", 22, G.WHITE, (214, 218, 228), (16, 16, 20))
    hud.alpha_composite(rnd, (lx + (lw - rnd.width) // 2, 8 + th - 2))

    out = base.copy()
    shadow = Image.new("RGBA", (W, Hh), (0, 0, 0, 0))
    shadow.putalpha(hud.split()[3].filter(ImageFilter.GaussianBlur(6)).point(lambda v: int(v * 0.6)))
    out.alpha_composite(shadow, (4, 6))
    out.alpha_composite(hud)
    path = os.path.join(DIR, "hud_reference.png")
    out.convert("RGB").save(path)
    print(path)


if __name__ == "__main__":
    main()
