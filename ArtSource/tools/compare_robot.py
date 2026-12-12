"""
Side-by-side review of a built robot against the owner's roster art:
top row the art (selection picture, front, side, top), bottom row our renders from the same angles.

  python ArtSource/tools/compare_robot.py <art folder name> <render folder> <asset name> [out.png]
  e.g. python ArtSource/tools/compare_robot.py bolt Bolt RB_Brawler_Bolt
"""
import os
import sys

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "Iron-Clash-Expansion-Pack", "Iron Clash Expansion", "robots")


def main():
    art, folder, asset = sys.argv[1], sys.argv[2], sys.argv[3]
    out = sys.argv[4] if len(sys.argv) > 4 else os.path.join(ROOT, "ArtSource", "out", folder, asset + "_compare.png")
    c = 360
    sheet = Image.new("RGB", (c * 4, c * 2 + 30), (30, 32, 36))
    d = ImageDraw.Draw(sheet)
    art_views = [f"{art}-red-selection-768.png", f"{art}-front-768.png", f"{art}-side-768.png", f"{art}-top-768.png"]
    ours = ["hero", "front", "side", "top"]
    for i, (a, o) in enumerate(zip(art_views, ours)):
        im = Image.open(os.path.join(ART, art, a)).convert("RGBA")
        bg = Image.new("RGBA", im.size, (60, 62, 68, 255))
        bg.alpha_composite(im)
        bg.thumbnail((c, c))
        sheet.paste(bg.convert("RGB"), (i * c, 0))
        r = Image.open(os.path.join(ROOT, "ArtSource", "out", folder, f"{asset}_{o}.png")).convert("RGB")
        r.thumbnail((c, c))
        sheet.paste(r, (i * c, c + 30))
    d.text((8, c + 8), "above: owner's art   below: our model (team colour shown as the preview orange)", fill=(220, 220, 225))
    sheet.save(out)
    print(out)


if __name__ == "__main__":
    main()
