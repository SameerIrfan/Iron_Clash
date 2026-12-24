"""
The robots' surface textures (the owner's robot maps, extracted by ArtSource/blender/extract_owner_maps.py) as
one sheet the game imports as a texture array (ArtImporter.cs), and the shared normal map.

Slices (3 x 3), in the order ArtImporter.Swatches gives each zone: 0 Black, 1 Edge, 2 paint (grey), 3 Iron, 4 Rim,
5 Stripe, 6 Tire, 7 the owner's red enamel, 8 the owner's blue. The red and blue corners show the owner's own enamel as
it is (RobotView.SetBodyPaint), so they look as in his renders. Any other paint colour multiplies the grey slice, which
keeps the owner's grain and chips; it comes from the red enamel's red channel, so a chip stays darker than paint, and
it is a little darker than white so those colours sit near the owner's enamel instead of glowing.

  python ArtSource/tools/make_swatches.py
"""
import os

from PIL import Image, ImageStat

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MAPS = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "Robots", "maps")
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Textures")
TILE = 1024
COLUMNS = ROWS = 3
ORDER = ["Black", "Edge", "Paint", "Iron", "Rim", "Stripe", "Tire", "Enamel", "Blue"]
GREY = 0.8  # the paint slice's average brightness


def paint_slice(img):
    r = img.getchannel("R")
    mean = ImageStat.Stat(r).mean[0]
    grey = r.point(lambda v: max(0, min(255, int(v / mean * GREY * 255))))
    return Image.merge("RGB", (grey, grey, grey))


def main():
    sheet = Image.new("RGB", (TILE * COLUMNS, TILE * ROWS), (255, 255, 255))
    for i, name in enumerate(ORDER):
        source = "Enamel" if name == "Paint" else name
        tile = Image.open(os.path.join(MAPS, source + ".jpg")).convert("RGB").resize((TILE, TILE), Image.LANCZOS)
        if name == "Paint":
            tile = paint_slice(tile)
        sheet.paste(tile, ((i % COLUMNS) * TILE, (i // COLUMNS) * TILE))
    os.makedirs(OUT, exist_ok=True)
    sheet.save(os.path.join(OUT, "T_Swatches.jpg"), quality=94)
    normal = Image.open(os.path.join(MAPS, "Normal.jpg")).convert("RGB").resize((TILE, TILE), Image.LANCZOS)
    normal.save(os.path.join(OUT, "T_SwatchNormal.png"))
    print("T_Swatches.jpg, T_SwatchNormal.png")


main()
