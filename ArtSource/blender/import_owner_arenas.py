"""
Brings the owner's finished arenas (ArtSource/OwnerArtPacks/Arenas/models/<Name>/<Name>.blend) into the game as whole venues.

The owner built them to the game's hazard layout in Core (Arena.cs): the octagon's walls 10 m out, edge spikes along all
eight walls (Lift_Sector_*), Scrap Yard's saw strips at x = +-4.5 (MOVE_East / MOVE_West), Furnace Pit's four vents at
(+-4.5, +-4.5) (FX_Vent_*, under the grates MOVE_Grate_*). What the game needs (ArenaView.BuildVenue):
  - the root named AR_<Name>, every moving part a direct mesh child of it with its origin on its pivot;
  - all the edge spikes as one mesh, MOVE_Spikes (they rise together), the saws as SPIN_Saw_* on their axles, the grate
    halves as MOVE_Grate_*, the gates as MOVE_Gate_*, the vents' flame points as empties FX_Vent_*;
  - the still venue cut in five (Venue_Floor inside the walls, Venue_N/E/S/W outside), so the stands behind the camera
    are not drawn.
The whole venue is turned half a turn first: the FBX export turns Blender's x and y round (robots face -Y in Blender and
+Z in Unity), so this keeps Blender's (x, y) equal to Core's (x, y) in the game.

Textures: the packed maps are saved to ArtSource/OwnerArtPacks/Arenas/maps, and the game's copies (2048 px at most)
to Resources/Venues/Textures. The materials are made on import (ArtImporter.VenueMaterial) by name.

  Add --square-only after --out . to export only the five square venues.
  & "D:\\Blender\\blender.exe" -b --factory-startup -P ArtSource/blender/import_owner_arenas.py -- --out .
"""
import math
import os
import sys

import bmesh
import numpy
import bpy
import mathutils

sys.path.append(os.path.dirname(__file__))
import robot_common as RC  # noqa: E402

ARENAS = [("ScrapYard", "AR_ScrapYard"), ("FurnacePit", "AR_FurnacePit")]
SQUARES = {"Substation": 10, "ChampionshipCage": 10, "Scrapheap": 14, "Plate": 12, "Foundry": 12}
ARENAS.extend((name, "AR_" + name) for name in SQUARES)
WALL = 10.6  # faces with their middle further out than this (in the octagon's own measure) are outside the walls
SKIP_MAPS = {"Logo.png"}  # the game's own logo; the crowd pictures are the game's own too, but the venue keeps its copy

BAKED_MAPS = {"Satin.jpg"}  # only read by bake_maps (into Plate_MetalGloss.png): the game does not load it


def bake_object(o, depsgraph):
    ev = o.evaluated_get(depsgraph)
    mesh = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=depsgraph)
    mesh.transform(o.matrix_world)
    o.modifiers.clear()
    o.parent = None
    o.data = mesh
    o.matrix_world = mathutils.Matrix.Identity(4)


def join(objs, name):
    target = objs[0]
    if len(objs) > 1:
        with bpy.context.temp_override(active_object=target, selected_editable_objects=objs, selected_objects=objs):
            bpy.ops.object.join()
    target.name = target.data.name = name
    return target


def set_origin(o, at):
    o.data.transform(mathutils.Matrix.Translation(-at))
    o.location = at


def centre(o):
    pts = [v.co for v in o.data.vertices]
    lo = mathutils.Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = mathutils.Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return (lo + hi) / 2


def split_static(o, square=None):
    """Venue_Floor (inside the walls) and Venue_N/E/S/W, by where each face's middle lies."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    groups = {"Venue_Floor": [], "Venue_N": [], "Venue_E": [], "Venue_S": [], "Venue_W": []}
    for f in bm.faces:
        c = f.calc_center_median()
        ax, ay = abs(c.x), abs(c.y)
        edge = max(ax, ay) if square else max(ax, ay, (ax + ay) * math.sqrt(0.5))
        if edge < (square + 0.03 if square else WALL) and c.z < 3.0:
            groups["Venue_Floor"].append(f.index)
        elif ay >= ax:
            groups["Venue_N" if c.y > 0 else "Venue_S"].append(f.index)
        else:
            groups["Venue_E" if c.x > 0 else "Venue_W"].append(f.index)
    bm.free()
    parts = []
    for name, faces in groups.items():
        if not faces:
            continue
        part = o.copy()
        part.data = o.data.copy()
        bpy.context.scene.collection.objects.link(part)
        keep = set(faces)
        pbm = bmesh.new()
        pbm.from_mesh(part.data)
        pbm.faces.ensure_lookup_table()
        bmesh.ops.delete(pbm, geom=[f for f in pbm.faces if f.index not in keep], context="FACES")
        pbm.to_mesh(part.data)
        pbm.free()
        part.name = part.data.name = name
        parts.append(part)
    bpy.data.objects.remove(o)
    return parts


def save_maps(repo, name):
    src = os.path.join(repo, "ArtSource", "OwnerArtPacks", "Arenas", "maps")
    game = os.path.join(repo, "IronClash", "Assets", "_Game", "Resources", "Venues", "Textures")
    os.makedirs(src, exist_ok=True)
    os.makedirs(game, exist_ok=True)
    for im in bpy.data.images:
        if im.packed_file is None or im.name in SKIP_MAPS:
            continue
        with open(os.path.join(src, im.name), "wb") as fh:
            fh.write(im.packed_file.data)
        if im.name in BAKED_MAPS:
            continue
        out = os.path.join(game, im.name)
        if max(im.size) > 2048:
            # The floor's 4096 px maps: half size is plenty at the game's camera distance
            im.scale(im.size[0] // 2, im.size[1] // 2)
            im.filepath_raw = out
            im.file_format = "JPEG" if im.name.lower().endswith(".jpg") else "PNG"
            im.save()
        else:
            with open(out, "wb") as fh:
                fh.write(im.packed_file.data)
        print(f"[owner arenas] {name}: map {im.name} {im.size[0]}x{im.size[1]}")
    bake_maps(game)


def pixels(name, size):
    im = bpy.data.images.get(name)
    if im is None:
        return None
    if im.size[0] != size:
        im.scale(size, size)
    a = numpy.empty(size * size * 4, dtype=numpy.float32)
    im.pixels.foreach_get(a)
    return a.reshape(size, size, 4)


def save_png(path, rgba, srgb):
    size = rgba.shape[0]
    im = bpy.data.images.new(os.path.basename(path), size, size, alpha=True)
    im.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    im.pixels.foreach_set(numpy.ascontiguousarray(rgba, dtype=numpy.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def bake_maps(game):
    """What the owner's node trees work out, as maps the game's Lit shader reads (ArtImporter.Venue)."""
    # Plate (the floor): metallic 0.745 in red, smoothness = 1 - the Satin roughness map in alpha
    satin = pixels("Satin.jpg", 1024)
    if satin is not None:
        out = numpy.zeros_like(satin)
        out[..., 0] = 0.745
        out[..., 3] = 1.0 - satin[..., 0]
        save_png(os.path.join(game, "Plate_MetalGloss.png"), out, srgb=False)
    # Molten (Furnace Pit's channels): the Forged map through the colour ramp, dark red cracks to orange heat
    mat = bpy.data.materials.get("Molten")
    ramp = next((n.color_ramp for n in mat.node_tree.nodes if n.type == "VALTORGB"), None) if mat and mat.use_nodes else None
    forged = pixels("Forged.jpg", 1024)
    if ramp is not None and forged is not None:
        lin = numpy.power(forged[..., :3], 2.2)
        f = lin[..., 0] * 0.2126 + lin[..., 1] * 0.7152 + lin[..., 2] * 0.0722
        e0, e1 = ramp.elements[0], ramp.elements[-1]
        t = numpy.clip((f - e0.position) / max(1e-4, e1.position - e0.position), 0.0, 1.0)[..., None]
        col = numpy.array(e0.color[:3]) * (1 - t) + numpy.array(e1.color[:3]) * t
        out = numpy.ones_like(forged)
        out[..., :3] = numpy.power(col, 1 / 2.2)
        save_png(os.path.join(game, "Molten_Emission.png"), out, srgb=True)


def convert(src, asset, repo):
    path = os.path.join(repo, "ArtSource", "OwnerArtPacks", "Arenas", "models", src, src + ".blend")
    bpy.ops.wm.open_mainfile(filepath=path)
    # The square builds reference the existing shared maps and Resources/Venues/Textures crowd strips.
    if src not in SQUARES:
        save_maps(repo, asset)
    for o in [o for o in bpy.data.objects if o.type not in ("MESH", "EMPTY")]:
        bpy.data.objects.remove(o)
    root = next(o for o in bpy.data.objects if o.parent is None and o.type == "EMPTY" and o.children)
    vents = {o.name: o.matrix_world.translation.copy() for o in root.children_recursive if o.name.startswith("FX_")}
    meshes = [o for o in root.children_recursive if o.type == "MESH"]
    pivots = {o.name: o.matrix_world.translation.copy() for o in meshes}
    for o in meshes:
        o.data = o.data.copy()
        for m in list(o.modifiers):
            if m.type == "BEVEL":
                # The venue's 1.3 cm machined edges made half a million triangles and cannot be seen from the arena camera
                if m.width < 0.02:
                    o.modifiers.remove(m)
                else:
                    m.segments = 1
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        bake_object(o, depsgraph)
    for o in [o for o in bpy.data.objects if o.type == "EMPTY"]:
        bpy.data.objects.remove(o)

    # Half a turn, so the game sees Blender's (x, y) as Core's (x, y)
    turn = mathutils.Matrix.Rotation(math.pi, 4, "Z")
    for o in meshes:
        o.data.transform(turn)
    pivots = {k: turn @ v for k, v in pivots.items()}
    vents = {k: turn @ v for k, v in vents.items()}
    # (The export turns it back, so the owner's names, east, west, red, blue, NE ..., stay true in the game.)
    def true_name(n):
        return n

    parts = []
    spikes = [o for o in meshes if o.name.startswith("MOVE_Spikes")]
    meshes = [o for o in meshes if o not in spikes]  # joining removes all but one of them
    if spikes:
        parts.append(join(spikes, "MOVE_Spikes"))  # origin at the world's middle: they rise straight up together
    for o in meshes:
        if o.name.startswith(("SPIN_", "MOVE_Grate", "MOVE_Gate")) or (src in SQUARES and o.name != "Arena_Static"):
            name = true_name(o.name)
            o.name = o.data.name = name
            set_origin(o, pivots[[k for k in pivots if true_name(k) == name][0]])
            parts.append(o)
    static = [o for o in meshes if o.name == "Arena_Static"]
    parts += split_static(static[0], SQUARES.get(src))

    top = bpy.data.objects.new(asset, None)
    bpy.context.scene.collection.objects.link(top)
    for p in parts:
        p.parent = top
    for name, at in vents.items():
        e = bpy.data.objects.new(true_name(name), None)
        bpy.context.scene.collection.objects.link(e)
        e.location = at
        e.parent = top
    for o in [o for o in bpy.data.objects if o.type == "MESH" and o.parent is None]:
        bpy.data.objects.remove(o)
    for m in bpy.data.materials:
        if m.use_nodes:
            for n in [n for n in m.node_tree.nodes if n.type in ("TEX_IMAGE", "NORMAL_MAP", "VALTORGB")]:
                m.node_tree.nodes.remove(n)
    scene = bpy.context.scene.collection
    for o in bpy.data.objects:
        if o.name not in scene.objects:
            scene.objects.link(o)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    RC.check_hierarchy(asset)
    fbx = os.path.join(repo, "IronClash", "Assets", "_Game", "Resources", "Venues", asset + ".fbx")
    RC.export_fbx(fbx)
    tris = {p.name: sum(len(f.vertices) - 2 for f in p.data.polygons) for p in parts}
    print(f"[owner arenas] {asset}: {sum(tris.values())} tris {tris} vents {sorted(true_name(v) for v in vents)}")


def main():
    repo = RC.repo_root()
    for src, asset in ARENAS:
        if "--square-only" not in sys.argv or src in SQUARES:
            convert(src, asset, repo)


main()
