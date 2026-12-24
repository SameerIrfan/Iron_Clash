"""
Brings the owner's weapon and shield models (ArtSource/OwnerArtPacks/Weapons/FBX/<Robot>/<ID>.fbx) into the game.

The meshes stay exactly as supplied and in the robot's own space. Only the file's structure changes, to what the game expects:
  - one root named after the model's id (BU-02), every mesh a direct child of it;
  - the parts that do not move joined into one mesh named Body (fewer draws); the blades stay SPIN_X* / SPIN_Z* with their
    origin on the axle, the hammer MOVE_Hammer with its origin on the hinge, FX_Muzzle* and FX_Tip* as they are;
  - Anvil's models each bring the longer hammer for its own arm: it and its hinge (Fulcrum) stay apart, because only one is shown;
  - the chainsaw's chain is a part of its own, with every link numbered, so the game can run it round (saw_chain.py);
  - a lighter copy of every heavy mesh named X_LOW for far away (DetailBuilder.cs).

  & "D:\\Blender\\blender.exe" -b --factory-startup --disable-autoexec -P ArtSource/blender/import_owner_addons.py [-- BU-01 ...]
"""
import glob
import os
import sys

import bpy
import mathutils

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import import_owner_robots as OR  # noqa: E402
import robot_common as RC  # noqa: E402
import saw_chain as SC  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
FAR = 900  # triangles from far away, a model
FAR_BAR = 400  # a chainsaw without its chain, whose links bring their own far copy


def convert(path):
    robot, model = os.path.basename(os.path.dirname(path)), os.path.splitext(os.path.basename(path))[0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    bpy.context.view_layer.update()

    def keeps(name):
        return name.startswith(("SPIN_", "MOVE_")) or (name == "Fulcrum" and robot == "Anvil")

    parts, body, chains, lows, marks = [], [], [], [], []
    for o in list(bpy.data.objects):
        name = o.name[len(model) + 1:]
        if o.type != "MESH":
            continue
        at = o.matrix_world.translation.copy()
        world = o.matrix_world.copy()
        o.parent = None
        o.data.transform(world)
        o.matrix_world = mathutils.Matrix.Identity(4)
        if keeps(name):
            OR.set_origin(o, at)
            o.name = o.data.name = name
            parts.append(o)
        else:
            if SC.is_bar(name):
                chain, far, at_ring = SC.split(o, len(chains))
                chains.append(chain)
                lows.append(far)
                marks += at_ring
            body.append(o)
    if body:
        parts.append(OR.join(body, "Body"))
    effects = [(o.name[len(model) + 1:], o.matrix_world.translation.copy()) for o in bpy.data.objects if o.type == "EMPTY" and "_FX_" in o.name]
    for o in [o for o in bpy.data.objects if o.type == "EMPTY" and o not in marks]:
        bpy.data.objects.remove(o)

    near = sum(OR.tris(p) for p in parts)
    ratio = (FAR_BAR if chains else FAR) / near
    for p in parts:
        if ratio >= 0.7 or OR.tris(p) < 100:
            continue
        low = p.copy()
        low.data = p.data.copy()
        low.name = low.data.name = p.name + RC.LOW
        bpy.context.scene.collection.objects.link(low)
        OR.decimate(low, max(0.06, ratio))
        lows.append(low)
    top = bpy.data.objects.new(model, None)
    bpy.context.scene.collection.objects.link(top)
    parts += chains
    for p in parts + lows + marks:
        p.parent = top
    for name, at in effects:
        e = bpy.data.objects.new(name, None)
        bpy.context.scene.collection.objects.link(e)
        e.location = at
        e.parent = top
    OR.strip_textures()
    RC.check_hierarchy(model)
    RC.export_fbx(os.path.join(REPO, "IronClash", "Assets", "_Game", "Art", "AddOns", robot, model + ".fbx"))
    print(f"[owner add-ons] {robot}/{model}: near {sum(OR.tris(p) for p in parts)} tris, far {sum(OR.tris(o) for o in lows)}, parts {[p.name for p in parts]}, effects {[n for n, _ in effects]}")


only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
for f in sorted(glob.glob(os.path.join(REPO, "ArtSource", "OwnerArtPacks", "Weapons", "FBX", "*", "*.fbx"))):
    if not only or os.path.splitext(os.path.basename(f))[0] in only:
        convert(f)
