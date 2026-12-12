"""
Arena textures, generated (tileable) plus crowd backdrops cut from the owner's arena pictures.

  python ArtSource/tools/make_arena_textures.py

Writes into IronClash/Assets/_Game/Resources/Arenas/:
  T_FloorSteel.png   1024 px tileable worn steel floor: 2 x 2 plates per tile with seams, bolts, scratches, grime
  T_Hazard.png       512 px tileable worn yellow-and-black diagonal hazard stripes
  Crowd_<arena>.png  wide crowd strips cut from ArtSource/OwnerArtPacks/Iron-Clash-Broadcast-Art-Pack/in-game/arenas (the owner's art)
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Arenas")
ARENAS = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "Iron-Clash-Broadcast-Art-Pack", "Iron Clash Broadcast", "in-game", "arenas")
rng = np.random.default_rng(1127)


def tile_noise(n, octaves=5, base=4):
    """Tileable value noise in 0..1: sums of upscaled random grids that wrap."""
    out = np.zeros((n, n))
    amp, total = 1.0, 0.0
    for o in range(octaves):
        cells = base * 2 ** o
        grid = rng.random((cells, cells))
        img = Image.fromarray((grid * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC, reducing_gap=None)
        # wrap-safe: blur a 3x3 tiled copy and cut the middle, so edges match
        big = Image.new("L", (n * 3, n * 3))
        for i in range(3):
            for j in range(3):
                big.paste(img, (i * n, j * n))
        big = big.filter(ImageFilter.GaussianBlur(n / cells / 2))
        layer = np.asarray(big.crop((n, n, 2 * n, 2 * n)), dtype=float) / 255
        out += layer * amp
        total += amp
        amp *= 0.5
    return out / total


def floor_steel(n=1024):
    base = 0.36 + (tile_noise(n, 6, 4) - 0.5) * 0.16          # uneven steel
    grime = tile_noise(n, 4, 2)
    base -= np.clip(grime - 0.55, 0, 1) * 0.35                  # darker grime patches
    img = Image.fromarray(np.clip(base * 255, 0, 255).astype(np.uint8)).convert("RGB")
    # slight blue-grey tint
    arr = np.asarray(img, dtype=float)
    arr[..., 2] *= 1.06
    arr[..., 0] *= 0.97
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img, "RGBA")
    # scratches: thin light lines in random directions (wrapped)
    for _ in range(420):
        x, y = rng.integers(0, n, 2)
        ang = rng.uniform(0, np.pi)
        length = rng.uniform(15, 110)
        dx, dy = np.cos(ang) * length, np.sin(ang) * length
        a = int(rng.uniform(25, 70))
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                d.line([(x + ox, y + oy), (x + dx + ox, y + dy + oy)], fill=(200, 205, 210, a), width=1)
    # plate seams (2 x 2 plates per tile) and bolts along them
    half = n // 2
    for k in (0, half):
        d.line([(0, k), (n, k)], fill=(20, 22, 26, 255), width=4)
        d.line([(k, 0), (k, n)], fill=(20, 22, 26, 255), width=4)
        d.line([(0, k + 3), (n, k + 3)], fill=(150, 155, 160, 90), width=1)
        d.line([(k + 3, 0), (k + 3, n)], fill=(150, 155, 160, 90), width=1)
    for k in (0, half):
        for t in range(0, n, 64):
            for (bx, by) in ((t + 32, k + 14), (t + 32, k - 14), (k + 14, t + 32), (k - 14, t + 32)):
                bx %= n
                by %= n
                d.ellipse([bx - 5, by - 5, bx + 5, by + 5], fill=(70, 74, 80, 255), outline=(25, 27, 30, 255))
                d.ellipse([bx - 2, by - 3, bx + 1, by], fill=(160, 165, 170, 200))
    # rust spots
    for _ in range(60):
        x, y = rng.integers(0, n, 2)
        r = rng.uniform(3, 18)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(110, 70, 40, int(rng.uniform(20, 60))))
    return img.filter(ImageFilter.GaussianBlur(0.6))


def hazard(n=512):
    img = Image.new("RGB", (n, n), (24, 24, 26))
    d = ImageDraw.Draw(img)
    stripe = n // 4
    for i in range(-4, 8):
        x0 = i * stripe * 2
        d.polygon([(x0, n), (x0 + stripe, n), (x0 + stripe + n, 0), (x0 + n, 0)], fill=(232, 178, 30))
    arr = np.asarray(img, dtype=float)
    wear = tile_noise(n, 5, 4)
    chips = (wear > 0.62)[..., None]
    arr = np.where(chips, arr * 0.35 + np.array([60, 60, 64]) * 0.65, arr)   # worn through to dark metal
    arr *= (0.8 + tile_noise(n, 4, 3) * 0.3)[..., None]
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.5))


def crowd(src, box, name, width=2048, height=512):
    """Crops the crowd from an arena picture and stretches it into a wide strip for the stands."""
    im = Image.open(os.path.join(ARENAS, src)).convert("RGB").crop(box)
    im = im.resize((width, height), Image.LANCZOS)
    im.save(os.path.join(OUT, f"Crowd_{name}.png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    floor_steel().save(os.path.join(OUT, "T_FloorSteel.png"))
    hazard().save(os.path.join(OUT, "T_Hazard.png"))
    crowd("freight-night-1920x1080.png", (440, 0, 1480, 160), "ScrapYard")
    crowd("foundry-1920x1080.png", (900, 70, 1920, 230), "FurnacePit")
    crowd("championship-cage-1920x1080.png", (0, 40, 1920, 280), "Cage")
    print("wrote", OUT)


if __name__ == "__main__":
    main()
