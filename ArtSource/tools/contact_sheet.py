"""
Composes turnaround renders into one review sheet (pipeline step 5: owner review).

  python ArtSource/tools/contact_sheet.py ArtSource/out/Bolt RB_Brawler_Bolt "Brawler / Common / wheels"
"""
import os
import sys
from PIL import Image, ImageDraw

VIEWS = ["hero", "front", "side", "rear", "top"]


def make_sheet(folder, prefix, subtitle=""):
    images = {v: Image.open(os.path.join(folder, f"{prefix}_{v}.png")).convert("RGB") for v in VIEWS}
    hero_size, thumb, pad, header = 900, 216, 12, 60
    width = pad + hero_size + pad + thumb + 150
    height = header + hero_size + pad
    sheet = Image.new("RGB", (width, height), (24, 25, 29))
    draw = ImageDraw.Draw(sheet)
    draw.text((pad, 14), prefix, fill=(240, 180, 40))
    draw.text((pad, 34), subtitle, fill=(190, 192, 198))

    sheet.paste(images["hero"].resize((hero_size, hero_size)), (pad, header))
    x = pad + hero_size + pad
    for i, view in enumerate(VIEWS[1:]):
        y = header + i * (thumb + pad)
        sheet.paste(images[view].resize((thumb, thumb)), (x, y))
        draw.text((x + thumb + 10, y + 8), view, fill=(200, 200, 205))

    out = os.path.join(folder, f"{prefix}_sheet.png")
    sheet.save(out)
    return out


if __name__ == "__main__":
    print(make_sheet(sys.argv[1], sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else ""))
