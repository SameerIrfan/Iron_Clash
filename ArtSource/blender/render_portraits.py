"""
HUD portraits: each robot rendered large on a dark background in both corner colours, front three-quarter
view from slightly above, as in the owner's concept HUD.

  blender -b --factory-startup -P ArtSource/blender/render_portraits.py -- --out <repo root>
Writes ArtSource/out/Portraits/<RobotName>_<red|blue>.png (512 x 512).

Robots without their own model yet use the closest model of their archetype until it exists:
Riveter -> Bolt, Bulwark -> Anvil, Dart -> RoboRage.
"""
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
import parts as P  # noqa: E402
import style_reference as SR  # noqa: E402  (materials, lights, render setup)
import build_robot_bolt, build_robot_anvil, build_robot_roborage, build_robot_ironcrusher  # noqa: E402,E401

ROBOTS = [
    ("Bolt", build_robot_bolt.build, 1.3),
    ("Riveter", build_robot_bolt.build, 1.3),
    ("Anvil", build_robot_anvil.build, 1.65),
    ("Bulwark", build_robot_anvil.build, 1.65),
    ("Dart", build_robot_roborage.build, 1.3),
    ("RoboRage", build_robot_roborage.build, 1.3),
    ("IronCrusher", build_robot_ironcrusher.build, 1.25),
]
COLOURS = {"red": SR.RED, "blue": SR.BLUE}


def stage():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for backend in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            break
        except Exception:
            continue
    for d in prefs.devices:
        d.use = d.type != "CPU"
    scene.cycles.device = "GPU"
    scene.cycles.samples = 64
    scene.cycles.use_denoising = True
    scene.render.resolution_x = scene.render.resolution_y = 512
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Punchy"
    world = bpy.data.worlds.new("_W")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.035, 0.037, 0.045, 1)
    floor_m, nt, b = SR.new_mat("_PFloor")
    b.inputs["Base Color"].default_value = (0.018, 0.018, 0.02, 1)
    b.inputs["Roughness"].default_value = 0.5
    SR.plane((0, 0, 0), (30, 30), floor_m, "_PFloorPlane")
    key = SR.light("_PKey", "AREA", (3.5, -4.0, 4.5), 900, (1.0, 0.97, 0.92))
    key.data.size = 3
    key.rotation_euler = (Vector((0, 0, 0.3)) - key.location).to_track_quat("-Z", "Y").to_euler()
    rim = SR.light("_PRim", "AREA", (-3.0, 3.5, 2.5), 700, (0.8, 0.85, 1.0))
    rim.data.size = 3
    rim.rotation_euler = (Vector((0, 0, 0.3)) - rim.location).to_track_quat("-Z", "Y").to_euler()
    cam = bpy.data.objects.new("_PCam", bpy.data.cameras.new("_PCam"))
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    return cam


def main():
    out = os.path.join(SR.REPO, "ArtSource", "out", "Portraits")
    os.makedirs(out, exist_ok=True)
    for name, build, size in ROBOTS:
        for colour, rgb in COLOURS.items():
            P.clear_scene()
            cam = stage()
            root = build()
            SR.restyle_robot(root, rgb, None, colour)
            # Front three-quarter view from slightly above; robots face -Y
            look = Vector((0, -0.15, 0.32))
            cam.location = Vector((size * 1.25, -size * 2.7, size * 1.45))  # mostly front-on, from above, as in the concept
            cam.rotation_euler = (look - cam.location).to_track_quat("-Z", "Y").to_euler()
            cam.data.lens = 50
            bpy.context.scene.render.filepath = os.path.join(out, f"{name}_{colour}.png")
            bpy.ops.render.render(write_still=True)
            print("portrait", name, colour)


if __name__ == "__main__":
    main()
