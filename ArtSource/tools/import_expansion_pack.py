"""
Imports the owner's expansion art pack (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack) into the Unity project: the pieces the battle
uses now go into Assets/_Game/Resources/HUD/Pack (portraits, banners, bars, status icons, touch controls).

  python ArtSource/tools/import_expansion_pack.py

Run after import_broadcast_pack.py. The menu kit (stretchable panels and buttons, icons, currencies, rarity badges,
avatars, backgrounds) goes into Assets/_Game/Resources/UI, with each stretchable piece's fixed borders written to
UI/slices.txt for the Unity importer. Effects and model sheets stay in the pack folders until they are used.

The Final Blow track's coloured zones are repainted to the game's own timing windows (FinalBlowJudge.Rate:
Perfect within 0.04 of the centre, Excellent 0.10, Good 0.22), because the pack's notes say to bind the display
to the game's rules. The needle's travel (x 20 to 748) is kept.
"""
import os
import shutil

from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PACK = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "Iron-Clash-Expansion-Pack", "Iron Clash Expansion")
BROADCAST = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "Iron-Clash-Broadcast-Art-Pack", "Iron Clash Broadcast", "in-game")
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "HUD", "Pack")
UI = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "UI")

# Must match FinalBlowJudge.Rate (Core/Runtime/Combat/Simulation.cs)
PERFECT, EXCELLENT, GOOD = 0.04, 0.10, 0.22
NEEDLE_X = (20, 748)
ZONE = {"miss": (65, 76, 93), "good": (186, 106, 37), "excellent": (230, 175, 51), "perfect": (136, 213, 58)}
TICK, DARK = (229, 225, 215), (14, 21, 32)


def copy(src, name):
    shutil.copy2(os.path.join(PACK, src), os.path.join(OUT, name))


def repaint_track():
    im = Image.open(os.path.join(PACK, "battle", "bars", "final-blow-track.png")).convert("RGBA")
    px = im.load()
    probe_x = 100
    band = [y for y in range(im.height) if px[probe_x, y][:3] == ZONE["miss"]]
    y0, y1 = min(band), max(band)
    x0, x1 = NEEDLE_X
    # Old ticks sit just above and below the band; clear them, then paint zones and new ticks.
    for y in list(range(y0 - 10, y0)) + list(range(y1 + 1, y1 + 9)):
        for x in range(x0 - 2, x1 + 3):
            if min(px[x, y][:3]) > 90:  # whitish tick pixels, including their antialiased edges
                px[x, y] = DARK + (255,)
    for x in range(x0, x1 + 1):
        off = abs((x - x0) / (x1 - x0) - 0.5)
        zone = "perfect" if off <= PERFECT else "excellent" if off <= EXCELLENT else "good" if off <= GOOD else "miss"
        for y in range(y0, y1 + 1):
            px[x, y] = ZONE[zone] + (255,)
    for edge in (-GOOD, -EXCELLENT, -PERFECT, PERFECT, EXCELLENT, GOOD):
        x = round(x0 + (0.5 + edge) * (x1 - x0))
        for y in list(range(y0 - 9, y0)) + list(range(y1 + 1, y1 + 6)):
            px[x, y] = TICK + (255,)
    im.save(os.path.join(OUT, "FinalBlowTrack.png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    robots = os.path.join(PACK, "robots")
    for folder in os.listdir(robots):
        name = folder.replace("-", "")
        for colour in ("red", "blue"):
            copy(os.path.join("robots", folder, f"{folder}-{colour}-portrait-384.png"), f"Portrait_{name}_{colour}.png")
    # The expansion supersedes the broadcast pack's single-colour portraits
    for f in os.listdir(OUT):
        if f.startswith("Portrait_") and f.endswith(".png") and f.count("_") == 1:
            os.remove(os.path.join(OUT, f))
            meta = os.path.join(OUT, f + ".meta")
            if os.path.exists(meta):
                os.remove(meta)

    for f in os.listdir(os.path.join(PACK, "battle", "banners")):
        copy(os.path.join("battle", "banners", f), "Banner_" + f)
    for f in os.listdir(os.path.join(PACK, "battle", "status")):
        copy(os.path.join("battle", "status", f), "Status_" + f)
    copy(os.path.join("battle", "bars", "energy-frame.png"), "EnergyFrame.png")
    copy(os.path.join("battle", "bars", "energy-fill.png"), "EnergyFill.png")
    copy(os.path.join("battle", "bars", "final-blow-needle.png"), "FinalBlowNeedle.png")
    repaint_track()
    for f in ("attack", "secondary", "final-blow", "joystick-base", "joystick-knob"):
        copy(os.path.join("touch-controls", f + ".png"), "Control_" + f + ".png")
    shutil.copy2(os.path.join(BROADCAST, "hud-controls", "boost.png"), os.path.join(OUT, "Control_boost.png"))
    import_menu_kit()
    print("imported into", OUT, "and", UI)


def import_menu_kit():
    """Menu kit: stretchable pieces with their fixed borders, icons, currencies, rarity badges, avatars, backgrounds."""
    import json
    os.makedirs(UI, exist_ok=True)
    nine = os.path.join(PACK, "menus", "nine-slice")
    spec = json.load(open(os.path.join(nine, "nine-slice.json"), encoding="utf-8"))
    lines = ["# sprite left bottom right top (pixels), read by ArtImporter for Unity's sprite borders"]
    for fname, info in spec.items():
        name = "Slice_" + os.path.splitext(fname)[0]
        shutil.copy2(os.path.join(nine, fname), os.path.join(UI, name + ".png"))
        b = info["fixed_insets_px"]
        lines.append(f"{name} {b['left']} {b['bottom']} {b['right']} {b['top']}")
    lines.append("Slice_callout 100 32 100 32")  # drawn by make_callout_plate.py, not part of the pack
    open(os.path.join(UI, "slices.txt"), "w", encoding="utf-8").write("\n".join(lines) + "\n")

    def folder(src, prefix):
        d = os.path.join(PACK, *src.split("/"))
        for f in os.listdir(d):
            if f.endswith(".png"):
                shutil.copy2(os.path.join(d, f), os.path.join(UI, prefix + f))

    folder("menus/icons", "Icon_")
    # Supplemental art: optional until the generated pack has been installed.
    for source, prefix in (("rivals", "Rival_"), ("challenges", "Challenge_"),
                           ("battle/traits", "Trait_"), ("achievements", "Achievement_")):
        if os.path.isdir(os.path.join(PACK, source)):
            folder(source, prefix)
    for shield in ("front-shield", "wrap-armour"):
        source = os.path.join(PACK, "shields", shield, shield + "-inventory-768.png")
        if os.path.isfile(source):
            shutil.copy2(source, os.path.join(UI, "AddOn_" + shield.replace("-", "") + ".png"))

    folder("economy/currencies", "Currency_")
    folder("economy/rarity", "Rarity_")
    folder("menus/avatars", "Avatar_")
    for f in os.listdir(os.path.join(PACK, "menus", "backgrounds")):
        if f.endswith(".png"):
            shutil.copy2(os.path.join(PACK, "menus", "backgrounds", f), os.path.join(UI, "Bg_" + f.split("-")[0] + ".png"))
    shutil.copy2(os.path.join(BROADCAST, "menus", "championship-garage-1920x1080.png"), os.path.join(UI, "Bg_garage.png"))
    for f in ("pause", "trophy", "wrench"):
        shutil.copy2(os.path.join(BROADCAST, "hud-controls", f + ".png"), os.path.join(UI, "Icon_" + f + ".png"))
    shutil.copy2(os.path.join(BROADCAST, "decals", "iron-clash-crown-graffiti.png"), os.path.join(UI, "Logo.png"))

    # Robot selection pictures (garage, practice setup, versus intro) and add-on weapon pictures (garage)
    robots = os.path.join(PACK, "robots")
    for folder_name in os.listdir(robots):
        for colour in ("red", "blue"):
            src = os.path.join(robots, folder_name, f"{folder_name}-{colour}-selection-768.png")
            shutil.copy2(src, os.path.join(UI, f"Select_{folder_name.replace('-', '')}_{colour}.png"))
    weapons = os.path.join(PACK, "weapons")
    for folder_name in os.listdir(weapons):
        src = os.path.join(weapons, folder_name, f"{folder_name}-inventory-768.png")
        shutil.copy2(src, os.path.join(UI, f"AddOn_{folder_name.replace('-', '')}.png"))


if __name__ == "__main__":
    main()
