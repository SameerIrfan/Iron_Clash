"""Flags for the robots' masts (README Appendix A, 7c): a cloth in the flag's colour with a hem and grommets on the mast
side, a trim round the other three edges and one emblem from the paint shop's sticker sheet (or a chequer).

    python -I make_flag_art.py <project root>

Writes IronClash/Assets/_Game/Resources/Flair/Flag_<id>.png (256 x 160). The ids and order follow Core's Flair.Flags.
"""
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter

W, H = 256, 160
HEM = 22
STICKERS = ["skull", "bolt", "star", "flame", "gear", "crown", "wrench", "target", "teeth", "spider",
            "bomb", "radiation", "paw", "anchor", "eye", "ace", "eight", "wings", "saw", "snow"]

# id: (cloth, trim, emblem or None for the chequer)
FLAGS = {
    "chequered": ((235, 235, 235), (30, 30, 32), None),
    "skull": ((26, 26, 30), (230, 230, 230), "skull"),
    "bolt": ((91, 45, 142), (242, 210, 27), "bolt"),
    "flame": ((43, 47, 54), (224, 106, 27), "flame"),
    "gear": ((78, 90, 40), (170, 175, 180), "gear"),
    "crown": ((110, 20, 32), (201, 162, 39), "crown"),
    "star": ((20, 112, 106), (242, 210, 27), "star"),
    "wings": ((43, 47, 54), (201, 162, 39), "wings"),
    # Weekend events' flags (README 7k)
    "target": ((150, 32, 26), (235, 235, 235), "target"),
    "teeth": ((224, 106, 27), (30, 30, 32), "teeth"),
    "saw": ((120, 124, 132), (242, 196, 27), "saw"),
}


def cell(sheet, name):
    c = 10 + STICKERS.index(name)
    size = sheet.width // 8
    x, y = (c % 8) * size, (c // 8) * size
    return sheet.crop((x, y, x + size, y + size))


def weave(img, rnd):
    """A faint cloth weave and a soft fold shading, so the flag reads as fabric."""
    px = img.load()
    for y in range(H):
        for x in range(W):
            r, g, b, a = px[x, y]
            k = 1.0 + (0.05 if (x // 2 + y // 2) % 2 == 0 else -0.03) + rnd.uniform(-0.025, 0.025)
            k *= 0.9 + 0.1 * (1.0 - abs(y - H * 0.45) / H)
            px[x, y] = (min(255, int(r * k)), min(255, int(g * k)), min(255, int(b * k)), a)


def make(sheet, fid, cloth, trim, emblem, rnd):
    img = Image.new("RGBA", (W, H), cloth + (255,))
    d = ImageDraw.Draw(img)
    if emblem is None:
        cols, rows = 8, 5
        cw, ch = (W - HEM) / cols, H / rows
        for j in range(rows):
            for i in range(cols):
                if (i + j) % 2:
                    d.rectangle([HEM + i * cw, j * ch, HEM + (i + 1) * cw - 1, (j + 1) * ch - 1], fill=trim + (255,))
    else:
        e = cell(sheet, emblem).resize((118, 118), Image.LANCZOS)
        shadow = Image.new("RGBA", e.size, (0, 0, 0, 0))
        shadow.putalpha(e.getchannel("A").point(lambda v: v * 0.45))
        shadow = shadow.filter(ImageFilter.GaussianBlur(3))
        cx, cy = HEM + (W - HEM) // 2 - 59, H // 2 - 59
        img.alpha_composite(shadow, (cx + 3, cy + 4))
        img.alpha_composite(e, (cx, cy))
        # The trim round the free edges
        t = 7
        d.rectangle([HEM, 0, W - 1, t - 1], fill=trim + (255,))
        d.rectangle([HEM, H - t, W - 1, H - 1], fill=trim + (255,))
        d.rectangle([W - t, 0, W - 1, H - 1], fill=trim + (255,))
    # The hem on the mast side, with two grommets
    hem = tuple(int(c * 0.55) for c in (cloth if emblem else (60, 60, 64)))
    d.rectangle([0, 0, HEM - 1, H - 1], fill=hem + (255,))
    d.line([HEM - 1, 0, HEM - 1, H - 1], fill=(0, 0, 0, 255), width=2)
    for gy in (24, H - 24):
        d.ellipse([HEM // 2 - 7, gy - 7, HEM // 2 + 7, gy + 7], fill=(190, 192, 196, 255))
        d.ellipse([HEM // 2 - 3, gy - 3, HEM // 2 + 3, gy + 3], fill=(30, 30, 32, 255))
    weave(img, rnd)
    return img


def main():
    root = sys.argv[1]
    sheet = Image.open(os.path.join(root, "IronClash/Assets/_Game/Resources/Paint/S_Stickers.png")).convert("RGBA")
    out = os.path.join(root, "IronClash/Assets/_Game/Resources/Flair")
    os.makedirs(out, exist_ok=True)
    rnd = random.Random(7)
    for fid, (cloth, trim, emblem) in FLAGS.items():
        make(sheet, fid, cloth, trim, emblem, rnd).save(os.path.join(out, f"Flag_{fid}.png"))
        print("Flag_" + fid)


if __name__ == "__main__":
    main()
