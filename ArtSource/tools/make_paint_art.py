"""
Paint shop art (Paint screen): pattern masks and the sheet of race-number digits and stickers.

  python ArtSource/tools/make_paint_art.py

Writes IronClash/Assets/_Game/Resources/Paint/P_<pattern>.png (white, the mask in alpha; 2.4 m across, left to right is
the robot's tail to nose) and S_Stickers.png (8 x 4 cells of 128 px: digits 0-9, then 20 stickers, in the order of
Core/Runtime/Progression/Cosmetics.cs), and a preview to ArtSource/out/Paint/paint_preview.png.
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Paint")
PREVIEW = os.path.join(ROOT, "ArtSource", "out", "Paint")
FONT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Fonts", "Roboto-Bold.ttf")
rng = np.random.default_rng(1202)
N, SS = 512, 2
M = N * SS


# ---- patterns
def blank():
    im = Image.new("L", (M, M), 0)
    return im, ImageDraw.Draw(im)


def racing():
    im, d = blank()
    for v in (0.46, 0.54):
        d.rectangle([0, (v - 0.025) * M, M, (v + 0.025) * M], fill=255)
    return im


def chevrons():
    im, d = blank()
    for k in range(-2, 9):
        x = k * M / 6
        for s in (1, -1):
            d.polygon([(x + M * .22, M / 2), (x + M * .28, M / 2), (x + M * .28 - M * .25, M / 2 + s * M / 2),
                       (x + M * .22 - M * .25, M / 2 + s * M / 2)], fill=255)
    return im


def hazard():
    im, d = blank()
    w = M / 8
    for k in range(-9, 9):
        x = k * w
        d.polygon([(x, 0), (x + w * .42, 0), (x + M + w * .42, M), (x + M, M)], fill=255)
    return im


def flames():
    """Hot-rod flames: solid at the nose, tongues licking back."""
    im, d = blank()
    n = 7
    h = M / n
    for k in range(-1, n + 1):
        y = (k + .5) * h
        tip = M * (0.22 + 0.2 * (k % 2) + 0.05 * rng.random())
        top, low = [], []
        for i in range(33):
            t = i / 32
            x = tip + (M * 0.86 - tip) * t
            half = h * 0.62 * t ** 0.75
            bend = h * 0.22 * math.sin(t * math.pi * 1.6 + k) * (1 - t)
            top.append((x, y + bend - half))
            low.append((x, y + bend + half))
        d.polygon(top + low[::-1], fill=255)
    d.rectangle([M * 0.84, 0, M, M], fill=255)
    for k in range(0, n + 1):  # teardrop gaps between the tongues
        y = k * h
        d.ellipse([M * 0.60, y - h * .13, M * 0.80, y + h * .13], fill=0)
    return im


def field(scale, octaves=3):
    """Smooth tileable noise, 0..1 by rank."""
    f = np.zeros((M, M))
    a = 1.0
    for o in range(octaves):
        c = scale * 2 ** o
        g = np.tile(rng.random((c, c)), (3, 3))
        im = Image.fromarray((g * 255).astype(np.uint8)).resize((M * 3, M * 3), Image.BICUBIC)
        f += a * np.asarray(im, float)[M:2 * M, M:2 * M] / 255
        a *= 0.5
    r = np.empty(f.size)
    r[np.argsort(f.ravel())] = np.linspace(0, 1, f.size)
    return r.reshape(M, M)


def camo():
    return Image.fromarray(((field(6, 2) > 0.62) * 255).astype(np.uint8))


def tiger():
    im, d = blank()
    n = 9
    for k in range(n + 1):
        for s in (1, -1):
            x0 = (k + 0.5 * (s > 0)) * M / n
            edge = M / 2 + s * M / 2
            reach = M * (0.36 + 0.1 * rng.random())
            a, b = [], []
            for i in range(25):
                t = i / 24
                y = edge - s * reach * t
                x = x0 + M * 0.03 * math.sin(t * 5 + k * 1.7)
                w = M * 0.032 * (1 - t) ** 0.6
                a.append((x - w, y))
                b.append((x + w, y))
            d.polygon(a + b[::-1], fill=255)
    return im


def checker():
    im, d = blank()
    c = M / 16
    for i in range(16):
        for j in range(16):
            # squares over the tail half, thinning out towards the nose
            if (i + j) % 2 == 0 and (i < 7 or (i < 11 and rng.random() < 1 - (i - 6) / 5)):
                d.rectangle([i * c, j * c, (i + 1) * c - 1, (j + 1) * c - 1], fill=255)
    return im


def lightning():
    im, d = blank()
    pts = [(0, .20), (.30, .30), (.27, .36), (.58, .40), (.54, .455), (1, .49), (.66, .435), (.70, .385), (.40, .345), (.43, .285), (0, .13)]
    for s in (1, -1):
        d.polygon([(x * M, (0.5 + s * (0.5 - y)) * M) for x, y in pts], fill=255)
    return im


def splatter():
    im, d = blank()
    for _ in range(26):
        cx, cy, r = rng.random() * M, rng.random() * M, M * (0.02 + 0.045 * rng.random())
        for dx in (-M, 0, M):
            for dy in (-M, 0, M):
                d.ellipse([cx + dx - r, cy + dy - r, cx + dx + r, cy + dy + r], fill=255)
        for _ in range(14):
            a, far = rng.random() * 2 * math.pi, r * (1.1 + 1.6 * rng.random() ** 2)
            q = r * 0.28 * rng.random() + M * 0.003
            x, y = cx + math.cos(a) * far, cy + math.sin(a) * far
            d.ellipse([x - q, y - q, x + q, y + q], fill=255)
            d.line([(cx, cy), (x, y)], fill=255, width=max(1, int(q)))
    return im


def hexes():
    im, d = blank()
    side = M / 24
    f = field(4, 1)
    for i in range(-1, 18):
        for j in range(-1, 16):
            cx, cy = i * side * 1.5, (j + 0.5 * (i % 2)) * side * math.sqrt(3)
            if f[int(cy) % M, int(cx) % M] < 0.55:
                continue
            r = side * 0.86
            d.polygon([(cx + r * math.cos(k * math.pi / 3), cy + r * math.sin(k * math.pi / 3)) for k in range(6)], fill=255)
    return im


PATTERNS = [racing, chevrons, hazard, flames, camo, tiger, checker, lightning, splatter, hexes]

# ---- digits and stickers: drawn on a 0..100 square, 4x size, then given a dark outline
C, K = 128, 4
WHITE, YELLOW, ORANGE, RED = (240, 240, 236), (255, 196, 30), (245, 120, 20), (214, 40, 34)
STEEL, DARK, GREEN, CYAN = (150, 156, 164), (22, 23, 26), (120, 196, 60), (90, 200, 235)


class Pen:
    def __init__(self):
        self.im = Image.new("RGBA", (C * K, C * K), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    def at(self, pts):
        # kept 6% inside the cell, so the outline fits
        s = C * K / 100
        return [((6 + x * 0.88) * s, (6 + y * 0.88) * s) for x, y in pts]

    def poly(self, pts, c):
        self.d.polygon(self.at(pts), fill=c + (255,))

    def oval(self, x, y, rx, ry, c):
        a, b = self.at([(x - rx, y - ry), (x + rx, y + ry)])
        self.d.ellipse([a, b], fill=c + (255,))

    def line(self, pts, w, c):
        self.d.line(self.at(pts), fill=c + (255,), width=int(w * 0.88 * C * K / 100), joint="curve")
        for x, y in pts:
            self.oval(x, y, w / 2, w / 2, c)

    def rect(self, x0, y0, x1, y1, c):
        a, b = self.at([(x0, y0), (x1, y1)])
        self.d.rectangle([a, b], fill=c + (255,))

    def arc(self, x, y, r, a0, a1, w, c):
        self.line([(x + r * math.cos(math.radians(a)), y + r * math.sin(math.radians(a))) for a in np.linspace(a0, a1, 24)], w, c)

    def cut(self, pts):
        self.d.polygon(self.at(pts), fill=(0, 0, 0, 0))

    def star(self, x, y, r, r2, n, c):
        self.poly([(x + (r if i % 2 == 0 else r2) * math.cos(math.radians(-90 + i * 180 / n)),
                    y + (r if i % 2 == 0 else r2) * math.sin(math.radians(-90 + i * 180 / n))) for i in range(2 * n)], c)

    def done(self):
        """Dark outline around the shape, then down to the cell size (shrunk so neighbours never bleed in through mipmaps)."""
        a = self.im.getchannel("A")
        out = Image.new("RGBA", self.im.size, DARK + (255,))
        out.putalpha(a.filter(ImageFilter.MaxFilter(2 * K * 4 + 1)))
        out.alpha_composite(self.im)
        out = out.resize((C - 16, C - 16), Image.LANCZOS)
        arr = np.asarray(out).copy()
        arr[arr[..., 3] == 0] = DARK + (0,)
        return Image.fromarray(arr)


def digit(n):
    """Race digits in the game's own typeface, extra heavy."""
    p = Pen()
    font = ImageFont.truetype(FONT, int(C * K * 0.92))
    box = p.d.textbbox((0, 0), str(n), font=font)
    x = (C * K - box[0] - box[2]) / 2
    y = (C * K - box[1] - box[3]) / 2
    p.d.text((x, y), str(n), font=font, fill=WHITE + (255,), stroke_width=K * 2, stroke_fill=WHITE + (255,))
    return p.done()


def skull(p):
    p.oval(50, 42, 34, 31, WHITE)
    p.rect(33, 60, 67, 86, WHITE)
    p.oval(37, 46, 9, 10, DARK)
    p.oval(63, 46, 9, 10, DARK)
    p.poly([(50, 56), (44, 66), (56, 66)], DARK)
    for x in (42, 50, 58):
        p.line([(x, 74), (x, 84)], 2.5, DARK)


def bolt(p):
    p.poly([(60, 2), (20, 56), (44, 56), (36, 98), (80, 40), (54, 40)], YELLOW)


def star(p):
    p.star(50, 53, 48, 20, 5, YELLOW)


def flame(p):
    p.poly([(50, 2), (62, 22), (74, 34), (84, 58), (76, 84), (50, 97), (24, 84), (16, 58), (28, 34), (40, 42)], ORANGE)
    p.poly([(52, 40), (66, 60), (64, 80), (50, 90), (36, 80), (34, 62), (46, 64)], YELLOW)


def gear(p):
    for i in range(8):
        a = math.radians(i * 45)
        p.line([(50, 50), (50 + 38 * math.cos(a), 50 + 38 * math.sin(a))], 15, STEEL)
    p.oval(50, 50, 31, 31, STEEL)
    p.oval(50, 50, 13, 13, DARK)


def crown(p):
    p.poly([(8, 26), (30, 50), (50, 10), (70, 50), (92, 26), (84, 86), (16, 86)], YELLOW)
    for x, y in ((8, 24), (50, 9), (92, 24)):
        p.oval(x, y, 7, 7, YELLOW)
    p.rect(18, 70, 82, 78, RED)


def wrench(p):
    p.line([(24, 76), (72, 28)], 15, STEEL)
    p.oval(74, 26, 20, 20, STEEL)
    p.oval(24, 76, 16, 16, STEEL)
    p.cut([(70, 30), (80, -4), (108, 20)])
    p.oval(24, 76, 7, 7, DARK)


def target(p):
    for r, c in ((46, WHITE), (36, RED), (25, WHITE), (14, RED)):
        p.oval(50, 50, r, r, c)


def teeth(p):
    p.poly([(2, 34), (26, 22), (50, 18), (74, 22), (98, 34), (92, 62), (50, 84), (8, 62)], RED)
    for i in range(6):
        x = 10 + i * 13.4
        y = 30 - 9 * math.sin(math.pi * (i + 0.5) / 6)
        p.poly([(x, y), (x + 12.5, y), (x + 6, 49)], WHITE)
    for i in range(4):
        x = 22 + i * 14.2
        y = 70 + 8 * math.sin(math.pi * (i + 0.5) / 4)
        p.poly([(x, y), (x + 13, y), (x + 6, 56)], WHITE)


def spider(p):
    for s in (1, -1):
        for dy, k in ((-26, -10), (-10, -2), (8, 8), (24, 18)):
            p.line([(50, 52), (50 + s * 24, 52 + dy * .6), (50 + s * 42, 52 + dy + k)], 6, WHITE)
    p.oval(50, 62, 17, 21, WHITE)
    p.oval(50, 36, 12, 12, WHITE)
    p.poly([(43, 54), (57, 54), (50, 62), (57, 70), (43, 70), (50, 62)], RED)


def bomb(p):
    p.oval(44, 60, 35, 35, STEEL)
    p.line([(66, 34), (74, 22), (84, 24)], 7, WHITE)
    p.star(86, 22, 16, 6, 6, YELLOW)
    p.oval(34, 48, 9, 9, WHITE)


def radiation(p):
    p.oval(50, 50, 47, 47, YELLOW)
    for a in (-90, 30, 150):
        p.poly([(50, 50)] + [(50 + 40 * math.cos(math.radians(a + k)), 50 + 40 * math.sin(math.radians(a + k))) for k in range(-30, 31, 6)], DARK)
    p.oval(50, 50, 13, 13, YELLOW)
    p.oval(50, 50, 8, 8, DARK)


def paw(p):
    p.oval(50, 68, 27, 21, WHITE)
    for x, y in ((16, 46), (37, 22), (63, 22), (84, 46)):
        p.oval(x, y, 11, 15, WHITE)


def anchor(p):
    p.line([(50, 24), (50, 88)], 10, WHITE)
    p.line([(30, 38), (70, 38)], 9, WHITE)
    p.arc(50, 52, 37, 15, 165, 10, WHITE)
    p.oval(50, 16, 13, 13, WHITE)
    p.oval(50, 16, 6, 6, DARK)


def eye(p):
    p.poly([(0, 50), (26, 26), (50, 18), (74, 26), (100, 50), (74, 74), (50, 82), (26, 74)], WHITE)
    p.oval(50, 50, 24, 24, GREEN)
    p.oval(50, 50, 7, 21, DARK)


def ace(p):
    p.poly([(50, 2), (90, 48), (90, 62), (78, 74), (64, 72), (55, 64), (62, 98), (38, 98), (45, 64), (36, 72), (22, 74), (10, 62), (10, 48)], WHITE)


def eight(p):
    p.oval(50, 50, 47, 47, STEEL)
    p.oval(50, 50, 41, 41, DARK)
    p.oval(50, 50, 25, 25, WHITE)
    for y, r in ((41, 9), (58, 11)):
        p.oval(50, y, r, r, DARK)
        p.oval(50, y, r * 0.45, r * 0.45, WHITE)


def wings(p):
    for s in (1, -1):
        for i in range(4):
            y = 30 + i * 13
            p.poly([(50 + s * 8, y - 6), (50 + s * (50 - i * 9), y - 14 + i * 2), (50 + s * (44 - i * 9), y - 1 + i * 2), (50 + s * 8, y + 8)], WHITE)
    p.poly([(50, 14), (64, 36), (60, 76), (50, 90), (40, 76), (36, 36)], RED)


def saw(p):
    p.star(50, 50, 48, 35, 12, STEEL)
    p.oval(50, 50, 29, 29, WHITE)
    p.oval(50, 50, 11, 11, DARK)


def snow(p):
    for i in range(6):
        a = math.radians(i * 60 - 90)
        p.line([(50, 50), (50 + 45 * math.cos(a), 50 + 45 * math.sin(a))], 9, CYAN)
        m = (50 + 26 * math.cos(a), 50 + 26 * math.sin(a))
        for s in (-1, 1):
            p.line([m, (m[0] + 16 * math.cos(a + s * 0.9), m[1] + 16 * math.sin(a + s * 0.9))], 7, CYAN)


STICKERS = [skull, bolt, star, flame, gear, crown, wrench, target, teeth, spider, bomb, radiation, paw, anchor, eye, ace, eight, wings, saw, snow]

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(PREVIEW, exist_ok=True)
    prev = Image.new("RGB", (5 * 210 + 10, 2 * 220 + 560), (60, 62, 66))
    for k, f in enumerate(PATTERNS):
        a = f().resize((N, N), Image.LANCZOS)
        im = Image.new("RGBA", (N, N), (255, 255, 255, 255))
        im.putalpha(a)
        im.save(os.path.join(OUT, "P_%s.png" % f.__name__))
        print(f.__name__, "covers %.0f%%" % (np.asarray(a).mean() / 2.55))
        t = Image.new("RGB", (N, N), (190, 24, 24))
        t.paste((30, 31, 34), mask=a)
        prev.paste(t.resize((200, 200)), (10 + (k % 5) * 210, 10 + (k // 5) * 220))
    sheet = Image.new("RGBA", (C * 8, C * 4), DARK + (0,))
    cells = [digit(n) for n in range(10)]
    for f in STICKERS:
        pen = Pen()
        f(pen)
        cells.append(pen.done())
    for i, c in enumerate(cells):
        sheet.paste(c, ((i % 8) * C + 8, (i // 8) * C + 8))
    sheet.save(os.path.join(OUT, "S_Stickers.png"))
    bg = Image.new("RGB", sheet.size, (170, 26, 26))
    bg.paste((24, 60, 170), (512, 0, 1024, 512))
    bg.paste(sheet, mask=sheet.getchannel("A"))
    prev.paste(bg, (10, 460))
    prev.save(os.path.join(PREVIEW, "paint_preview.png"))
