"""
Add-on weapons from the owner's weapon sheets (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/weapons) and the two shields (designed to
match until the owner's shield art arrives). One run builds all seven:

  blender -b --factory-startup -P ArtSource/blender/build_addons.py -- --out <repo root>

Each weapon is a module bolted on a robot's add-on socket: the root WP_<Type> sits at the mounting base, the weapon
faces -Y, a mesh named MOVE (origin on its pivot) is the part that animates (hammer swing, prong jab), and a spinning disc is
named SPIN_<anything>. TIER_1 to TIER_3 are the extra hardware of the higher tiers (see tier()). Shields are built for a robot of radius 1 m; the game scales them to each robot.
"""
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402

P.ZONES.setdefault("glow_white", ((1.0, 0.97, 0.9, 1), 0.0, 0.3, (0, 0, 0), 4.0))

WEAPON_TRIS = 2000
SHIELD_TRIS = 1200


def mount(s, width=0.3, depth=0.3):
    """Dark bolted mounting plate every module stands on."""
    s.append(P.box((width, depth, 0.05), (0, 0, 0.025), "secondary", bevel=0.01))
    for x in (-width / 2 + 0.04, width / 2 - 0.04):
        for y in (-depth / 2 + 0.04, depth / 2 - 0.04):
            s.append(P.bolt((x, y, 0.052), radius=0.015))


def tier(root, n, parts, moving=False):
    """Extra hardware a weapon gains at tier n (1 Uncommon, 2 Rare, 3 Epic) and keeps above it, as one mesh named TIER_n
    (TIER_n_MOVE rides on the MOVE part). A direct child of the root, hidden by the game below its tier (WeaponLook.cs).
    The first part must be unrotated: the others join into it."""
    P.join_into(parts[0], parts[1:])
    parts[0].name = parts[0].data.name = f"TIER_{n}" + ("_MOVE" if moving else "")
    parts[0].parent = root


def sledge_hammer():
    root = K.root("WP_SledgeHammer")
    s = []
    mount(s, 0.26, 0.24)
    # Hinge bracket: two cheeks and a pin at the back-top
    for x in (-0.09, 0.09):
        s.append(K.prism([(0.02, 0.05), (0.14, 0.05), (0.14, 0.26), (0.06, 0.3), (0.02, 0.26)], x - 0.03, x + 0.03, "secondary", bevel=0.008, name="Cheek"))
    K.finish_robot(root, s, "Base")
    parts = [P.cylinder(0.045, 0.24, (0, 0.1, 0.24), "metal", axis="X", verts=12, bevel=0.005)]
    # Arm: hazard-striped plate sloping down to the head
    parts.append(K.prism([(0.12, 0.2), (0.12, 0.28), (-0.3, 0.2), (-0.3, 0.1)], -0.06, 0.06, "hazard", bevel=0.008, name="Arm"))
    parts.extend(K.chevrons((0.0665, -0.08, 0.19), 0.3, 0.07, axis="Y", count=4, depth=0.006))
    parts.extend(K.chevrons((-0.0665, -0.08, 0.19), 0.3, 0.07, axis="Y", count=4, depth=0.006))
    # Head: chamfered block with yellow end caps
    parts.append(K.prism([(-0.48, 0.06), (-0.28, 0.06), (-0.26, 0.24), (-0.46, 0.26)], -0.19, 0.19, "metal", bevel=0.02, name="Head"))
    for x in (-0.205, 0.205):
        parts.append(P.box((0.03, 0.2, 0.18), (x, -0.37, 0.16), "hazard", bevel=0.01))
    for x in (-0.12, 0.12):
        parts.append(P.bolt((x, -0.36, 0.255), radius=0.016))
    P.join_into(parts[0], parts[1:])
    # The moving part is a mesh named MOVE with its origin on the hinge, a direct child of the root (see K.weapon)
    P.set_origin(parts[0], (0, 0.1, 0.24))
    parts[0].name = parts[0].data.name = "MOVE"
    parts[0].parent = root
    tier(root, 1, [P.box((0.02, 0.17, 0.2), (side * 0.133, 0.08, 0.16), "hazard", bevel=0.005) for side in (1, -1)]
         + [P.bolt((side * 0.146, y, z), axis="X", radius=0.013) for side in (1, -1) for y in (0.02, 0.14) for z in (0.09, 0.23)])
    tier(root, 2, [P.box((0.3, 0.03, 0.014), (0, -0.4, 0.262), "glow_white", bevel=0.0),
                   P.box((0.16, 0.12, 0.05), (0, 0.0, 0.265), "accent", bevel=0.008)], moving=True)
    tier(root, 3, [P.box((0.34, 0.04, 0.15), (0, -0.49, 0.15), "accent", bevel=0.012)]
         + [P.box((0.01, 0.16, 0.035), (side * 0.224, -0.37, 0.16), "glow_white", bevel=0.0) for side in (1, -1)], moving=True)
    return root


def flamethrower():
    root = K.root("WP_Flamethrower")
    s = []
    mount(s, 0.34, 0.34)
    # Armoured body: dark core, angled hazard side plates, rear grille
    s.append(P.loft([(-0.16, [(-0.17, 0.05), (0.17, 0.05), (0.17, 0.22), (0.1, 0.3), (-0.1, 0.3), (-0.17, 0.22)]),
                     (0.2, [(-0.16, 0.05), (0.16, 0.05), (0.16, 0.24), (0.1, 0.31), (-0.1, 0.31), (-0.16, 0.24)])], "secondary", bevel=0.012, name="Body"))
    for side in (1, -1):
        s.append(K.prism([(-0.14, 0.07), (0.18, 0.07), (0.18, 0.22), (-0.06, 0.25)], side * 0.17, side * 0.2, "hazard", bevel=0.008, name="SidePlate"))
        s.extend(K.stripes((side * 0.205, 0.02, 0.15), (0.24, 0.12), "X", count=3, width=0.03, angle=35))
        s.append(K.light((side * 0.14, 0.0, 0.3), (0.04, 0.16, 0.03), "glow_orange"))   # side lamps
    s.extend(K.stripes((0, 0.02, 0.312), (0.16, 0.24), "Z", count=2, width=0.035, angle=35))
    s.extend(K.grille((0, 0.205, 0.18), (0.22, 0.14), slots=4, normal="Y"))
    # Amber dome on top
    s.append(P.cylinder(0.06, 0.03, (0, 0.06, 0.325), "metal", verts=12, bevel=0.005))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6, radius=0.055, location=(0, 0.06, 0.34))
    dome = bpy.context.active_object
    s.append(P._finish(dome, "glow_orange", 0.0, name="Dome"))
    # Twin nozzles: heat-blued barrels with dark bores
    for x in (-0.07, 0.07):
        s.append(P.cylinder(0.065, 0.2, (x, -0.24, 0.16), "metal", axis="Y", verts=14, bevel=0.006))
        s.append(P.cylinder(0.045, 0.21, (x, -0.24, 0.16), "rubber", axis="Y", verts=14, bevel=0.0))
    K.finish_robot(root, s, "Body")
    P.socket("FX_Muzzle", (0, -0.36, 0.16), root)
    tier(root, 1, [P.box((0.03, 0.32, 0.07), (side * 0.222, 0.02, 0.085), "hazard", bevel=0.0) for side in (1, -1)]
         + [P.box((0.24, 0.05, 0.035), (0, -0.14, 0.315), "hazard", bevel=0.0)]
         + [P.bolt((side * 0.239, y, 0.085), axis="X", radius=0.012) for side in (1, -1) for y in (-0.1, 0.14)])
    tier(root, 2, [P.cylinder(0.082, 0.04, (x, -0.2, 0.16), "accent", axis="Y", verts=12, bevel=0.0) for x in (-0.07, 0.07)]
         + [P.box((0.014, 0.26, 0.016), (side * 0.228, 0.02, 0.13), "glow_white", bevel=0.0) for side in (1, -1)])
    tier(root, 3, [P.cylinder(0.052, 0.22, (x, 0.27, 0.19), "hazard", verts=12, bevel=0.0) for x in (-0.09, 0.09)]
         + [P.cylinder(0.072, 0.022, (x, -0.322, 0.16), "glow_white", axis="Y", verts=12, bevel=0.0) for x in (-0.07, 0.07)])
    return root


def chainsaw():
    root = K.root("WP_Chainsaw")
    s = []
    mount(s, 0.2, 0.3)
    # Motor block at the back, capsule bar running forward with a chrome nose and a row of teeth
    s.append(P.box((0.16, 0.18, 0.18), (0, 0.06, 0.16), "secondary", bevel=0.03))
    s.extend(K.chevrons((0.0815, 0.06, 0.16), 0.16, 0.12, axis="Y", count=3, depth=0.006))
    s.append(P.cylinder(0.075, 0.42, (0, -0.24, 0.16), "hazard", axis="Y", verts=14, bevel=0.008))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=7, radius=0.075, location=(0, -0.45, 0.16))
    nose = bpy.context.active_object
    s.append(P._finish(nose, "accent", 0.0, name="Nose"))
    for side in (1, -1):
        s.append(P.box((0.012, 0.32, 0.06), (side * 0.072, -0.24, 0.16), "rubber", bevel=0.0))   # black tooth strip
        for i in range(8):
            y = -0.37 + i * 0.036
            s.append(K.prism([(y - 0.014, 0.135), (y + 0.014, 0.135), (y, 0.18)], side * 0.074, side * 0.08, "accent", bevel=0.0, name="Tooth"))
    K.finish_robot(root, s, "Saw")
    tier(root, 1, [P.box((0.024, 0.15, 0.15), (side * 0.095, 0.06, 0.16), "hazard", bevel=0.006) for side in (1, -1)]
         + [P.bolt((side * 0.11, 0.06 + y, 0.16 + z), axis="X", radius=0.012) for side in (1, -1) for y in (-0.05, 0.05) for z in (-0.05, 0.05)])
    tier(root, 2, [P.cylinder(0.088, 0.03, (0, y, 0.16), "accent", axis="Y", verts=14, bevel=0.0) for y in (-0.09, -0.4)]
         + [P.box((0.024, 0.24, 0.014), (0, -0.24, 0.237), "glow_white", bevel=0.0)])
    tier(root, 3, [P.cylinder(0.024, 0.16, (x, 0.1, 0.32), "metal", verts=10, bevel=0.0) for x in (-0.05, 0.05)]
         + [P.box((0.15, 0.05, 0.03), (0, 0.1, 0.265), "hazard", bevel=0.006),
            P.cylinder(0.083, 0.018, (0, -0.435, 0.16), "glow_white", axis="Y", verts=14, bevel=0.0)])
    return root


def electric_shocker():
    root = K.root("WP_ElectricShocker")
    s = []
    mount(s, 0.32, 0.3)
    s.append(P.loft([(-0.08, [(-0.16, 0.05), (0.16, 0.05), (0.15, 0.2), (0.1, 0.26), (-0.1, 0.26), (-0.15, 0.2)]),
                     (0.18, [(-0.16, 0.05), (0.16, 0.05), (0.16, 0.22), (0.11, 0.28), (-0.11, 0.28), (-0.16, 0.22)])], "secondary", bevel=0.012, name="Body"))
    for side in (1, -1):
        s.append(K.light((side * 0.11, 0.05, 0.265), (0.025, 0.2, 0.02), "glow_blue"))
        s.extend(K.stripes((side * 0.163, 0.05, 0.13), (0.2, 0.12), "X", count=3, width=0.028, angle=35))
    s.append(P.box((0.08, 0.24, 0.015), (0, 0.05, 0.285), "hazard", bevel=0.0))
    K.finish_robot(root, s, "Body")
    # Prongs: striped arms with glowing tips, jabbing forward from the knuckle
    prongs = []
    for x in (-0.07, 0.07):
        prongs.append(P.cylinder(0.035, 0.08, (x, -0.1, 0.14), "metal", axis="X", verts=10, bevel=0.004))     # knuckle
        prongs.append(P.box((0.05, 0.3, 0.05), (x, -0.26, 0.13), "hazard", bevel=0.008))
        prongs.extend(K.chevrons((x, -0.26, 0.157), 0.28, 0.006, axis="Y", count=5, depth=0.052))
        bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=5, radius=0.035, location=(x, -0.42, 0.13))
        tip = bpy.context.active_object
        prongs.append(P._finish(tip, "glow_blue", 0.0, name="Tip"))
    P.join_into(prongs[0], prongs[1:])
    P.set_origin(prongs[0], (0, -0.08, 0.14))
    prongs[0].name = prongs[0].data.name = "MOVE"
    prongs[0].parent = root
    tier(root, 1, [P.box((0.024, 0.22, 0.13), (side * 0.178, 0.05, 0.13), "hazard", bevel=0.0) for side in (1, -1)]
         + [P.bolt((side * 0.193, 0.05 + y, 0.13 + z), axis="X", radius=0.012) for side in (1, -1) for y in (-0.08, 0.08) for z in (-0.04, 0.04)])
    tier(root, 2, [P.cylinder(0.036, 0.1, (0, 0.1, 0.33), "metal", verts=12, bevel=0.0)]
         + [P.cylinder(0.062, 0.018, (0, 0.1, z), "accent" if i % 2 else "glow_white", verts=14, bevel=0.0) for i, z in enumerate((0.3, 0.328, 0.356))])
    tier(root, 3, [P.cylinder(0.046, 0.02, (x, -0.385, 0.13), "glow_white", axis="Y", verts=12, bevel=0.0) for x in (-0.07, 0.07)]
         + [P.box((0.19, 0.05, 0.03), (0, -0.2, 0.16), "accent", bevel=0.006)], moving=True)
    return root


def spinning_blade():
    root = K.root("WP_SpinningBlade")
    s = []
    mount(s, 0.3, 0.24)
    # Yellow faceted pedestal
    s.append(P.loft([(-0.08, [(-0.14, 0.05), (0.14, 0.05), (0.11, 0.16), (-0.11, 0.16)]),
                     (0.08, [(-0.14, 0.05), (0.14, 0.05), (0.11, 0.16), (-0.11, 0.16)])], "hazard", bevel=0.01, name="Pedestal"))
    s.append(P.box((0.12, 0.1, 0.06), (0, 0, 0.18), "secondary", bevel=0.01))
    K.finish_robot(root, s, "Base")
    # Disc facing forward: dark face, yellow sun rays, chrome rim and dome hub; spins about the forward axis
    c = (0, -0.06, 0.42)
    disc = [P.cylinder(0.26, 0.04, c, "secondary", axis="Y", verts=28, bevel=0.0)]
    disc.append(P.cylinder(0.27, 0.035, c, "accent", axis="Y", verts=28, bevel=0.006))
    disc.append(P.cylinder(0.235, 0.05, c, "secondary", axis="Y", verts=28, bevel=0.0))
    # Eight yellow sun rays painted on the front face, pointing outwards
    face_y = c[1] - 0.027
    for i in range(8):
        a = i / 8 * math.tau
        def at(r, off):
            return (c[0] + math.cos(a) * r - math.sin(a) * off, c[2] + math.sin(a) * r + math.cos(a) * off)
        tri = [at(0.12, -0.04), at(0.12, 0.04), at(0.21, 0.0)]
        verts = [(x, face_y, z) for x, z in tri] + [(x, face_y + 0.006, z) for x, z in tri]
        faces = [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)]
        mesh = bpy.data.meshes.new("Ray")
        mesh.from_pydata(verts, [], faces)
        mesh.update()
        bm = bmesh.new()                       # faces must point outwards: Unity hides back faces (Blender draws both)
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
        ray = bpy.data.objects.new("Ray", mesh)
        bpy.context.collection.objects.link(ray)
        disc.append(P._finish(ray, "hazard", 0.0))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=7, radius=0.07, location=(c[0], c[1] - 0.03, c[2]))
    hub = bpy.context.active_object
    disc.append(P._finish(hub, "accent", 0.0, name="Hub"))
    for o in disc:  # bake transforms so the join keeps every piece in place
        bpy.context.view_layer.objects.active = o
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o], selected_editable_objects=[o]):
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    P.join_into(disc[0], disc[1:])
    P.set_origin(disc[0], c)
    disc[0].name = disc[0].data.name = "SPIN_Disc"
    disc[0].parent = root
    tier(root, 1, [P.box((0.024, 0.15, 0.11), (side * 0.15, 0, 0.1), "hazard", bevel=0.006) for side in (1, -1)]
         + [P.bolt((side * 0.165, y, z), axis="X", radius=0.012) for side in (1, -1) for y in (-0.05, 0.05) for z in (0.07, 0.13)])
    tier(root, 2, [P.box((0.05, 0.05, 0.28), (side * 0.11, 0.04, 0.3), "accent", bevel=0.006) for side in (1, -1)]
         + [P.box((0.27, 0.05, 0.05), (0, 0.04, 0.43), "accent", bevel=0.006), P.box((0.2, 0.012, 0.02), (0, 0.07, 0.43), "glow_white", bevel=0.0),
            P.box((0.2, 0.014, 0.03), (0, -0.087, 0.085), "glow_white", bevel=0.0)])
    arch = [P.box((0.15, 0.1, 0.02), (0, c[1], c[2] + 0.31), "hazard", bevel=0.0)]
    for deg in (30, 60, 120, 150):
        a = math.radians(deg)
        arch.append(P.box((0.15, 0.1, 0.02), (math.cos(a) * 0.31, c[1], c[2] + math.sin(a) * 0.31), "hazard", bevel=0.0, rot=(0, math.pi / 2 - a, 0)))
    arch.append(P.box((0.1, 0.012, 0.012), (0, c[1] - 0.055, c[2] + 0.31), "glow_white", bevel=0.0))
    # The arch stands on two posts tied to the pedestal by a cross-beam
    arch.extend(P.box((0.03, 0.06, 0.42), (side * 0.29, 0.0, 0.37), "accent", bevel=0.0) for side in (1, -1))
    arch.append(P.box((0.6, 0.06, 0.04), (0, 0.0, 0.17), "accent", bevel=0.0))
    tier(root, 3, arch)
    return root


def shield_front():
    """Front Shield for a 1 m robot: an angled, bolted steel plate with hazard bands, centred on its own origin."""
    root = K.root("SH_FrontShield")
    s = [K.prism([(-0.06, 0.0), (0.04, 0.0), (0.04, 0.42), (-0.02, 0.44)], -0.7, 0.7, "metal", bevel=0.02, name="Plate")]
    for x in (-0.55, 0.55):
        s.append(P.box((0.22, 0.03, 0.42), (x, -0.065, 0.21), "hazard", bevel=0.008))
        s.extend(K.chevrons((x, -0.082, 0.21), 0.38, 0.2, axis="X", count=4, depth=0.006) if False else [])
    s.extend(K.chevrons((0, -0.068, 0.36), 0.8, 0.06, axis="X", count=7, depth=0.006))
    for x in (-0.36, -0.12, 0.12, 0.36):
        for z in (0.1, 0.26):
            s.append(P.bolt((x, -0.068, z), axis="Y", radius=0.018))
    K.finish_robot(root, s, "Plate")
    return root


def shield_wrap():
    """Wrap Armour for a 1 m robot: a side skirt (left side; the game mirrors it) and a rear plate, two separate meshes."""
    root = K.root("SH_WrapArmour")
    side = [K.prism([(-0.62, 0.0), (0.62, 0.0), (0.66, 0.3), (-0.58, 0.32)], 0.0, 0.05, "metal", bevel=0.012, name="Skirt")]
    side.extend(K.stripes((0.055, 0.0, 0.16), (1.0, 0.22), "X", count=5, width=0.05, angle=35))
    for y in (-0.5, -0.17, 0.17, 0.5):
        side.append(P.bolt((0.055, y, 0.26), axis="X", radius=0.016))
    P.join_into(side[0], side[1:])
    side[0].name = side[0].data.name = "Side"
    side[0].parent = root
    rear = [K.prism([(0.0, 0.0), (0.05, 0.0), (0.05, 0.36), (0.0, 0.34)], -0.64, 0.64, "metal", bevel=0.012, name="Rear")]
    rear.extend(K.chevrons((0, 0.055, 0.28), 1.1, 0.06, axis="X", count=9, depth=0.006))
    P.join_into(rear[0], rear[1:])
    rear[0].name = rear[0].data.name = "Rear"
    rear[0].parent = root
    return root


def main():
    for name, folder, fn in (("WP_SledgeHammer", "SledgeHammer", sledge_hammer), ("WP_Flamethrower", "Flamethrower", flamethrower),
                             ("WP_Chainsaw", "Chainsaw", chainsaw), ("WP_ElectricShocker", "ElectricShocker", electric_shocker),
                             ("WP_SpinningBlade", "SpinningBlade", spinning_blade)):
        robot_common.run(name, folder, fn, height=0.35, distance=2.0, subtitle="Add-on weapon", category="Weapons", budget=WEAPON_TRIS)
    for name, folder, fn in (("SH_FrontShield", "FrontShield", shield_front), ("SH_WrapArmour", "WrapArmour", shield_wrap)):
        robot_common.run(name, folder, fn, height=0.35, distance=2.6, subtitle="Shield (designed to match; owner art pending)", category="Shields", budget=SHIELD_TRIS)


if __name__ == "__main__":
    main()
