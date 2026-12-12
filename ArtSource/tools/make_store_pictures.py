"""
Google Play store pictures, written to Docs/store/:

  python ArtSource/tools/make_store_pictures.py <folder with the captures>

- icon-512.png and feature-1024x500.png are the owner's pictures from the broadcast art pack, unchanged.
- screenshot-1..6.png are real captures of the release build (1920 x 1080, -autoplay -touchui -quality 2) under a short
  caption. The list below says which capture is which; see README, "Store pictures", for taking them.
"""
import os
import shutil
import sys

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PACK = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "Iron-Clash-Broadcast-Art-Pack", "Iron Clash Broadcast", "google-play")
FONT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Fonts", "Roboto-Bold.ttf")
OUT = os.path.join(ROOT, "Docs", "store")

W, H, BAND = 1920, 1080, 132
HAZARD = (255, 190, 30)
SHOTS = [
    ("fight/m2_e_004.png", "FIGHT ROBOT AGAINST ROBOT"),
    ("fight/m1_e_014.png", "USE THE ARENA AGAINST THEM"),
    ("finish/m2_3_finalblow.png", "TIME THE FINAL BLOW"),
    ("finish/m2_finish_09.png", "WRECK THEM"),
    ("menus/screen_paint2.png", "PAINT IT YOUR WAY"),
    ("menus/screen_inventory.png", "COLLECT ALL EIGHT ROBOTS"),
]


def compose(capture, caption):
    shot = Image.open(capture).convert("RGB")
    assert shot.size == (W, H), f"{capture} is {shot.size}"
    page = ImageEnhance.Brightness(shot.filter(ImageFilter.GaussianBlur(40))).enhance(0.3)
    d = ImageDraw.Draw(page)
    for x in range(-40, W + 40, 64):  # hazard strip under the caption
        d.polygon([(x, BAND), (x + 32, BAND), (x + 20, BAND + 12), (x - 12, BAND + 12)], fill=HAZARD)
    font = ImageFont.truetype(FONT, 76)
    d.text((W / 2, BAND / 2), caption, font=font, fill=(255, 255, 255), anchor="mm")
    h = H - BAND - 12 - 24
    w = h * W // H
    x, y = (W - w) // 2, BAND + 24
    d.rectangle([x - 4, y - 4, x + w + 3, y + h + 3], fill=(20, 22, 26))
    page.paste(shot.resize((w, h), Image.LANCZOS), (x, y))
    return page


def main():
    captures = sys.argv[1]
    os.makedirs(OUT, exist_ok=True)
    for src, name, size, mode in [("iron-clash-broadcast-app-icon-512.png", "icon-512.png", (512, 512), "RGBA"),
                                  ("iron-clash-broadcast-feature-1024x500.png", "feature-1024x500.png", (1024, 500), "RGB")]:
        im = Image.open(os.path.join(PACK, src))
        assert (im.size, im.mode) == (size, mode), (src, im.size, im.mode)
        shutil.copyfile(os.path.join(PACK, src), os.path.join(OUT, name))
    for i, (capture, caption) in enumerate(SHOTS, 1):
        compose(os.path.join(captures, capture), caption).save(os.path.join(OUT, f"screenshot-{i}.png"), optimize=True)
    for f in sorted(os.listdir(OUT)):
        if f.endswith(".png"):
            path = os.path.join(OUT, f)
            size = os.path.getsize(path)
            limit = 1024 * 1024 if f.startswith("icon") else 15 * 1024 * 1024 if f.startswith("feature") else 8 * 1024 * 1024
            assert size <= limit, f"{f} is {size / 1e6:.1f} MB"
            print(f, Image.open(path).size, f"{size / 1e6:.2f} MB")


if __name__ == "__main__":
    main()
