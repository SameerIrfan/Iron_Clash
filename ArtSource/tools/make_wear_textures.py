"""
Wear masks for the robot shader (IronClash/Robot), one tileable 512 px RGBA texture (1 tile = 1 m on the model):

  python ArtSource/tools/make_wear_textures.py

  R  chips      equalised noise: the shader chips paint where R > 1 - coverage, so coverage grows evenly with wear
  G  scratches  thin bright lines in every direction
  B  grime      broad soft blotches (darkens, more towards the bottom of the model)
  A  scorch     equalised blotchy noise: burnt patches spread as damage rises

Writes IronClash/Assets/_Game/Resources/Textures/T_Wear.png (imported linear, not sRGB) and a preview to
ArtSource/out/Wear/wear_preview.png.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from make_arena_textures import tile_noise  # noqa: E402  (same tileable value noise as the arena floor)

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Textures")
PREVIEW = os.path.join(ROOT, "ArtSource", "out", "Wear")
rng = np.random.default_rng(2611)
N = 512


def equalise(a):
    """Rank-normalise to a uniform 0..1 spread, so a threshold maps straight to a coverage fraction."""
    flat = a.ravel()
    ranks = np.empty_like(flat)
    ranks[np.argsort(flat)] = np.linspace(0, 1, flat.size)
    return ranks.reshape(a.shape)


def chips():
    # fine blotches broken up by a coarser field, so chips cluster like real wear
    fine = tile_noise(N, 4, 32)
    coarse = tile_noise(N, 3, 4)
    return equalise(fine * 0.65 + coarse * 0.35)


def scratches():
    img = Image.new("L", (N, N), 0)
    d = ImageDraw.Draw(img)
    for _ in range(260):
        x, y = rng.uniform(0, N, 2)
        ang = rng.uniform(0, np.pi)
        length = rng.uniform(10, 70)
        dx, dy = np.cos(ang) * length, np.sin(ang) * length
        v = int(rng.uniform(90, 255))
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                d.line([(x + ox, y + oy), (x + dx + ox, y + dy + oy)], fill=v, width=1)
    return np.asarray(img.filter(ImageFilter.GaussianBlur(0.4)), dtype=float) / 255


def grime():
    g = tile_noise(N, 4, 3)
    return np.clip((g - 0.35) / 0.4, 0, 1)


def scorch():
    return equalise(tile_noise(N, 5, 5))


def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(PREVIEW, exist_ok=True)
    rgba = np.stack([chips(), scratches(), grime(), scorch()], axis=-1)
    img = Image.fromarray(np.clip(rgba * 255, 0, 255).astype(np.uint8), "RGBA")
    img.save(os.path.join(OUT, "T_Wear.png"))
    # preview: the four channels side by side, plus a 2 x 2 tiling check of the chips
    sheet = Image.new("L", (N * 5, N))
    for i in range(4):
        sheet.paste(Image.fromarray((rgba[..., i] * 255).astype(np.uint8)), (i * N, 0))
    tiled = Image.new("L", (N * 2, N * 2))
    for i in range(2):
        for j in range(2):
            tiled.paste(Image.fromarray((rgba[..., 0] * 255).astype(np.uint8)), (i * N, j * N))
    sheet.paste(tiled.resize((N, N)), (4 * N, 0))
    sheet.save(os.path.join(PREVIEW, "wear_preview.png"))
    print("wrote", os.path.join(OUT, "T_Wear.png"))


if __name__ == "__main__":
    main()
