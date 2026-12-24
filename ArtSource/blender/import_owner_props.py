"""
Brings the owner's props (ArtSource/OwnerArtPacks/Arenas/models/PR_<Name>/PR_<Name>.blend) into the game, next to his venues:

  PR_Podium    the Scrap Rumble podium: STEP_1 (1.10 m, middle), STEP_2 (0.72 m, left), STEP_3 (0.45 m, right), origins at
               the bottom centre, so the game raises them out of the floor (RumblePodium);
  PR_FlagMast  the flag's mast: the clamp at the origin, the flag hangs on the +X side under the ball cap (RobotView flair);
  PR_TitanKit  bolt-on armour for Boss Brawl's Titan: Armour_L, Armour_R and Armour_Rear, open side to the robot's front
               (Blender -Y, as the robots), fitted round each robot's hull by the game (RobotView).

Each keeps its root PR_<Name> with its named parts as direct children, modifiers applied (fine bevels dropped, as for
the venues), and the owner's material names, which the game swaps for the venue materials (VenueMaterials) by name. No
half turn: the props are placed by the game, and the Titan kit faces the same way as the robots, exported the same way.

  & "D:\\Blender\\blender.exe" -b --factory-startup -P ArtSource/blender/import_owner_props.py -- --out .
"""
import os
import sys

import bpy
import mathutils

sys.path.append(os.path.dirname(__file__))
import robot_common as RC  # noqa: E402

PROPS = {"PR_Podium": ("STEP_",), "PR_FlagMast": ("Mast",), "PR_TitanKit": ("Armour_",)}


def convert(name, keep, repo):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(repo, "ArtSource", "OwnerArtPacks", "Arenas", "models", name, name + ".blend"))
    root = bpy.data.objects[name]
    parts = [o for o in root.children if o.type == "MESH" and o.name.startswith(keep)]
    for o in parts:
        o.data = o.data.copy()
        for m in list(o.modifiers):
            if m.type == "BEVEL":
                # as the venues (import_owner_arenas.py): fine machined edges cost thousands of triangles and are not seen
                if m.width < 0.02:
                    o.modifiers.remove(m)
                else:
                    m.segments = 1
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for o in parts:
        at = o.matrix_world.copy()
        mesh = bpy.data.meshes.new_from_object(o.evaluated_get(depsgraph), preserve_all_data_layers=True, depsgraph=depsgraph)
        o.modifiers.clear()
        o.data = mesh
        o.name = o.data.name = o.name
        o.parent = None
        o.matrix_world = at
    for o in [o for o in bpy.data.objects if o not in parts and o != root]:
        bpy.data.objects.remove(o)
    root.matrix_world = mathutils.Matrix.Identity(4)
    for o in parts:
        at = o.matrix_world.copy()
        o.parent = root
        o.matrix_world = at
    for m in bpy.data.materials:
        if m.use_nodes:
            for n in [n for n in m.node_tree.nodes if n.type in ("TEX_IMAGE", "NORMAL_MAP", "VALTORGB")]:
                m.node_tree.nodes.remove(n)
    scene = bpy.context.scene.collection
    for o in bpy.data.objects:
        if o.name not in scene.objects:
            scene.objects.link(o)
    RC.check_hierarchy(name)
    RC.export_fbx(os.path.join(repo, "IronClash", "Assets", "_Game", "Resources", "Venues", "Props", name + ".fbx"))
    tris = {o.name: sum(len(f.vertices) - 2 for f in o.data.polygons) for o in parts}
    print(f"[owner props] {name}: {sum(tris.values())} tris {tris} "
          f"{ {o.name: tuple(round(v, 3) for v in o.location) for o in parts} }")


def main():
    repo = RC.repo_root()
    for name, keep in PROPS.items():
        convert(name, keep, repo)


main()
