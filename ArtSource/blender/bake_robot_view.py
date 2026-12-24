"""
Copies the owner's Blender view (AgX with its look, as set in his robot files) into a small table for the robot shader, so the
robots' colours come out in the game as they do in his renders. Every other thing in the game keeps its own colours.

The table is STEPS^3 display colours (sRGB bytes, red fastest, then green, then blue) for linear colours spaced evenly in
log2 from LOW to HIGH; Robot.shader (StudioView) and GameBootstrap.cs have the same numbers.

  & "D:\\Blender\\blender.exe" -b --factory-startup --disable-autoexec -P ArtSource/blender/bake_robot_view.py
"""
import os
import tempfile

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OWNER = os.path.join(ROOT, "ArtSource", "OwnerArtPacks", "Robots", "models", "Bolt", "Bolt_Red.blend")
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Textures", "RobotView.bytes")
STEPS, LOW, HIGH = 32, -8.0, 5.0

bpy.ops.wm.open_mainfile(filepath=OWNER, load_ui=False, use_scripts=False)
scene = bpy.context.scene
view = scene.view_settings
print("The owner's view:", view.view_transform, "|", view.look, "| exposure", view.exposure, "| gamma", view.gamma)

axis = 2.0 ** (LOW + (HIGH - LOW) * np.arange(STEPS) / (STEPS - 1))
px = np.ones((STEPS, STEPS, STEPS, 4), np.float32)  # blue, green, red
px[..., 0] = axis[None, None, :]
px[..., 1] = axis[None, :, None]
px[..., 2] = axis[:, None, None]
image = bpy.data.images.new("Table", STEPS * STEPS, STEPS, float_buffer=True)
image.colorspace_settings.name = "Linear Rec.709"
image.pixels.foreach_set(px.ravel())
image.update()

settings = scene.render.image_settings
settings.file_format, settings.color_depth, settings.color_mode = "PNG", "16", "RGB"
with tempfile.TemporaryDirectory() as folder:
    path = os.path.join(folder, "view.png")
    image.save_render(path, scene=scene)
    shown = bpy.data.images.load(path)
    shown.colorspace_settings.name = "Non-Color"
    out = np.empty(STEPS ** 3 * 4, np.float32)
    shown.pixels.foreach_get(out)
    bpy.data.images.remove(shown)
table = np.clip(out.reshape(-1, 4)[:, :3] * 255.0 + 0.5, 0, 255).astype(np.uint8)
with open(OUT, "wb") as f:
    f.write(table.tobytes())
print("Wrote", OUT, table.nbytes, "bytes")
