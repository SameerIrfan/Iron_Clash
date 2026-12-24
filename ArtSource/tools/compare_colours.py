"""
Measures how close the robots' colours in the game are to the owner's own renders (OwnerArtPacks/Robots/models/<Name>/).

  IronClash.exe -autoplay -matches 0 -coloursheet garage -shotdir <folder>     (or an arena's id: scrap_yard, furnace_pit, ...)
  python ArtSource/tools/compare_colours.py <folder> garage [sheet.png]

For paint, yellow stripes and the greys (steel, black, tyres) it prints the average sRGB colour and the dark, middle and light
brightness (10th, 50th, 90th percentile) of the owner's and the game's; the sheet puts them side by side.
"""
import colorsys
import os
import sys

from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODELS = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "Robots", "models")
ORDER = ["Bolt", "Riveter", "Anvil", "Bulwark", "Dart", "Roborage", "Ironcrusher", "Yarddog"]  # as GameData.Robots


def kind(r, g, b):
    h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
    if v < 0.02:
        return None
    if s < 0.35:
        return "grey"
    if h < 0.035 or h > 0.94:
        return "red"
    if 0.57 < h < 0.69:
        return "blue"
    if 0.07 < h < 0.14 and s > 0.45 and v > 0.3:
        return "stripe"
    return None


def stats(pixels):
    out = {}
    for p in pixels:
        k = kind(*p)
        if k:
            out.setdefault(k, []).append(p)
    return out


def line(ps):
    n = len(ps)
    mean = [sum(p[i] for p in ps) / n for i in range(3)]
    lum = sorted(0.2126 * p[0] + 0.7152 * p[1] + 0.0722 * p[2] for p in ps)
    return "%3d %3d %3d  | %3d %3d %3d" % (*mean, lum[n // 10], lum[n // 2], lum[n * 9 // 10])


def main():
    folder, place = sys.argv[1], sys.argv[2]
    sheet = Image.new("RGB", (4 * 480, 4 * 270), (23, 27, 35)) if len(sys.argv) > 3 else None
    for c, colour in enumerate(("Red", "Blue")):
        game = Image.open(os.path.join(folder, f"colours_{place}_{colour.lower()}.png")).convert("RGB")
        ours, theirs = {}, {}
        for i, name in enumerate(ORDER):
            cell = game.crop((i % 4 * 480, 75 + i // 4 * 510, i % 4 * 480 + 480, 75 + i // 4 * 510 + 440))
            back = cell.getpixel((2, 2))
            px = [p for p in cell.resize((240, 220)).get_flattened_data() if place != "garage" or max(abs(a - b) for a, b in zip(p, back)) > 7]
            for k, v in stats(px).items():
                ours.setdefault(k, []).extend(v)
            owner = Image.open(os.path.join(MODELS, name, f"{name}_{colour}.png")).convert("RGBA")
            for k, v in stats([p[:3] for p in owner.resize((256, 256)).get_flattened_data() if p[3] > 250]).items():
                theirs.setdefault(k, []).extend(v)
            if sheet and i < 8 and c == i % 2:
                at = (i // 2 % 2 * 960, 0)
                row = i // 4 * 2 + i // 2 % 2
                x, y = i % 2 * 960, row * 270
                o = owner.crop(owner.getbbox()); o.thumbnail((400, 262))
                sheet.paste(o, (x + 240 - o.width // 2, y + 135 - o.height // 2), o)
                g = cell.copy(); g.thumbnail((480, 266))
                sheet.paste(g, (x + 480 + (480 - g.width) // 2, y + 2))
        for k in (colour.lower(), "stripe", "grey"):
            print(f"{colour:5}{k:7} owner {line(theirs[k])}   game {line(ours[k])}")
    if sheet:
        sheet.save(sys.argv[3])


main()
