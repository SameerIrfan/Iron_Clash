"""
The robots' surface textures (the owner's Editable_Robots maps, extracted by ArtSource/blender/extract_owner_maps.py) as
one sheet the game imports as a texture array (ArtImporter.cs), and the shared normal map.

Slices, in the order ArtImporter.Swatches gives each zone: 0 Black, 1 Edge, 2 Enamel (paint), 3 Iron, 4 Rim, 5 Stripe,
6 Tire, 7 plain. The paint slice is grey: the game multiplies it by the robot's paint (corner colour or the player's
own), keeping the owner's grain and chips. It comes from the red enamel's red channel, so a chip stays darker than paint.

  python ArtSource/tools/make_swatches.py
"""
import os

from PIL import Image, ImageStat

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MAPS = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "EditableRobots", "maps")
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Textures")
TILE = 1024
ORDER = ["Black", "Edge", "Enamel", "Iron", "Rim", "Stripe", "Tire", None]


def paint_slice(img):
    r = img.getchannel("R")
    mean = ImageStat.Stat(r).mean[0]
    grey = r.point(lambda v: max(0, min(255, int(v / mean * 0.9 * 255))))
    return Image.merge("RGB", (grey, grey, grey))


def main():
    sheet = Image.new("RGB", (TILE * 4, TILE * 2), (255, 255, 255))
    for i, name in enumerate(ORDER):
        if name is None:
            tile = Image.new("RGB", (TILE, TILE), (230, 230, 230))
        else:
            tile = Image.open(os.path.join(MAPS, name + ".jpg")).convert("RGB").resize((TILE, TILE), Image.LANCZOS)
            if name == "Enamel":
                tile = paint_slice(tile)
        sheet.paste(tile, ((i % 4) * TILE, (i // 4) * TILE))
    os.makedirs(OUT, exist_ok=True)
    sheet.save(os.path.join(OUT, "T_Swatches.jpg"), quality=94)
    normal = Image.open(os.path.join(MAPS, "Normal.jpg")).convert("RGB").resize((TILE, TILE), Image.LANCZOS)
    normal.save(os.path.join(OUT, "T_SwatchNormal.png"))
    print("T_Swatches.jpg, T_SwatchNormal.png")


main()
