"""
The Championship Cage's crowd picture, cut from the owner's arena picture (the other venues' crowds are the owner's own).
tile_noise is shared with make_wear_textures.py.

  python ArtSource/tools/make_arena_textures.py

Writes IronClash/Assets/_Game/Resources/Venues/Textures/Crowd_Cage.png
"""
import os

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Venues", "Textures")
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


def crowd(src, box, name, width=2048, height=512):
    """Crops the crowd from an arena picture and stretches it into a wide strip for the stands."""
    im = Image.open(os.path.join(ARENAS, src)).convert("RGB").crop(box)
    im = im.resize((width, height), Image.LANCZOS)
    im.save(os.path.join(OUT, f"Crowd_{name}.png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    crowd("championship-cage-1920x1080.png", (0, 40, 1920, 280), "Cage")
    print("wrote", OUT)


if __name__ == "__main__":
    main()
