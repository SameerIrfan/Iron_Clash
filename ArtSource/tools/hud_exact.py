"""
Battle HUD matching the owner's concept image exactly (measured from the 1672 x 941 reference).

  python ArtSource/tools/hud_exact.py

Writes:
  IronClash/Assets/_Game/Resources/HUD/*.png      sprites at 2x for the in-game HUD (uGUI)
  ArtSource/out/StyleReference/hud_exact.png      mock-up over the concept-matched scene
  ArtSource/out/StyleReference/hud_compare.png    reference HUD strip above ours, for checking

Layout (reference pixels; the game uses the same numbers with a 1672 x 941 reference canvas):
  portrait frame 165 x 135 at (15, 17)     name plate 245 x 39 at (150, 25)     health bar 440 x 39 at (165, 63)
  timer frame 260 x 79 at (706, 13)        round plate 172 x 37 at (750, 92)    right side mirrored
"""
import glob
import os
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFont

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import graffiti as G  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(ROOT, "ArtSource", "out", "StyleReference")
UNITY = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "HUD")
PORTRAITS = os.path.join(ROOT, "ArtSource", "out", "Portraits")
REFERENCE = os.environ.get("IRONCLASH_HUD_REFERENCE", "")
FONT = r"C:\Windows\Fonts\Roboto-Bold.ttf"
K = 2  # sprite scale

CHROME = [(0.0, (236, 238, 242)), (0.35, (168, 172, 180)), (0.5, (96, 100, 108)), (0.62, (150, 154, 162)), (1.0, (205, 208, 214))]
WELL = (7, 8, 8)
PLATE_TOP, PLATE_BOTTOM = (26, 27, 30), (8, 8, 10)
LIME = [(0.0, (150, 255, 70)), (0.45, (82, 232, 24)), (1.0, (40, 176, 8))]

# Reference geometry
PORTRAIT = (165, 135)
PLATE = (245, 39)
BAR = (440, 39)
TIMER = (260, 79)
ROUND = (172, 37)


def poly_mask(size, pts):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).polygon(pts, fill=255)
    return m


def inset_poly(pts, d):
    """Inset a convex polygon by d pixels (shrinks toward its centroid along each edge normal)."""
    P = np.array(pts, dtype=float)
    n = len(P)
    lines = []
    cx, cy = P.mean(axis=0)
    for i in range(n):
        a, b = P[i], P[(i + 1) % n]
        v = b - a
        nrm = np.array([-v[1], v[0]]) / (np.hypot(*v) or 1)
        if np.dot(nrm, np.array([cx, cy]) - a) < 0:
            nrm = -nrm
        lines.append((a + nrm * d, v))
    out = []
    for i in range(n):
        (p1, v1), (p2, v2) = lines[i - 1], lines[i]
        A = np.array([v1, -v2]).T
        try:
            t = np.linalg.solve(A, p2 - p1)
            out.append(tuple(p1 + v1 * t[0]))
        except np.linalg.LinAlgError:
            out.append(tuple(p2))
    return out


def scale(pts, k=K):
    return [(x * k, y * k) for x, y in pts]


def chrome_ring(size, outer, width, inner_fill, inner_grad=None):
    """Chrome bezel of the given width around a polygon, with a filled interior."""
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    om = poly_mask(size, outer)
    layer.paste(G.multi_gradient(size, CHROME).convert("RGBA"), (0, 0), om)
    inner = inset_poly(outer, width)
    im = poly_mask(size, inner)
    # thin dark line between bezel and interior
    line = ImageChops.subtract(poly_mask(size, inset_poly(outer, width - K)), im)
    layer.paste(Image.new("RGBA", size, (30, 31, 34, 255)), (0, 0), line)
    if inner_grad:
        layer.paste(G.multi_gradient(size, inner_grad).convert("RGBA"), (0, 0), im)
    else:
        layer.paste(Image.new("RGBA", size, (*inner_fill, 255)), (0, 0), im)
    # specular highlight along the top of the bezel
    hl = ImageChops.subtract(om, ImageChops.offset(om, 0, 2 * K))
    layer.paste(Image.new("RGBA", size, (255, 255, 255, 255)), (0, 0), hl.point(lambda v: int(v * 0.8)))
    edge = ImageChops.subtract(G.dilate(om, K), om)
    layer.paste(Image.new("RGBA", size, (12, 12, 14, 255)), (0, 0), edge)
    return layer, inner


# ------------------------------------------------------------------ sprites

def portrait_frame_outline():
    w, h = PORTRAIT
    c = 24
    return [(c, 0), (w - c, 0), (w, c), (w, h - c), (w - c, h), (c, h), (0, h - c), (0, c)]


def make_portrait(portrait_png):
    w, h = PORTRAIT
    size = (w * K + 4 * K, h * K + 4 * K)
    off = 2 * K
    outer = [(x + off, y + off) for x, y in scale(portrait_frame_outline())]
    layer, inner = chrome_ring(size, outer, 7 * K, (14, 15, 18))
    pic = Image.open(portrait_png).convert("RGBA")
    # cover-fit the square render into the frame window, framing the robot slightly low
    win = poly_mask(size, inner)
    bx = win.getbbox()
    ww, wh = bx[2] - bx[0], bx[3] - bx[1]
    # Fit the whole robot (found by brightness against the dark studio) into the window, as in the concept:
    # the full machine is visible, filling slightly more than the window, edges just cropped.
    lum = pic.convert("L").point(lambda v: 255 if v > 34 else 0)
    rb = lum.getbbox() or (0, 0, pic.width, pic.height)
    rw, rh = rb[2] - rb[0], rb[3] - rb[1]
    s = min(ww * 1.1 / rw, wh * 1.08 / rh)
    s = max(s, max(ww / pic.width, wh / pic.height))  # never leave the window uncovered
    pic = pic.resize((int(pic.width * s), int(pic.height * s)), Image.LANCZOS)
    cx = (rb[0] + rb[2]) / 2 * s
    cy = (rb[1] + rb[3]) / 2 * s
    canvas = Image.new("RGBA", size, (0, 0, 0, 0))
    ox = int(bx[0] + ww / 2 - cx)
    oy = int(bx[1] + wh * 0.54 - cy)  # sit slightly low, like the concept
    ox = min(bx[0], max(bx[0] + ww - pic.width, ox))
    oy = min(bx[1], max(bx[1] + wh - pic.height, oy))
    canvas.paste(pic, (ox, oy))
    clipped = Image.new("RGBA", size, (0, 0, 0, 0))
    clipped.paste(canvas, (0, 0), win)
    layer.alpha_composite(clipped)
    return layer


def name_plate(flip=False):
    w, h = PLATE
    pts = [(0, 0), (w - 28, 0), (w, h), (0, h)]
    if flip:
        pts = [(w - x, y) for x, y in pts]
    size = (w * K, h * K)
    m = poly_mask(size, scale(pts))
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    grad = G.multi_gradient(size, [(0.0, PLATE_TOP), (1.0, PLATE_BOTTOM)]).convert("RGBA")
    layer.paste(grad, (0, 0), m)
    layer.putalpha(ImageChops.multiply(layer.split()[3], Image.new("L", size, 238)))
    return layer


def bar_outline(flip=False):
    w, h = BAR
    pts = [(0, 0), (w - 36, 0), (w, h), (0, h)]
    return [(w - x, y) for x, y in pts] if flip else pts


def bar_frame(flip=False):
    size = (BAR[0] * K, BAR[1] * K)
    layer, inner = chrome_ring(size, scale(bar_outline(flip)), 4 * K, WELL)
    return layer, inner


def bar_fill(flip=False):
    """Full-length lime fill in the well's shape (slanted outer end). The game slides it under a mask."""
    size = (BAR[0] * K, BAR[1] * K)
    well = inset_poly(scale(bar_outline(flip)), 8 * K)
    m = poly_mask(size, well)
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    bb = m.getbbox()
    band = G.multi_gradient((size[0], bb[3] - bb[1]), LIME).convert("RGBA")
    grad = Image.new("RGBA", size, (0, 0, 0, 0))
    grad.paste(band, (0, bb[1]))
    layer.paste(grad, (0, 0), m)
    hl = Image.new("L", size, 0)
    ImageDraw.Draw(hl).rectangle([0, bb[1], size[0], bb[1] + (bb[3] - bb[1]) * 0.35], fill=60)
    layer.paste(Image.new("RGBA", size, (255, 255, 255, 255)), (0, 0), ImageChops.multiply(hl, m))
    return layer, m


def timer_frame():
    w, h = TIMER
    ear = 30
    size = ((w + ear * 2) * K, (h + 4) * K)
    out = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(out)
    # Side brackets behind the frame, each with an amber light
    for side in (-1, 1):
        # Mechanical bracket: dark angled housing with an inner lip and a diagonal amber marker
        if side < 0:
            pts = [(0, 14), (ear + 16, 8), (ear + 16, 74), (6, 66)]
            lip = [(5, 22), (ear + 4, 18), (ear + 4, 64), (9, 58)]
            amber = [(14, 26), (20, 24), (24, 46), (18, 48)]
        else:
            X = w + ear * 2
            pts = [(X, 14), (X - ear - 16, 8), (X - ear - 16, 74), (X - 6, 66)]
            lip = [(X - 5, 22), (X - ear - 4, 18), (X - ear - 4, 64), (X - 9, 58)]
            amber = [(X - 14, 26), (X - 20, 24), (X - 24, 46), (X - 18, 48)]
        d.polygon(scale(pts), fill=(30, 31, 35, 255), outline=(110, 112, 118, 255))
        d.polygon(scale(lip), fill=(12, 12, 14, 255))
        d.polygon(scale(amber), fill=(255, 176, 24, 255))
    frame = [(24, 0), (w - 24, 0), (w, 20), (w - 16, h), (16, h), (0, 20)]
    frame = [(x + ear, y + 2) for x, y in frame]
    ring, inner = chrome_ring(size, scale(frame), 9 * K, (10, 10, 12))
    out.alpha_composite(ring)
    d = ImageDraw.Draw(out)
    for bx in (ear + 22, ear + w - 22):  # screws on the upper corners
        d.ellipse([(bx - 3) * K, 6 * K, (bx + 3) * K, 12 * K], fill=(70, 72, 78, 255), outline=(25, 25, 28, 255), width=K)
    for sx in (ear + 9, ear + w - 9):    # slots on the sides
        d.rounded_rectangle([(sx - 2) * K, 30 * K, (sx + 2) * K, 52 * K], radius=2 * K, fill=(25, 25, 28, 255))
    return out, ear


def round_plate():
    w, h = ROUND
    pts = [(0, 0), (w, 0), (w - 13, h), (13, h)]
    layer, _ = chrome_ring((w * K, h * K), scale(pts), 3 * K, (10, 10, 12))
    return layer


# ------------------------------------------------------------------ mock-up

def text(draw, xy, s, size, anchor):
    font = ImageFont.truetype(FONT, size)
    draw.text(xy, s, font=font, fill=(248, 248, 250), anchor=anchor)


def down(img):
    return img.resize((img.width // K, img.height // K), Image.LANCZOS)


def compose(base, left_portrait, right_portrait, left_name, right_name, left_hp, right_hp, time_text="01:45", round_text="ROUND 1"):
    W, H = base.size
    hud = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for flip, name, hp, por in ((False, left_name, left_hp, left_portrait), (True, right_name, right_hp, right_portrait)):
        px = 15 if not flip else W - 15 - PORTRAIT[0]
        plate_x = 150 if not flip else W - 150 - PLATE[0]
        bar_x = 165 if not flip else W - 165 - BAR[0]
        hud.alpha_composite(down(name_plate(flip)), (plate_x, 25))
        frame, _ = bar_frame(flip)
        hud.alpha_composite(down(frame), (bar_x, 63))
        fill, well_mask = bar_fill(flip)
        # Slide the full fill so its slanted leading edge sits at the health fraction, clipped to the well
        span = BAR[0] * K
        shift_px = int(-(1 - hp) * span * (1 if not flip else -1) * 0.93)
        moved = Image.new("RGBA", fill.size, (0, 0, 0, 0))
        moved.paste(fill, (shift_px, 0))
        clipped = Image.new("RGBA", fill.size, (0, 0, 0, 0))
        clipped.paste(moved, (0, 0), well_mask)
        hud.alpha_composite(down(clipped), (bar_x, 63))
        hud.alpha_composite(down(make_portrait(por)), (px - 2, 17 - 2))
        d = ImageDraw.Draw(hud)
        if not flip:
            text(d, (182, 56), name, 27, "ls")
        else:
            text(d, (W - 186, 56), name, 27, "rs")
    tf, ear = timer_frame()
    hud.alpha_composite(down(tf), ((W - TIMER[0]) // 2 - ear, 13 - 2))
    hud.alpha_composite(down(round_plate()), ((W - ROUND[0]) // 2, 92))
    d = ImageDraw.Draw(hud)
    text(d, (W // 2, 70), time_text, 48, "ms")
    text(d, (W // 2, 120), round_text, 27, "ms")
    out = base.convert("RGBA").copy()
    out.alpha_composite(hud)
    return out


def export_sprites():
    os.makedirs(UNITY, exist_ok=True)
    name_plate(False).save(os.path.join(UNITY, "PlateL.png"))
    name_plate(True).save(os.path.join(UNITY, "PlateR.png"))
    for flip, tag in ((False, "L"), (True, "R")):
        frame, _ = bar_frame(flip)
        frame.save(os.path.join(UNITY, f"BarFrame{tag}.png"))
        fill, mask = bar_fill(flip)
        fill.save(os.path.join(UNITY, f"BarFill{tag}.png"))
        m = Image.new("RGBA", mask.size, (255, 255, 255, 0))
        m.putalpha(mask)
        m.save(os.path.join(UNITY, f"BarWell{tag}.png"))
    tf, _ = timer_frame()
    tf.save(os.path.join(UNITY, "TimerFrame.png"))
    round_plate().save(os.path.join(UNITY, "RoundPlate.png"))
    for png in glob.glob(os.path.join(PORTRAITS, "*.png")):
        make_portrait(png).save(os.path.join(UNITY, "Portrait_" + os.path.basename(png)))


def main():
    export_sprites()
    base = Image.open(os.path.join(OUT_DIR, "arena.png"))
    mock = compose(base, os.path.join(PORTRAITS, "RoboRage_red.png"), os.path.join(PORTRAITS, "IronCrusher_blue.png"),
                   "RoboRage", "IronCrusher", 0.85, 0.70)
    mock.convert("RGB").save(os.path.join(OUT_DIR, "hud_exact.png"))
    if REFERENCE and os.path.exists(REFERENCE):
        ref = Image.open(REFERENCE).convert("RGB")
        strip_h = 160
        cmp_img = Image.new("RGB", (ref.width, strip_h * 2 + 10), (40, 40, 44))
        cmp_img.paste(ref.crop((0, 0, ref.width, strip_h)), (0, 0))
        cmp_img.paste(mock.convert("RGB").crop((0, 0, ref.width, strip_h)), (0, strip_h + 10))
        cmp_img.save(os.path.join(OUT_DIR, "hud_compare.png"))
    print("done")


if __name__ == "__main__":
    main()
