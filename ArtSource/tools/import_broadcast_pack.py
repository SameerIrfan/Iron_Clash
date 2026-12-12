"""
Imports the owner's broadcast art pack (ArtSource/OwnerArtPacks/Iron-Clash-Broadcast-Art-Pack) into the Unity project.

  python ArtSource/tools/import_broadcast_pack.py

Copies the battle HUD frames, the health fill and the robot portraits into Assets/_Game/Resources/HUD/Pack,
and measures each frame so the game can place live text and health exactly inside the frame's dark fields:
  - portrait socket (the transparent octagon), name field and health field of each player frame
  - timer field and round field of the timer frame
It writes layout.json (pixel rectangles in each PNG, origin top-left) plus three generated sprites per frame:
  socket backdrop (dark octagon behind the portrait), health mask (exact field shape for clipping the fill).
Our own robot renders (ArtSource/out/Portraits) are copied too, as fallbacks for robots the pack has no portrait of.
"""
import json
import os
import shutil

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PACK = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "Iron-Clash-Broadcast-Art-Pack", "Iron Clash Broadcast", "in-game", "broadcast-hud")
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "HUD", "Pack")
OWN = os.path.join(ROOT, "ArtSource", "out", "Portraits")

# Seed points inside each region, in the red frame's pixels (the blue frame is its mirror image).
RED_SEEDS = {"socket": (137, 108), "name": (400, 120), "health": (850, 122)}
TIMER_SEEDS = {"timer": (320, 95), "round": (320, 178)}


def region(img, seed, want_hole):
    """Flood-fills from seed over dark pixels (or transparent pixels for the socket) and returns a mask
    made solid row by row, so texture and screws inside a field do not leave gaps."""
    a = np.array(img.convert("RGBA")).astype(int)
    alpha, lum = a[..., 3], a[..., :3].max(-1)
    passable = alpha < 60 if want_hole else (alpha > 200) & (lum < 30)
    m = Image.fromarray((passable * 255).astype(np.uint8), "L").copy()  # writable copy for floodfill
    ImageDraw.floodfill(m, seed, 128)
    r = np.array(m) == 128
    solid = np.zeros_like(r)
    for y in range(r.shape[0]):
        xs = np.where(r[y])[0]
        if len(xs) > 4:
            solid[y, xs.min():xs.max() + 1] = True
    ys, xs = np.where(solid)
    if len(ys) < 200:
        raise SystemExit(f"region at {seed} not found ({len(ys)} px): the art changed, update the seeds")
    return solid, [int(xs.min()), int(ys.min()), int(xs.max() + 1 - xs.min()), int(ys.max() + 1 - ys.min())]


def save_mask(solid, rect, path, rgba):
    x, y, w, h = rect
    crop = solid[y:y + h, x:x + w]
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    im.paste(Image.new("RGBA", (w, h), rgba), (0, 0), Image.fromarray((crop * 255).astype(np.uint8), "L"))
    im.save(path)


def main():
    os.makedirs(OUT, exist_ok=True)
    layout = {}
    for side, fname in (("red", "hud-player-red.png"), ("blue", "hud-player-blue.png")):
        src = os.path.join(PACK, fname)
        shutil.copy2(src, os.path.join(OUT, f"Frame_{side}.png"))
        img = Image.open(src)
        W, H = img.size
        entry = {"size": [W, H]}
        for key, (sx, sy) in RED_SEEDS.items():
            seed = (sx, sy) if side == "red" else (W - 1 - sx, min(sy, H - 1))
            solid, rect = region(img, seed, want_hole=(key == "socket"))
            entry[key] = rect
            if key == "socket":
                # dark studio backdrop that shows through the octagon behind the robot
                save_mask(solid, rect, os.path.join(OUT, f"Socket_{side}.png"), (16, 17, 21, 255))
            if key == "health":
                save_mask(solid, rect, os.path.join(OUT, f"HealthMask_{side}.png"), (255, 255, 255, 255))
        layout[side] = entry

    # The two frames are mirror images. Where a fill leaked through a gap in one frame's bevel (its rectangle is
    # much larger), use the mirror of the other frame's rectangle instead.
    for key in ("name", "health"):
        r, b = layout["red"][key], layout["blue"][key]
        W = layout["red"]["size"][0]
        if r[2] * r[3] > 1.2 * b[2] * b[3]:
            layout["red"][key] = [W - b[0] - b[2], b[1], b[2], b[3]]
        elif b[2] * b[3] > 1.2 * r[2] * r[3]:
            layout["blue"][key] = [W - r[0] - r[2], r[1], r[2], r[3]]

    src = os.path.join(PACK, "hud-timer-round.png")
    shutil.copy2(src, os.path.join(OUT, "TimerFrame.png"))
    img = Image.open(src)
    layout["timer"] = {"size": list(img.size)}
    for key, seed in TIMER_SEEDS.items():
        layout["timer"][key] = region(img, seed, want_hole=False)[1]

    fill = Image.open(os.path.join(PACK, "hud-health-fill.png")).convert("RGBA")
    fill.save(os.path.join(OUT, "HealthFill_red.png"))
    fill.transpose(Image.FLIP_LEFT_RIGHT).save(os.path.join(OUT, "HealthFill_blue.png"))

    # Portraits come from the expansion pack (import_expansion_pack.py: every robot in both corner colours).
    # Our own renders stay as fallbacks for any robot without one.
    if os.path.isdir(OWN):
        for f in os.listdir(OWN):
            if f.endswith(".png"):
                # crop to the robot (found by brightness against the dark studio), square with a small margin
                im = Image.open(os.path.join(OWN, f)).convert("RGBA")
                bb = im.convert("L").point(lambda v: 255 if v > 34 else 0).getbbox() or (0, 0, im.width, im.height)
                cx, cy = (bb[0] + bb[2]) / 2, (bb[1] + bb[3]) / 2
                half = max(bb[2] - bb[0], bb[3] - bb[1]) * 0.5 * 1.04
                box = [int(cx - half), int(cy - half), int(cx + half), int(cy + half)]
                im.crop(box).resize((384, 384), Image.LANCZOS).save(os.path.join(OUT, f"Render_{f}"))

    with open(os.path.join(OUT, "layout.json"), "w", encoding="utf-8") as fh:
        json.dump(layout, fh, indent=1)
    print(json.dumps(layout))


if __name__ == "__main__":
    main()
