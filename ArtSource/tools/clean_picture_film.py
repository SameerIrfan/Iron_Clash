"""
Takes the nearly invisible film off pictures that were cut out of a background: on a plain card it shows as a faint square.

  python ArtSource/tools/clean_picture_film.py

Alpha below LOW becomes clear, and rises back to what it was at HIGH, so soft edges and glows stay smooth. Works on the
game's copies in Resources/UI only (running it again changes nothing that matters); the owner's originals are not touched.
Run it again after import_expansion_pack.py, which copies the add-on pictures afresh.
"""
import os

from PIL import Image

UI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "IronClash", "Assets", "_Game", "Resources", "UI")
PICTURES = {  # name: (LOW, HIGH)
    "AddOn_sledgehammer": (32, 110), "AddOn_spinningblade": (28, 80), "AddOn_electricshocker": (28, 80), "AddOn_flamethrower": (28, 80),
    "AddOn_chainsaw": (28, 80), "AddOn_frontshield": (28, 80), "AddOn_wraparmour": (28, 80),
    "Avatar_avatar-frame": (28, 80), "Icon_lock": (32, 90), "Trial_dodge": (48, 140),
}

for name, (low, high) in PICTURES.items():
    path = os.path.join(UI, name + ".png")
    im = Image.open(path).convert("RGBA")
    if sum(im.getchannel("A").histogram()[1:low]) == 0:
        print(f"{name}: already clean")
        continue
    ramp = [0 if v <= low else v if v >= high else round((v - low) / (high - low) * high) for v in range(256)]
    im.putalpha(im.getchannel("A").point(ramp))
    im.save(path)
    print(f"{name}: cleaned")
