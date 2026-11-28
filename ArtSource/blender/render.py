"""Turnaround preview renders for asset review (pipeline step 4: self-review, step 5: owner review)."""
import math
import os
import bpy
from mathutils import Vector


def _engine(scene):
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES"):
        try:
            scene.render.engine = engine
            return engine
        except TypeError:
            continue
    return scene.render.engine


def setup_stage(size=1024):
    scene = bpy.context.scene
    engine = _engine(scene)
    if engine == "CYCLES":
        scene.cycles.samples = 64
        scene.cycles.device = "CPU"
    scene.render.resolution_x = size
    scene.render.resolution_y = size
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "AgX" if "AgX" in [v.identifier for v in type(scene.view_settings).bl_rna.properties["view_transform"].enum_items] else "Filmic"
    world = bpy.data.worlds.new("Stage") if scene.world is None else scene.world
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.11, 0.115, 0.13, 1)
    bg.inputs["Strength"].default_value = 0.6

    # Floor
    bpy.ops.mesh.primitive_plane_add(size=20, location=(0, 0, 0))
    floor = bpy.context.active_object
    floor.name = "_Floor"
    mat = bpy.data.materials.new("_FloorMat")
    mat.use_nodes = True
    b = mat.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (0.2, 0.205, 0.215, 1)
    b.inputs["Roughness"].default_value = 0.8
    floor.data.materials.append(mat)

    def light(name, kind, loc, energy, size=1.0, color=(1, 1, 1)):
        data = bpy.data.lights.new(name, kind)
        data.energy = energy
        data.color = color
        if kind == "AREA":
            data.size = size
        obj = bpy.data.objects.new(name, data)
        obj.location = loc
        bpy.context.collection.objects.link(obj)
        direction = Vector((0, 0, 0.4)) - Vector(loc)
        obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        return obj

    light("_Key", "SUN", (4, -5, 6), 3.5, color=(1.0, 0.96, 0.9))
    light("_Fill", "AREA", (-4, -3, 3), 250, size=4, color=(0.8, 0.88, 1.0))
    light("_Rim", "AREA", (0, 5, 3), 400, size=3)
    return engine


def render_turnaround(target_height, out_dir, prefix, distance=4.2):
    os.makedirs(out_dir, exist_ok=True)
    scene = bpy.context.scene
    cam_data = bpy.data.cameras.new("_Cam")
    cam_data.lens = 50
    cam = bpy.data.objects.new("_Cam", cam_data)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    look = Vector((0, 0, target_height * 0.5))

    views = {
        "hero": (-35, 22),     # front three-quarter, slightly above (front is -Y)
        "front": (0, 8),
        "side": (90, 8),
        "rear": (150, 22),
        "top": (0, 80),
    }
    paths = []
    for name, (yaw_deg, pitch_deg) in views.items():
        yaw, pitch = math.radians(yaw_deg), math.radians(pitch_deg)
        offset = Vector((math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch))) * distance
        cam.location = look + offset
        cam.rotation_euler = (look - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = os.path.join(out_dir, f"{prefix}_{name}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        paths.append(path)
    return paths
