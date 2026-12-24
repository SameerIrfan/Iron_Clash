"""
Brings the owner's finished robot models (ArtSource/OwnerArtPacks/Robots/models/<Name>/<Name>_Red.blend) into the game.

The owner's files are made for rendering: every part is a group of small objects, one a material, with bevel modifiers and
eight shared tiling textures packed in. The game wants (README section 7, Modelling conventions):
  - one root named RB_<Archetype>_<Name>, everything a direct mesh child of it;
  - the body as one mesh named Chassis (the wreck is cut from it), the wheels as Wheel_FL/FR/RL/RR with their origin
    on the axle, the base weapon as WEAPON_Base with its origin on its pivot, a saw as SPIN_Saw on its axle, the
    armour panels that come off as Plate_L / Plate_R;
  - the sockets add-on weapons and smoke attach to;
  - a lighter copy of every mesh named X_LOW for far away.
Each robot is scaled so its wheels span the robot's hull width in Core (GameData.cs), so fights play exactly as before.
The Anvil's hammer arm is lengthened so the head lands past the robot's own front (README "Weapons must reach").

The materials keep the owner's names as zones (M_Primary is the paint, recoloured in game); their textures go into one
swatch sheet that all robots share (ArtSource/tools/make_swatches.py), chosen per zone by ArtImporter.cs.

  & "D:\\Blender\\blender.exe" -b --factory-startup -P ArtSource/blender/import_owner_robots.py -- --out . [Bolt Dart ...]
"""
import math
import os
import sys

import bmesh
import bpy
import mathutils

sys.path.append(os.path.dirname(__file__))
import robot_common as RC  # noqa: E402

V = mathutils.Vector

# file, Unity folder, asset, hull half width in Core, weapon groups, saw groups, add-on socket (x, y), smoke socket (x, y)
ROBOTS = [
    ("Bolt", "Bolt", "RB_Brawler_Bolt", 0.86, ["Arc_-1", "Arc_1"], [], (0.36, -0.15), (0.27, 0.72)),
    ("Riveter", "Riveter", "RB_Brawler_Riveter", 0.87, ["Center block", "Skid -1", "Skid 1"], [], (0.38, -0.20), (0.20, 0.80)),
    ("Anvil", "Anvil", "RB_Juggernaut_Anvil", 0.92, ["Upper arm"], [], (0.42, -0.10), (0.25, 0.85)),
    ("Bulwark", "Bulwark", "RB_Juggernaut_Bulwark", 0.94, ["Curved front"], [], (0.48, 0.30), (0.30, 0.95)),
    ("Dart", "Dart", "RB_Striker_Dart", 0.66, ["Nose -1", "Nose 1"], [], (0.30, 0.10), (0.15, 0.64)),
    ("Roborage", "RoboRage", "RB_Ripper_RoboRage", 0.78, ["Guard -1", "Guard 1"], ["Front disc"], (0.38, 0.20), (0.20, 0.95)),
    ("Ironcrusher", "IronCrusher", "RB_Vanguard_IronCrusher", 0.80, ["Front ramp", "Ramp rib -1", "Ramp rib 1"], [], (0.36, 0.00), (0.20, 0.95)),
    ("Yarddog", "YardDog", "RB_Trickster_YardDog", 0.86, ["Lift frame -1", "Lift frame 1"], [], (0.34, 0.00), (0.20, 0.80)),
]

# The owner's material names, as zones the game knows (ArtImporter.Swatches has the same list)
ZONES = {"Enamel": "M_Primary", "Blue": "M_Primary", "Black": "M_Black", "Edge": "M_Edge", "Iron": "M_Iron",
         "Rim": "M_Rim", "Stripe": "M_Stripe", "Tire": "M_Rubber", "Plasma": "M_Glow_Plasma", "Ruby": "M_Glow_Ruby"}

WHEELS = {"Wheel Front L": "Wheel_FL", "Wheel Front R": "Wheel_FR", "Wheel Rear L": "Wheel_RL", "Wheel Rear R": "Wheel_RR"}

NEAR_BUDGET = 16000  # triangles close up (the README budget is 10,000 with weapons; the owner's detail is worth a little more)
FAR_BUDGET = 4000


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def bake_object(o, depsgraph):
    """The object's mesh with its modifiers applied, in world space, with no parent."""
    ev = o.evaluated_get(depsgraph)
    mesh = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=depsgraph)
    mesh.transform(o.matrix_world)
    o.modifiers.clear()
    o.parent = None
    o.data = mesh
    o.matrix_world = mathutils.Matrix.Identity(4)


def group_of(o, root):
    while o.parent is not None and o.parent != root:
        o = o.parent
    return o.name


def join(objs, name):
    objs = [o for o in objs if o.type == "MESH"]
    if not objs:
        return None
    target = objs[0]
    if len(objs) > 1:
        with bpy.context.temp_override(active_object=target, selected_editable_objects=objs, selected_objects=objs):
            bpy.ops.object.join()
    target.name = name
    target.data.name = name
    return target


def set_origin(o, at):
    o.data.transform(mathutils.Matrix.Translation(-at))
    o.location = at


def box(objs):
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    lo = V((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = V((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def decimate(o, ratio):
    if ratio >= 0.999:
        return
    at = o.matrix_world.translation.copy()
    m = o.modifiers.new("Decimate", "DECIMATE")
    m.ratio = ratio
    m.use_collapse_triangulate = True
    bake_object(o, bpy.context.evaluated_depsgraph_get())
    set_origin(o, at)  # keep the pivot (a wheel's axle, the weapon's hinge)


def top_at(objs, x, y):
    """Height of the highest surface of objs above (x, y), robot space."""
    best = None
    for o in objs:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.transform(o.matrix_world)
        tree = mathutils.bvhtree.BVHTree.FromBMesh(bm)
        hit = tree.ray_cast(V((x, y, 5.0)), V((0, 0, -1)))
        bm.free()
        if hit[0] is not None and (best is None or hit[0].z > best):
            best = hit[0].z
    return best


def socket(name, loc, root):
    e = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(e)
    e.empty_display_size = 0.08
    e.location = loc
    e.parent = root
    return e


def strip_textures():
    """The textures go into the game's shared swatch sheet: the FBX carries plain zones only."""
    for m in bpy.data.materials:
        if not m.use_nodes:
            continue
        bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        for n in [n for n in m.node_tree.nodes if n.type in ("TEX_IMAGE", "NORMAL_MAP")]:
            m.node_tree.nodes.remove(n)
        if bsdf is not None and not m.name.startswith("M_Glow"):
            bsdf.inputs["Base Color"].default_value = (1, 1, 1, 1)


def convert(entry, repo):
    src, folder, asset, half, weapon_groups, spin_groups, addon, smoke = entry
    path = os.path.join(repo, "ArtSource", "OwnerArtPacks", "Robots", "models", src, src + "_Red.blend")
    bpy.ops.wm.open_mainfile(filepath=path)
    for o in [o for o in bpy.data.objects if o.type not in ("MESH", "EMPTY")]:
        bpy.data.objects.remove(o)
    root = next(o for o in bpy.data.objects if o.parent is None and o.type == "EMPTY" and o.children)
    meshes = [o for o in root.children_recursive if o.type == "MESH"]
    groups = {o.name: group_of(o, root) for o in meshes}
    pivots = {c.name: c.matrix_world.translation.copy() for c in root.children}
    for o in meshes:
        o.data = o.data.copy()
        # Bevels under a centimetre cannot be seen from the game's camera (and made five of every six triangles);
        # the larger ones stay as a single chamfer that still catches the light
        for m in list(o.modifiers):
            if m.type == "BEVEL":
                if m.width < 0.01:
                    o.modifiers.remove(m)
                else:
                    m.segments = 1
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        bake_object(o, depsgraph)
    for o in [o for o in bpy.data.objects if o.type == "EMPTY"]:
        bpy.data.objects.remove(o)

    # Zones by the game's names
    for m in bpy.data.materials:
        if m.name in ZONES:
            m.name = ZONES[m.name]

    def in_groups(o, names):
        return groups[o.name] in names

    weapon = [o for o in meshes if in_groups(o, weapon_groups)]
    spin = [o for o in meshes if in_groups(o, spin_groups)]
    if src == "Yarddog":
        # The fork tines and their tip stripes sit in the deck's groups in the owner's file
        def tine(o):
            lo, hi = box([o])
            return hi.y < -0.7 and (lo.z + hi.z) / 2 < 0.45
        weapon += [o for o in meshes if o not in weapon and tine(o)]
    if src == "Anvil":
        # A longer arm: the head lands 0.45 m further out, past the front apron (it used to fall on it)
        for o in weapon:
            for v in o.data.vertices:
                if v.co.y < -0.75:
                    v.co.y -= 0.45

    # Scale: the wheels span the hull's width in Core
    lo, hi = box(meshes)
    s = half / max(-lo.x, hi.x)
    scale = mathutils.Matrix.Scale(s, 4)
    for o in meshes:
        o.data.transform(scale)
    pivots = {k: scale @ v for k, v in pivots.items()}

    wheels = {}
    for group, name in WHEELS.items():
        ws = [o for o in meshes if groups[o.name] == group]
        if ws:
            wheels[name] = (ws, pivots[group])
    taken = set(o.name for o in weapon + spin)
    for ws, _ in wheels.values():
        taken.update(o.name for o in ws)

    # Armour panels that come off: the paint panels on each side (not the weapon, not a wheel)
    def panel(o, side):
        if o.name in taken or not o.data.materials or o.data.materials[0] is None or o.data.materials[0].name != "M_Primary":
            return False
        plo, phi = box([o])
        cx = (plo.x + phi.x) / 2
        return side * cx > half * 0.3 and (phi.x - plo.x) < half * 0.9 and phi.z > 0.3
    plates = {"Plate_L": [o for o in meshes if panel(o, 1)], "Plate_R": [o for o in meshes if panel(o, -1)]}
    if not plates["Plate_L"] or not plates["Plate_R"]:
        plates = {}
    for ps in plates.values():
        taken.update(o.name for o in ps)
    body = [o for o in meshes if o.name not in taken]

    # Join into the game's parts
    parts = []
    chassis = join(body, "Chassis")
    parts.append(chassis)
    for name, (ws, axle) in wheels.items():
        w = join(ws, name)
        set_origin(w, axle)
        parts.append(w)
    wlo, whi = box(weapon)
    if src == "Anvil":
        pivot = pivots["Upper arm"].copy()
    elif src == "Roborage":
        pivot = pivots["Front disc"].copy()
    else:
        # The rear of the weapon at the height it is mounted
        rear = [o.matrix_world @ v.co for o in weapon for v in o.data.vertices]
        back = [p for p in rear if p.y > whi.y - 0.06]
        pivot = V((0.0, whi.y, sum(p.z for p in back) / len(back)))
    pivot.x = 0.0
    # Where it strikes: the middle of its front quarter
    front = [o.matrix_world @ v.co for o in weapon + spin for v in o.data.vertices]
    flo = min(p.y for p in front)
    tip = [p for p in front if p.y < flo + 0.25 * (max(p.y for p in front) - flo)]
    strike = V((0.0, sum(p.y for p in tip) / len(tip), sum(p.z for p in tip) / len(tip)))
    wpn = join(weapon, "WEAPON_Base")
    set_origin(wpn, pivot)
    parts.append(wpn)
    if spin:
        saw = join(spin, "SPIN_Saw")
        set_origin(saw, pivots["Front disc"])
        parts.append(saw)
    for name, ps in plates.items():
        p = join(ps, name)
        plo, phi = box([p])
        set_origin(p, (plo + phi) / 2)
        parts.append(p)

    # Close up: the tyres carry most of the triangles; thin them first, then the rest if still over
    near = sum(tris(p) for p in parts)
    if near > NEAR_BUDGET:
        tyres = [p for p in parts if p.name.startswith("Wheel_")]
        tyre_tris = sum(tris(p) for p in tyres)
        rest = near - tyre_tris
        want = max(0.25, (NEAR_BUDGET - rest) / max(1, tyre_tris))
        for p in tyres:
            decimate(p, want)
        near = sum(tris(p) for p in parts)
        if near > NEAR_BUDGET:
            ratio = max(0.45, NEAR_BUDGET / near)
            for p in parts:
                if not p.name.startswith("Wheel_"):
                    decimate(p, ratio)
        near = sum(tris(p) for p in parts)

    # Far away: a lighter copy of each part
    far_ratio = min(1.0, FAR_BUDGET / near)
    lows = []
    for p in parts:
        low = p.copy()
        low.data = p.data.copy()
        low.name = low.data.name = p.name + RC.LOW
        bpy.context.scene.collection.objects.link(low)
        decimate(low, max(0.12, far_ratio))
        lows.append(low)

    # The root, and the sockets
    top = bpy.data.objects.new(asset, None)
    bpy.context.scene.collection.objects.link(top)
    for p in parts + lows:
        p.parent = top
    hull = [chassis] + [p for p in parts if p.name.startswith("Plate_")]
    hull_top = box(hull)[1].z
    for name, x in (("SOCKET_AddOn1", addon[0]), ("SOCKET_AddOn2", -addon[0])):
        z = top_at(hull, x, addon[1])
        socket(name, (x, addon[1], z if z is not None else hull_top), top)
    for name, x in (("FX_Smoke", smoke[0]), ("FX_Smoke_2", -smoke[0])):
        z = top_at(hull, x, smoke[1])
        socket(name, (x, smoke[1], (z if z is not None else hull_top) + 0.02), top)
    socket("SOCKET_Primary", strike, top)

    strip_textures()
    scene = bpy.context.scene.collection
    for o in bpy.data.objects:
        if o.name not in scene.objects:
            scene.objects.link(o)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    RC.check_hierarchy(asset)
    fbx = os.path.join(repo, "IronClash", "Assets", "_Game", "Art", "Robots", folder, asset + ".fbx")
    RC.export_fbx(fbx)
    far = sum(tris(o) for o in lows)
    blo, bhi = box(parts)
    print(f"[owner robots] {asset}: scale {s:.3f}, near {near} tris, far {far} tris, plates {sorted(plates)}, "
          f"size x {blo.x:.2f}..{bhi.x:.2f} y {blo.y:.2f}..{bhi.y:.2f} z {bhi.z:.2f}, weapon pivot {tuple(round(c, 2) for c in pivot)}, "
          f"strike {tuple(round(c, 2) for c in strike)}")


def main():
    repo = RC.repo_root()
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = [a.lower() for a in argv if not a.startswith("--") and not os.path.isdir(a)]
    for entry in ROBOTS:
        if only and entry[0].lower() not in only and entry[1].lower() not in only:
            continue
        convert(entry, repo)


main()
