"""Makes the robots' pictures from the game's own robots.

    IronClash.exe -autoplay -matches 0 -portraits -shotdir <folder>
    python ArtSource/tools/make_robot_pictures.py <folder>

The game photographs all eight robots in red and blue on a clear background (PortraitShots.cs). This trims each picture and
saves it at the sizes and margins of the owner's own pictures, which these stand in for:
  Resources/UI/Select_<robot>_<colour>.png          768 px, menus
  Resources/HUD/Pack/Portrait_<robot>_<colour>.png  384 px, battle HUD
"""
import os
import sys

from PIL import Image

RES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "IronClash", "Assets", "_Game", "Resources")
ROBOTS = ("bolt", "riveter", "anvil", "bulwark", "dart", "roborage", "ironcrusher", "yarddog")
KINDS = ((os.path.join("UI", "Select_"), 768, 48), (os.path.join("HUD", "Pack", "Portrait_"), 384, 10))


def main():
    folder = sys.argv[1]
    for robot in ROBOTS:
        for colour in ("red", "blue"):
            shot = Image.open(os.path.join(folder, f"robot_{robot}_{colour}.png")).convert("RGBA")
            box = shot.getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox()
            if box is None or box[0] == 0 or box[1] == 0 or box[2] == shot.width or box[3] == shot.height:
                sys.exit(f"{robot} {colour}: the robot is missing or cut off {box}")
            cut = shot.crop(box).convert("RGBa")  # premultiplied, so the clear pixels do not darken the edges
            for path, size, margin in KINDS:
                k = (size - 2 * margin) / max(cut.size)
                small = cut.resize((round(cut.width * k), round(cut.height * k)), Image.LANCZOS).convert("RGBA")
                out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
                out.paste(small, ((size - small.width) // 2, (size - small.height) // 2))
                out.save(os.path.join(RES, f"{path}{robot}_{colour}.png"), optimize=True)
            print(robot, colour, "box", box, "scale %.2f" % (672 / max(cut.size)))


if __name__ == "__main__":
    main()
