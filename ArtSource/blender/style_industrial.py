"""
Style frame for the chosen art direction: INDUSTRIAL STREET.
Realistic industrial machinery and arena materials (worn paint, bare-steel edges, scuffed plate floors,
hazard stripes, rigging), with street-art branding (graffiti logo, tags, bold team colours) and energetic
effects (sparks, flame jets, haze). All designs are original.

Run headless (Cycles on the GPU):
  blender -b --factory-startup -P ArtSource/blender/style_industrial.py -- --out <repo root> [--quick]

Writes ArtSource/out/StyleIndustrial/: arena.png (gameplay camera), hero.png (close-up),
portrait_blue.png and portrait_red.png (HUD portraits).
"""
import math
import os
import random
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
import parts as P  # noqa: E402
import build_robot_bolt  # noqa: E402
import build_robot_anvil  # noqa: E402
import robot_common  # noqa: E402
import weapons  # noqa: E402

BLUE = (0.0, 0.09, 0.78)      # player corner, deep saturated blue
RED = (0.72, 0.012, 0.008)    # opponent corner, deep saturated red
HAZARD_YELLOW = (0.95, 0.68, 0.02)
HALF = 10.0                   # arena half size, matches the simulation
QUICK = "--quick" in sys.argv

REPO = robot_common.repo_root()
GRAFFITI = os.path.join(REPO, "ArtSource", "out", "Graffiti")
OUT = os.path.join(REPO, "ArtSource", "out", "StyleIndustrial")
rng = random.Random(42)

# ------------------------------------------------------------------ node helpers


def sock(sockets, name):
    """Socket by name, preferring enabled ones (Mix nodes have several sockets with the same name)."""
    found = [s for s in sockets if s.name == name]
    for s in found:
        if getattr(s, "enabled", True):
            return s
    return found[0]


def new_mat(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    return m, m.node_tree, m.node_tree.nodes.get("Principled BSDF")


def link(nt, a, b):
    nt.links.new(a, b)


def mix_rgb(nt, fac, a, b):
    mx = nt.nodes.new("ShaderNodeMix")
    mx.data_type = "RGBA"
    link(nt, fac, sock(mx.inputs, "Factor"))
    for name, val in (("A", a), ("B", b)):
        s = sock(mx.inputs, name)
        if isinstance(val, tuple):
            s.default_value = (*val[:3], 1)
        else:
            link(nt, val, s)
    return sock(mx.outputs, "Result")


def ramp(nt, fac, p0, p1, c0=(0, 0, 0), c1=(1, 1, 1)):
    r = nt.nodes.new("ShaderNodeValToRGB")
    r.color_ramp.elements[0].position, r.color_ramp.elements[1].position = p0, p1
    r.color_ramp.elements[0].color = (*c0, 1)
    r.color_ramp.elements[1].color = (*c1, 1)
    link(nt, fac, r.inputs["Fac"])
    return r.outputs["Color"]


def noise(nt, scale, detail=6.0, coord="Object", rough=0.6):
    n = nt.nodes.new("ShaderNodeTexNoise")
    n.inputs["Scale"].default_value = scale
    n.inputs["Detail"].default_value = detail
    n.inputs["Roughness"].default_value = rough
    tc = nt.nodes.new("ShaderNodeTexCoord")
    link(nt, tc.outputs[coord], n.inputs["Vector"])
    return n.outputs["Fac"]


def math_node(nt, op, a, b=None, clamp=True):
    m = nt.nodes.new("ShaderNodeMath")
    m.operation = op
    m.use_clamp = clamp
    for i, v in enumerate((a, b)):
        if v is None:
            continue
        if isinstance(v, (int, float)):
            m.inputs[i].default_value = v
        else:
            link(nt, v, m.inputs[i])
    return m.outputs[0]

# ------------------------------------------------------------------ realistic worn materials


def worn_paint(name, color, wear=1.0, metallic=0.15, rough=0.42, scratches=True, coat=0.0, panels=False, dents=0.0):
    """Painted steel: paint chips off on edges and in noisy patches to bare metal, grime in cavities,
    fine scratches. Optional glossy clear coat (lost where chipped), panel seams and dents.
    Edge wear compares bevel and face normals (works on low-poly); cavity grime uses ambient occlusion."""
    m, nt, b = new_mat(name)
    # Edge detection that works on low-poly meshes: where the rounded (bevel) normal departs from the
    # true face normal, we are on an edge. Paint chips there first.
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    bev_e = nt.nodes.new("ShaderNodeBevel")
    bev_e.inputs["Radius"].default_value = 0.025
    dot = nt.nodes.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    link(nt, bev_e.outputs["Normal"], dot.inputs[0])
    link(nt, geo.outputs["Normal"], dot.inputs[1])
    edge_raw = math_node(nt, "SUBTRACT", 1.0, sock(dot.outputs, "Value"))
    edge = ramp(nt, math_node(nt, "ADD", edge_raw, math_node(nt, "MULTIPLY", noise(nt, 30, 4), 0.06)), 0.03, 0.09)
    patches = ramp(nt, noise(nt, 5.0, 10, rough=0.7), 0.64, 0.7)
    chip = math_node(nt, "MULTIPLY", math_node(nt, "ADD", math_node(nt, "MULTIPLY", edge, 0.9), math_node(nt, "MULTIPLY", patches, 0.7)), wear)
    bare = (0.78, 0.79, 0.8)
    primer = (0.07, 0.07, 0.075)
    # Chipped patches expose dark primer; only the sharpest edges wear through to bright steel.
    # (Silver mixed into red averages to pink; dark primer keeps team colours deep, as on real robots.)
    col = mix_rgb(nt, math_node(nt, "MULTIPLY", patches, 0.8 * wear), color, primer)
    col = mix_rgb(nt, math_node(nt, "MULTIPLY", edge, 0.9 * wear), col, bare)
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = 0.15
    grime = ramp(nt, ao.outputs["AO"], 0.2, 0.85, (0.25, 0.22, 0.2), (1, 1, 1))
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = "RGBA"
    mul.blend_type = "MULTIPLY"
    sock(mul.inputs, "Factor").default_value = 0.9 * min(1.0, wear + 0.3)
    link(nt, col, sock(mul.inputs, "A"))
    link(nt, grime, sock(mul.inputs, "B"))
    final = sock(mul.outputs, "Result")
    if scratches:
        tc = nt.nodes.new("ShaderNodeTexCoord")
        for ang in (0.6, -0.4):
            mp = nt.nodes.new("ShaderNodeMapping")
            mp.inputs["Rotation"].default_value = (0.3, 0.2, ang)
            mp.inputs["Scale"].default_value = (2, 90, 2)
            link(nt, tc.outputs["Object"], mp.inputs["Vector"])
            sn = nt.nodes.new("ShaderNodeTexNoise")
            sn.inputs["Scale"].default_value = 4
            sn.inputs["Detail"].default_value = 1
            link(nt, mp.outputs["Vector"], sn.inputs["Vector"])
            sc = math_node(nt, "MULTIPLY", ramp(nt, sn.outputs["Fac"], 0.74, 0.75), 0.55 * wear)
            final = mix_rgb(nt, sc, final, (0.8, 0.8, 0.82))
        # Dense fine scratches and chips everywhere, like a robot that has been through many fights
        for sc_scale, ang in ((7.0, 1.1), (11.0, -0.2), (16.0, 0.5)):
            mp2 = nt.nodes.new("ShaderNodeMapping")
            mp2.inputs["Rotation"].default_value = (0.2, 0.4, ang)
            mp2.inputs["Scale"].default_value = (1.5, 40, 1.5)
            link(nt, tc.outputs["Object"], mp2.inputs["Vector"])
            sn2 = nt.nodes.new("ShaderNodeTexNoise")
            sn2.inputs["Scale"].default_value = sc_scale
            sn2.inputs["Detail"].default_value = 2
            link(nt, mp2.outputs["Vector"], sn2.inputs["Vector"])
            fine = math_node(nt, "MULTIPLY", ramp(nt, sn2.outputs["Fac"], 0.772, 0.78), 0.35 * wear)
            final = mix_rgb(nt, fine, final, (0.85, 0.85, 0.87))
    normal_out = None
    bevel = nt.nodes.new("ShaderNodeBevel")
    bevel.inputs["Radius"].default_value = 0.012
    normal_out = bevel.outputs["Normal"]
    if panels:
        # Panel seams: a 0.4 m grid of thin dark lines with a slight groove
        tcp = nt.nodes.new("ShaderNodeTexCoord")
        brick = nt.nodes.new("ShaderNodeTexBrick")
        brick.offset = 0.5
        brick.inputs["Scale"].default_value = 1.4
        brick.inputs["Mortar Size"].default_value = 0.008
        brick.inputs["Brick Width"].default_value = 1.0
        brick.inputs["Row Height"].default_value = 0.6
        link(nt, tcp.outputs["Object"], brick.inputs["Vector"])
        seam = brick.outputs["Fac"]  # 1 on the seam lines (mortar), 0 on panels
        final = mix_rgb(nt, math_node(nt, "MULTIPLY", seam, 0.45), final, (0.02, 0.02, 0.025))
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.6
        bump.inputs["Distance"].default_value = 0.004
        link(nt, math_node(nt, "SUBTRACT", 1.0, seam), bump.inputs["Height"])  # seams are grooves
        link(nt, normal_out, bump.inputs["Normal"])
        normal_out = bump.outputs["Normal"]
    if dents > 0:
        dn = nt.nodes.new("ShaderNodeBump")
        dn.inputs["Strength"].default_value = dents
        dn.inputs["Distance"].default_value = 0.02
        link(nt, noise(nt, 2.2, 3), dn.inputs["Height"])
        link(nt, normal_out, dn.inputs["Normal"])
        normal_out = dn.outputs["Normal"]
    link(nt, final, b.inputs["Base Color"])
    link(nt, math_node(nt, "ADD", math_node(nt, "MULTIPLY", chip, 0.85), metallic), b.inputs["Metallic"])
    rough_n = math_node(nt, "ADD", math_node(nt, "MULTIPLY", noise(nt, 12, 4), 0.25), rough - 0.1)
    link(nt, rough_n, b.inputs["Roughness"])
    if coat > 0:
        # Glossy clear coat like race paint; gone where the paint is chipped
        link(nt, math_node(nt, "MULTIPLY", math_node(nt, "SUBTRACT", 1.0, chip), coat), b.inputs["Coat Weight"])
        b.inputs["Coat Roughness"].default_value = 0.28  # soft sheen: a mirror coat reflects the white overhead panels and turns red pink
    link(nt, normal_out, b.inputs["Normal"])
    return m


def steel(name, tint=(0.55, 0.56, 0.58), rough=0.35, rust=0.0):
    m, nt, b = new_mat(name)
    base = mix_rgb(nt, ramp(nt, noise(nt, 6, 8), 0.4, 0.75), tint, tuple(c * 0.75 for c in tint))
    if rust > 0:
        ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
        ao.inputs["Distance"].default_value = 0.2
        r = math_node(nt, "MULTIPLY", ramp(nt, ao.outputs["AO"], 0.5, 0.2), rust)
        base = mix_rgb(nt, r, base, (0.25, 0.11, 0.05))
    link(nt, base, b.inputs["Base Color"])
    b.inputs["Metallic"].default_value = 1.0
    link(nt, math_node(nt, "ADD", math_node(nt, "MULTIPLY", noise(nt, 20, 6), 0.2), rough - 0.1), b.inputs["Roughness"])
    return m


def emissive(name, color, strength):
    m, nt, b = new_mat(name)
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Emission Color"].default_value = (*color, 1)
    b.inputs["Emission Strength"].default_value = strength
    return m


def image_decal_mat(name, path, erosion=0.35, rough=0.55, traffic=False):
    """Sprayed decal: image colour with alpha, broken up by noise so it reads as paint on metal."""
    m, nt, b = new_mat(name)
    tex = nt.nodes.new("ShaderNodeTexImage")
    img = bpy.data.images.load(path)
    img.alpha_mode = "STRAIGHT"
    tex.image = img
    link(nt, tex.outputs["Color"], b.inputs["Base Color"])
    erode = ramp(nt, noise(nt, 9, 12, coord="Object"), erosion - 0.1, erosion + 0.1)
    alpha = math_node(nt, "MULTIPLY", tex.outputs["Alpha"], erode)
    if traffic:
        # Worn away where robots drive: big soft patches plus tyre arcs
        worn = ramp(nt, noise(nt, 0.9, 5), 0.18, 0.4)
        arcs = nt.nodes.new("ShaderNodeTexWave")
        arcs.wave_type = "RINGS"
        arcs.inputs["Scale"].default_value = 0.5
        arcs.inputs["Distortion"].default_value = 5
        tca = nt.nodes.new("ShaderNodeTexCoord")
        link(nt, tca.outputs["Object"], arcs.inputs["Vector"])
        arc_mask = ramp(nt, arcs.outputs["Fac"], 0.88, 0.96, (1, 1, 1), (0.6, 0.6, 0.6))
        alpha = math_node(nt, "MULTIPLY", math_node(nt, "MULTIPLY", alpha, worn), arc_mask)
    link(nt, alpha, b.inputs["Alpha"])
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = 0.0
    return m


def tiled_image_mat(name, path, tile_m, rough=0.5, wear=True):
    m, nt, b = new_mat(name)
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(path)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1 / tile_m, 1 / tile_m, 1)
    link(nt, tc.outputs["Object"], mp.inputs["Vector"])
    link(nt, mp.outputs["Vector"], tex.inputs["Vector"])
    col = tex.outputs["Color"]
    if wear:
        col = mix_rgb(nt, ramp(nt, noise(nt, 2.5, 8), 0.55, 0.8), col, (0.12, 0.11, 0.1))
    link(nt, col, b.inputs["Base Color"])
    link(nt, math_node(nt, "ADD", math_node(nt, "MULTIPLY", noise(nt, 8, 4), 0.3), rough - 0.15), b.inputs["Roughness"])
    b.inputs["Metallic"].default_value = 0.3
    return m


def floor_plate_mat():
    """Scuffed steel floor plates, 2 m, with weld seams, polish scuffs, scratches and oil stains."""
    m, nt, b = new_mat("_FloorPlates")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    brick = nt.nodes.new("ShaderNodeTexBrick")
    brick.offset = 0.0
    brick.squash = 1.0
    brick.inputs["Scale"].default_value = 0.5
    brick.inputs["Mortar Size"].default_value = 0.012
    brick.inputs["Mortar Smooth"].default_value = 0.2
    brick.inputs["Brick Width"].default_value = 1.0
    brick.inputs["Row Height"].default_value = 1.0
    brick.inputs["Color1"].default_value = (0.13, 0.133, 0.137, 1)
    brick.inputs["Color2"].default_value = (0.105, 0.108, 0.112, 1)
    brick.inputs["Mortar"].default_value = (0.04, 0.04, 0.045, 1)
    link(nt, tc.outputs["Object"], brick.inputs["Vector"])
    col = brick.outputs["Color"]
    col = mix_rgb(nt, ramp(nt, noise(nt, 2.0, 10), 0.55, 0.8), col, (0.24, 0.245, 0.25))          # polish scuffs
    col = mix_rgb(nt, ramp(nt, noise(nt, 0.6, 6), 0.52, 0.7), col, (0.035, 0.032, 0.03))        # oil stains
    col = mix_rgb(nt, math_node(nt, "MULTIPLY", ramp(nt, noise(nt, 9.0, 12, rough=0.75), 0.3, 0.7), 0.35), col, (0.2, 0.2, 0.19))  # concrete-like mottling
    # Fine linear scratches: noise stretched along one axis, in two crossing directions
    for ang in (0.35, -0.9):
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Rotation"].default_value = (0, 0, ang)
        mp.inputs["Scale"].default_value = (0.6, 60, 1)
        link(nt, tc.outputs["Object"], mp.inputs["Vector"])
        sn = nt.nodes.new("ShaderNodeTexNoise")
        sn.inputs["Scale"].default_value = 3
        sn.inputs["Detail"].default_value = 2
        link(nt, mp.outputs["Vector"], sn.inputs["Vector"])
        scr = math_node(nt, "MULTIPLY", ramp(nt, sn.outputs["Fac"], 0.7, 0.74), 0.35)
        col = mix_rgb(nt, scr, col, (0.5, 0.51, 0.52))
    # Tyre skid marks: dark distorted arcs, broken up by noise
    skid = nt.nodes.new("ShaderNodeTexWave")
    skid.wave_type = "RINGS"
    skid.inputs["Scale"].default_value = 0.35
    skid.inputs["Distortion"].default_value = 6
    skid.inputs["Detail"].default_value = 2
    link(nt, tc.outputs["Object"], skid.inputs["Vector"])
    marks = math_node(nt, "MULTIPLY", ramp(nt, skid.outputs["Fac"], 0.82, 0.95), ramp(nt, noise(nt, 0.8, 4), 0.4, 0.6))
    col = mix_rgb(nt, math_node(nt, "MULTIPLY", marks, 0.9), col, (0.015, 0.014, 0.014))
    link(nt, col, b.inputs["Base Color"])
    b.inputs["Metallic"].default_value = 0.45
    link(nt, math_node(nt, "ADD", math_node(nt, "MULTIPLY", noise(nt, 5, 8), 0.35), 0.42), b.inputs["Roughness"])
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.5
    bump.inputs["Distance"].default_value = 0.01
    link(nt, brick.outputs["Fac"], bump.inputs["Height"])
    link(nt, bump.outputs["Normal"], b.inputs["Normal"])
    return m

# ------------------------------------------------------------------ geometry helpers


def obj_from_ops(op, mat, name, **kw):
    op(**kw)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.clear()
    o.data.materials.append(mat)
    return o


def cube(loc, size, mat, name="_Box", rot=(0, 0, 0)):
    o = obj_from_ops(bpy.ops.mesh.primitive_cube_add, mat, name, size=1, location=loc, rotation=rot)
    o.scale = size
    return o


def plane(loc, size, mat, name="_Plane", rot=(0, 0, 0)):
    o = obj_from_ops(bpy.ops.mesh.primitive_plane_add, mat, name, size=1, location=loc, rotation=rot)
    o.scale = (size[0], size[1], 1)
    return o


def cyl(loc, r, depth, mat, name="_Cyl", rot=(0, 0, 0), verts=12):
    return obj_from_ops(bpy.ops.mesh.primitive_cylinder_add, mat, name, vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)


def saw_blade(name, radius, teeth, thickness, mat):
    """Circular saw: toothed disc, built from a zig-zag outline and solidified."""
    verts = []
    for i in range(teeth * 2):
        a = math.tau * i / (teeth * 2)
        r = radius if i % 2 == 0 else radius * 0.86
        a += 0.04 if i % 2 == 0 else 0
        verts.append((math.cos(a) * r, math.sin(a) * r, 0))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], [list(range(len(verts)))])
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat)
    s = o.modifiers.new("Solid", "SOLIDIFY")
    s.thickness = thickness
    return o

# ------------------------------------------------------------------ robots


def restyle_robot(root, team_rgb, tag_path, suffix):
    mats = {
        "M_Primary": worn_paint(f"Paint_{suffix}", team_rgb, wear=0.9, coat=0.45, panels=True, dents=0.12),
        "M_Secondary": worn_paint(f"Dark_{suffix}", (0.035, 0.037, 0.042), wear=0.6, metallic=0.3, rough=0.5),
        "M_Accent": steel(f"Accent_{suffix}", (0.8, 0.81, 0.83), 0.12),
        "M_Metal": steel(f"Metal_{suffix}", (0.5, 0.5, 0.52), 0.38, rust=0.6),
        "M_Rubber": worn_paint(f"Rubber_{suffix}", (0.02, 0.02, 0.022), wear=0.0, metallic=0.0, rough=0.85, scratches=False),
        "M_Hazard": worn_paint(f"Hazard_{suffix}", HAZARD_YELLOW, wear=1.2),
        "M_Light": emissive(f"LED_{suffix}", tuple(min(1, c * 1.2 + 0.15) for c in team_rgb), 25),
    }
    for o in [root] + list(root.children_recursive):
        if o.type != "MESH":
            continue
        for slot in o.material_slots:
            if slot.material and slot.material.name in mats:
                slot.material = mats[slot.material.name]
    return mats


def add_decal(parent, path, loc, size, rot, name):
    d = plane(loc, size, image_decal_mat(name + "_mat", path, erosion=0.18), name, rot=rot)
    d.parent = parent
    return d


def build_robots():
    bolt = build_robot_bolt.build()
    hammer = weapons.build_hammer(0.9)
    hammer.parent = bolt
    hammer.location = (0, -0.315, 0.9)
    arm = bpy.data.objects["Arm"]
    arm.rotation_euler = (math.radians(-38), 0, 0)  # mid-swing, coming down

    anvil = build_robot_anvil.build()
    spinner = weapons.build_spinner(1.15)
    spinner.parent = anvil
    spinner.location = (0, -0.4, 0.9)
    rotor = bpy.data.objects["Rotor"]
    rotor.rotation_euler = (0, 0, math.radians(28))

    restyle_robot(bolt, BLUE, None, "blue")
    restyle_robot(anvil, RED, None, "red")
    # Team-coloured underglow: makes each robot's side readable at a glance from the gameplay camera
    for root, col in ((bolt, (0.15, 0.4, 1.0)), (anvil, (1.0, 0.12, 0.05))):
        glow = light("_Underglow", "POINT", (0, 0, 0.08), 120, col, radius=0.5)
        glow.parent = root
    # Paint jobs: flames on Bolt's side armour (noses point forward, -Y) and across Anvil's deck plates;
    # the IC tag sprayed on Anvil's wedge. The left-side decal is mirrored so its flames also run backwards.
    fb, fr = os.path.join(GRAFFITI, "flames_blue.png"), os.path.join(GRAFFITI, "flames_red.png")
    add_decal(bolt, fb, (0.722, 0.0, 0.46), (-0.76, 0.28), (math.radians(90), 0, math.radians(90)), "_FlamesBoltL")
    add_decal(bolt, fb, (-0.722, 0.0, 0.46), (0.76, 0.28), (math.radians(90), 0, math.radians(-90)), "_FlamesBoltR")
    # Anvil's flames run along its two side skirts (top-facing), so the deck keeps its deep red
    add_decal(anvil, fr, (1.0, -0.02, 0.598), (1.6, 0.4), (0, 0, math.radians(-90)), "_FlamesAnvilL")
    add_decal(anvil, fr, (-1.0, -0.02, 0.598), (1.6, 0.4), (0, 0, math.radians(-90)), "_FlamesAnvilR")
    add_decal(anvil, os.path.join(GRAFFITI, "tag_ic.png"), (0.0, -1.2, 0.37), (0.95, 0.62), (math.radians(36.87), 0, 0), "_TagAnvilWedge")
    # Team LED strips along the lower body
    for root, col, strips in ((bolt, (0.2, 0.5, 1.0), [((0.662, 0, 0.17), (0.02, 1.0, 0.03)), ((-0.662, 0, 0.17), (0.02, 1.0, 0.03))]),
                              (anvil, (1.0, 0.15, 0.05), [((0.787, 0.05, 0.5), (0.02, 1.5, 0.03)), ((-0.787, 0.05, 0.5), (0.02, 1.5, 0.03))])):
        led_m = emissive(f"_Strip_{root.name}", col, 30)
        for loc, size in strips:
            st = cube(loc, size, led_m, "_LEDStrip")
            st.parent = root

    # Motion smear for the spinning bar: faint disc over its sweep
    smear_m, nt, b = new_mat("_Smear")
    b.inputs["Base Color"].default_value = (0.8, 0.8, 0.82, 1)
    b.inputs["Metallic"].default_value = 0.0
    b.inputs["Roughness"].default_value = 0.7
    b.inputs["Alpha"].default_value = 0.05
    sm = cyl((0, 0, 0.12), (1.15 + 0.6) * 0.86, 0.02, smear_m, "_SpinSmear", verts=48)
    sm.parent = spinner
    return bolt, anvil


def place(root, pos, toward):
    root.location = (pos[0], pos[1], 0)
    d = Vector(toward) - Vector(pos)
    root.rotation_euler = (0, 0, math.atan2(d.x, -d.y))

# ------------------------------------------------------------------ arena


def build_arena():
    floor = plane((0, 0, 0), (HALF * 2, HALF * 2), floor_plate_mat(), "_Floor")
    # Graffiti logo sprayed on the floor
    logo = os.path.join(GRAFFITI, "logo.png")
    import struct
    with open(logo, "rb") as fh:
        fh.read(16)
        w, h = struct.unpack(">II", fh.read(8))
    lw = 11.0
    plane((0.8, 2.4, 0.004), (lw, lw * h / w), image_decal_mat("_LogoFloor", logo, erosion=0.3, rough=0.6, traffic=True), "_LogoDecal",
          rot=(0, 0, math.radians(-4)))

    # Team corner markings (painted), player blue near camera-left, opponent red far-right
    blue_paint = worn_paint("_PaintBlue", BLUE, wear=1.2, metallic=0.0, rough=0.6, scratches=False)
    red_paint = worn_paint("_PaintRed", RED, wear=1.2, metallic=0.0, rough=0.6, scratches=False)
    for (cx, cy, sx, sy, mat) in ((-6.5, -6.5, 1, 1, blue_paint), (6.5, 6.5, -1, -1, red_paint)):
        cube((cx + sx * 1.2, cy, 0.003), (2.4, 0.14, 0.006), mat, "_Corner")
        cube((cx, cy + sy * 1.2, 0.003), (0.14, 2.4, 0.006), mat, "_Corner")
    cube((0, 0, 0.003), (HALF * 2 - 2.4, 0.12, 0.006), worn_paint("_PaintWhite", (0.8, 0.8, 0.8), wear=1.3, metallic=0, rough=0.6, scratches=False), "_CentreLine")

    # Lethal edge band: hazard stripes and retractable spikes (GDD 8.2)
    haz = tiled_image_mat("_HazardBand", os.path.join(GRAFFITI, "hazard_stripes.png"), 1.2)
    spike_m = steel("_SpikeSteel", (0.6, 0.6, 0.62), 0.25, rust=0.4)
    band = 1.2
    for (x, y, sx, sy) in ((0, HALF - band / 2, HALF * 2, band), (0, -HALF + band / 2, HALF * 2, band),
                           (HALF - band / 2, 0, band, HALF * 2 - band * 2), (-HALF + band / 2, 0, band, HALF * 2 - band * 2)):
        cube((x, y, 0.004), (sx, sy, 0.008), haz, "_Band")
    for i in range(-9, 10):
        for (x, y) in ((i, HALF - band / 2), (i, -HALF + band / 2), (HALF - band / 2, i), (-HALF + band / 2, i)):
            if abs(i) > 8.6:
                continue
            obj_from_ops(bpy.ops.mesh.primitive_cone_add, spike_m, "_Spike", vertices=6, radius1=0.09, depth=0.32, location=(x, y, 0.14))

    # Saw pits (floor hazard): recessed hatch, chevron frame, toothed blade rising out of a slot
    dark = steel("_PitDark", (0.05, 0.05, 0.055), 0.6)
    saw_m = steel("_SawSteel", (0.78, 0.79, 0.8), 0.18)
    for (px, py) in ((-6.0, 5.6), (6.2, -5.4)):
        cube((px, py, 0.002), (2.2, 2.2, 0.004), dark, "_PitFloor")
        for (dx, dy, sx, sy) in ((0, 1.15, 2.5, 0.2), (0, -1.15, 2.5, 0.2), (1.15, 0, 0.2, 2.5), (-1.15, 0, 0.2, 2.5)):
            cube((px + dx, py + dy, 0.01), (sx, sy, 0.02), haz, "_PitFrame")
        blade = saw_blade("_Saw", 1.05, 32, 0.05, saw_m)
        blade.location = (px, py, 0.3)
        blade.rotation_euler = (math.radians(90), 0, math.radians(20))
        cyl((px, py, 0.3), 0.2, 0.12, dark, "_SawHub", rot=(math.radians(90), 0, math.radians(20)))

    # Walls: chevron-painted steel barrier, team LED strip, chain-link fence on steel posts, red-lit corner posts
    chevron = tiled_image_mat("_BarrierChevron", os.path.join(GRAFFITI, "hazard_stripes.png"), 0.9, rough=0.45)
    fence_m, nt, b = new_mat("_ChainLink")
    tcf = nt.nodes.new("ShaderNodeTexCoord")
    mesh = nt.nodes.new("ShaderNodeTexBrick")
    mesh.offset = 0.5
    mesh.inputs["Scale"].default_value = 14.0
    mesh.inputs["Mortar Size"].default_value = 0.012
    mesh.inputs["Brick Width"].default_value = 0.5
    mesh.inputs["Row Height"].default_value = 0.5
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Rotation"].default_value = (0, math.radians(45), math.radians(45))
    link(nt, tcf.outputs["Object"], mp.inputs["Vector"])
    link(nt, mp.outputs["Vector"], mesh.inputs["Vector"])
    b.inputs["Base Color"].default_value = (0.45, 0.46, 0.48, 1)
    b.inputs["Metallic"].default_value = 1.0
    b.inputs["Roughness"].default_value = 0.35
    link(nt, mesh.outputs["Fac"], b.inputs["Alpha"])
    post_m = steel("_Posts", (0.35, 0.36, 0.38), 0.35, rust=0.5)
    led_blue = emissive("_LEDBlue", (0.15, 0.45, 1.0), 22)
    led_red = emissive("_LEDRed", (1.0, 0.12, 0.06), 22)
    for side in range(4):
        horiz = side < 2
        sgn = 1 if side % 2 == 0 else -1
        loc = (0, sgn * (HALF + 0.25), 0.55) if horiz else (sgn * (HALF + 0.25), 0, 0.55)
        size = (HALF * 2 + 1, 0.5, 1.1) if horiz else (0.5, HALF * 2 + 1, 1.1)
        cube(loc, size, chevron, "_Barrier")
        cube((loc[0], loc[1], 1.13), (size[0], size[1], 0.06), post_m, "_BarrierCap")
        led = led_red if sgn > 0 else led_blue
        led_loc = (loc[0], loc[1] - sgn * 0.26, 1.02) if horiz else (loc[0] - sgn * 0.26, loc[1], 1.02)
        cube(led_loc, (size[0] if horiz else 0.03, 0.03 if horiz else size[1], 0.05), led, "_LED")
        cube((loc[0], loc[1], 2.5), (size[0], 0.02, 2.6) if horiz else (0.02, size[1], 2.6), fence_m, "_Fence")
        for k in range(-5, 6):
            p_ = (k * 2.0, loc[1], 2.4) if horiz else (loc[0], k * 2.0, 2.4)
            cyl(p_, 0.06, 2.6, post_m, "_Post", verts=10)
        for z in (1.6, 2.6, 3.75):
            r = (loc[0], loc[1], z)
            cyl(r, 0.04, HALF * 2 + 1, post_m, "_Rail", rot=(0, math.radians(90), 0) if horiz else (math.radians(90), 0, 0), verts=8)
    for (cx, cy) in ((-HALF - 0.3, -HALF - 0.3), (HALF + 0.3, -HALF - 0.3), (-HALF - 0.3, HALF + 0.3), (HALF + 0.3, HALF + 0.3)):
        cube((cx, cy, 2.0), (0.5, 0.5, 4.0), post_m, "_CornerPost")
        for face in ((0.26, 0), (-0.26, 0), (0, 0.26), (0, -0.26)):
            cube((cx + face[0], cy + face[1], 2.0), (0.04 if face[0] else 0.12, 0.12 if face[0] else 0.04, 3.6), led_red, "_CornerLED")

    build_crowd()

    # Debris from earlier fights: bolts, plate shards and scraps scattered on the floor
    scrap_m = steel("_Scrap", (0.3, 0.3, 0.31), 0.45, rust=0.2)
    for _ in range(70):
        x, y = rng.uniform(-HALF + 1.5, HALF - 1.5), rng.uniform(-HALF + 1.5, HALF - 1.5)
        if math.hypot(x + 0.2, y + 2.2) < 2.6:
            continue  # keep the fighting robots clear
        sz = rng.uniform(0.025, 0.09)
        cube((x, y, sz * 0.15), (sz, sz * rng.uniform(0.3, 1.0), sz * 0.25), scrap_m, "_Debris",
             rot=(0, 0, rng.uniform(0, math.pi)))

    # Flame jets along the far wall: volumetric fire in a tapered cone (soft, glowing, no hard cores)
    flame_m = bpy.data.materials.new("_FlameVolume")
    flame_m.use_nodes = True
    nt = flame_m.node_tree
    nt.nodes.remove(nt.nodes.get("Principled BSDF"))
    vol = nt.nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Density"].default_value = 0.0
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    link(nt, tc.outputs["Generated"], sep.inputs["Vector"])
    height = sep.outputs["Z"]
    turb = ramp(nt, noise(nt, 2.8, 8, coord="Object", rough=0.65), 0.38, 0.72)
    core = math_node(nt, "MULTIPLY", math_node(nt, "POWER", math_node(nt, "SUBTRACT", 1.0, height), 1.6), turb)
    link(nt, math_node(nt, "MULTIPLY", core, 8.0, clamp=False), vol.inputs["Emission Strength"])
    fire = ramp(nt, height, 0.0, 0.7, (1.0, 0.45, 0.06), (0.8, 0.05, 0.0))
    link(nt, fire, vol.inputs["Emission Color"])
    link(nt, vol.outputs[0], nt.nodes.get("Material Output").inputs["Volume"])
    for x in (-6.5, -3.5, 0.5, 3.5, 6.5, 8.8):
        f = obj_from_ops(bpy.ops.mesh.primitive_cone_add, flame_m, "_FlameJet", vertices=20, radius1=0.6, radius2=0.1,
                         depth=3.2, location=(x, HALF - 0.45, 2.75))
        scorch_m, snt, sb = new_mat("_Scorch")
        sb.inputs["Base Color"].default_value = (0.01, 0.008, 0.006, 1)
        sb.inputs["Roughness"].default_value = 0.9
        # Round, ragged scorch: radial falloff times noise
        sgrad = snt.nodes.new("ShaderNodeTexGradient")
        sgrad.gradient_type = "SPHERICAL"
        stc = snt.nodes.new("ShaderNodeTexCoord")
        smp = snt.nodes.new("ShaderNodeMapping")
        smp.inputs["Scale"].default_value = (2.0, 2.0, 2.0)
        link(snt, stc.outputs["Object"], smp.inputs["Vector"])
        link(snt, smp.outputs["Vector"], sgrad.inputs["Vector"])
        radial = ramp(snt, sgrad.outputs["Fac"], 0.0, 0.6)
        link(snt, math_node(snt, "MULTIPLY", radial, ramp(snt, noise(snt, 3.0, 6), 0.3, 0.7)), sb.inputs["Alpha"])
        plane((x, HALF - 1.6, 0.005), (1.8, 1.6), scorch_m, "_ScorchMark")
        cyl((x, HALF - 0.45, 1.1), 0.12, 0.2, post_m, "_Nozzle")
        light("_FireLight", "POINT", (x, HALF - 1.2, 1.8), 350, (1.0, 0.42, 0.1), radius=0.4)

    # Lighting rig: corner truss towers, overhead truss, spotlights and fixtures
    truss_m = steel("_Truss", (0.55, 0.56, 0.58), 0.3)
    lens_m = emissive("_Lens", (1.0, 0.97, 0.9), 60)
    for (tx, ty) in ((-HALF - 1.5, -HALF - 1.5), (HALF + 1.5, -HALF - 1.5), (-HALF - 1.5, HALF + 1.5), (HALF + 1.5, HALF + 1.5)):
        tower(tx, ty, 9.0, truss_m)
    for y in (-4.0, 4.0):
        overhead(y, 9.0, truss_m)
        for x in (-7, -2.5, 2.5, 7):
            target = (x * 0.35, y * 0.3 - 1.0, 0)
            spot("_Spot", (x, y, 8.7), target, 520, (1.0, 0.96, 0.9))
            fixture = cyl((x, y, 8.75), 0.2, 0.35, post_m, "_Fixture")
            fixture.rotation_euler = (Vector(target) - Vector((x, y, 8.75))).to_track_quat("-Z", "Y").to_euler()
            lensd = cyl((x, y, 8.57), 0.17, 0.02, lens_m, "_LensDisc")
            lensd.rotation_euler = fixture.rotation_euler
    # Stadium wash: big soft overhead panels so the whole floor is lit, as at a televised event
    for (ax, ay) in ((-5, -4.5), (5, -4.5), (-5, 4.5), (5, 4.5)):
        wash = light("_Wash", "AREA", (ax, ay, 8.4), 360, (1.0, 0.98, 0.95))
        wash.data.size = 6.0
        wash.rotation_euler = (0, 0, 0)
    # Coloured rims from the corners
    spot("_RimBlue", (-HALF - 1, -HALF - 1, 7), (-2, -2, 0), 3500, (0.2, 0.45, 1.0), size=40)
    spot("_RimRed", (HALF + 1, HALF + 1, 7), (2, 2, 0), 3500, (1.0, 0.15, 0.08), size=40)


def build_crowd():
    """3D crowd: three low-poly fan poses as linked duplicates (shared meshes, cheap to render) on stepped
    concrete stands. Shirt and skin colours vary per person through Object Info > Random."""
    shirt_m, nt, b = new_mat("_CrowdShirt")
    oi = nt.nodes.new("ShaderNodeObjectInfo")
    cr = nt.nodes.new("ShaderNodeValToRGB")
    cr.color_ramp.interpolation = "CONSTANT"
    palette = [(0.02, 0.1, 0.7), (0.65, 0.02, 0.01), (0.8, 0.8, 0.8), (0.02, 0.02, 0.025), (0.25, 0.25, 0.27),
               (0.85, 0.55, 0.0), (0.04, 0.2, 0.9), (0.75, 0.04, 0.02), (0.1, 0.1, 0.12), (0.5, 0.5, 0.55)]
    els = cr.color_ramp.elements
    els[0].color = (*palette[0], 1)
    els[1].position = 1.0 / len(palette)
    els[1].color = (*palette[1], 1)
    for i, c in enumerate(palette[2:], start=2):
        e = els.new(i / len(palette))
        e.color = (*c, 1)
    link(nt, oi.outputs["Random"], cr.inputs["Fac"])
    link(nt, cr.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.85
    skin_m, nt2, b2 = new_mat("_CrowdSkin")
    oi2 = nt2.nodes.new("ShaderNodeObjectInfo")
    link(nt2, ramp(nt2, oi2.outputs["Random"], 0.0, 1.0, (0.75, 0.52, 0.38), (0.22, 0.13, 0.08)), b2.inputs["Base Color"])
    b2.inputs["Roughness"].default_value = 0.6

    def person(name, arms):
        parts = []
        torso = obj_from_ops(bpy.ops.mesh.primitive_cube_add, shirt_m, name, size=1, location=(0, 0, 0.55))
        torso.scale = (0.44, 0.26, 0.6)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        head = obj_from_ops(bpy.ops.mesh.primitive_uv_sphere_add, skin_m, "_h", segments=10, ring_count=6, radius=0.12, location=(0, 0, 0.98))
        parts.append(head)
        for side, up in arms:
            if up:
                arm = obj_from_ops(bpy.ops.mesh.primitive_cylinder_add, shirt_m, "_a", vertices=6, radius=0.05, depth=0.6,
                                   location=(side * 0.26, 0, 1.15), rotation=(0, side * math.radians(15), 0))
            else:
                arm = obj_from_ops(bpy.ops.mesh.primitive_cylinder_add, shirt_m, "_a", vertices=6, radius=0.05, depth=0.55,
                                   location=(side * 0.26, 0, 0.55))
            parts.append(arm)
        with bpy.context.temp_override(active_object=torso, object=torso, selected_objects=[torso] + parts,
                                       selected_editable_objects=[torso] + parts):
            bpy.ops.object.join()
        torso.location = (0, -100, -100)  # prototypes live out of view
        return torso

    protos = [person("_FanA", [(-1, False), (1, False)]), person("_FanB", [(-1, False), (1, True)]),
              person("_FanC", [(-1, True), (1, True)])]
    weights = [0.7, 0.2, 0.1]
    concrete = worn_paint("_StandConcrete", (0.16, 0.16, 0.17), wear=0.0, metallic=0.0, rough=0.9, scratches=False)
    rows = 9
    for side in range(3):  # far side, right, left
        for r in range(rows):
            dist = HALF + 1.4 + r * 0.85
            z = 0.25 + r * 0.5
            if side == 0:
                cube((0, dist, z / 2), (HALF * 2 + 2 * r * 0.85 + 4, 0.85, z), concrete, "_Step")
            else:
                sx = 1 if side == 1 else -1
                cube((sx * dist, 0, z / 2), (0.85, HALF * 2 + 2 * r * 0.85 + 4, z), concrete, "_Step")
            span = HALF + 1.5 + r * 0.85
            t = -span
            while t < span:
                t += rng.uniform(0.5, 0.62)
                if rng.random() < 0.07:
                    continue
                roll = rng.random()
                proto = protos[0] if roll < weights[0] else (protos[1] if roll < weights[0] + weights[1] else protos[2])
                o = proto.copy()   # linked duplicate: shares the mesh
                bpy.context.collection.objects.link(o)
                jitter = rng.uniform(-0.08, 0.08)
                if side == 0:
                    o.location = (t, dist + jitter, z)
                    o.rotation_euler = (0, 0, math.radians(180 + rng.uniform(-15, 15)))
                else:
                    sx = 1 if side == 1 else -1
                    o.location = (sx * (dist + jitter), t, z)
                    o.rotation_euler = (0, 0, math.radians(90 * sx + rng.uniform(-15, 15)))
                sc = rng.uniform(0.92, 1.08)
                o.scale = (sc, sc, sc)
    # Soft light on the stands so the crowd reads
    for (lx, ly) in ((0, HALF + 5), (HALF + 5, 0), (-HALF - 5, 0)):
        lt = light("_StandLight", "AREA", (lx, ly, 9), 900, (1.0, 0.95, 0.9))
        lt.data.size = 14


def tower(x, y, h, mat):
    for dx in (-0.25, 0.25):
        for dy in (-0.25, 0.25):
            cyl((x + dx, y + dy, h / 2), 0.035, h, mat, "_TrussPost", verts=8)
    steps = int(h / 0.5)
    for i in range(steps):
        z = i * 0.5 + 0.25
        for (ax, ay, rot) in ((0, -0.25, (0, math.radians(45 if i % 2 else -45), 0)), (0, 0.25, (0, math.radians(-45 if i % 2 else 45), 0))):
            cyl((x + ax, y + ay, z), 0.015, 0.7, mat, "_TrussBrace", rot=rot, verts=6)


def overhead(y, z, mat):
    for dz in (0, 0.5):
        for dy in (-0.25, 0.25):
            cyl((0, y + dy, z + dz), 0.035, HALF * 2 + 3, mat, "_TrussBeam", rot=(0, math.radians(90), 0), verts=8)
    for i in range(int(HALF * 2 + 3)):
        x = -HALF - 1.5 + i + 0.5
        cyl((x, y - 0.25, z + 0.25), 0.015, 0.7, mat, "_TrussBrace", rot=(0, math.radians(45 if i % 2 else -45), 0), verts=6)
        cyl((x, y + 0.25, z + 0.25), 0.015, 0.7, mat, "_TrussBrace", rot=(0, math.radians(-45 if i % 2 else 45), 0), verts=6)


def light(name, kind, loc, energy, color, radius=0.1):
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    data.color = color
    if hasattr(data, "shadow_soft_size"):
        data.shadow_soft_size = radius
    o = bpy.data.objects.new(name, data)
    o.location = loc
    bpy.context.collection.objects.link(o)
    return o


def spot(name, loc, target, energy, color, size=38):
    o = light(name, "SPOT", loc, energy, color, radius=0.25)
    o.data.spot_size = math.radians(size)
    o.data.spot_blend = 0.4
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o

# ------------------------------------------------------------------ effects


def sparks(origin, away, count=140):
    """Spray of hot sparks from a weapon strike: thin emissive streaks flying away from the impact."""
    hot = emissive("_SparkHot", (1.0, 0.6, 0.18), 35)
    white = emissive("_SparkWhite", (1.0, 0.9, 0.7), 60)
    away = Vector(away).normalized()
    for i in range(count):
        d = (away + Vector((rng.uniform(-0.9, 0.9), rng.uniform(-0.9, 0.9), rng.uniform(0.1, 1.3)))).normalized()
        dist = rng.uniform(0.05, 1.6) ** 1.3
        length = rng.uniform(0.06, 0.3) * (1.2 - min(1, dist))
        c = Vector(origin) + d * dist
        o = cyl(tuple(c), 0.006, max(0.03, length), white if rng.random() < 0.3 else hot, "_Spark", verts=4)
        o.rotation_mode = "QUATERNION"
        o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d)
    light("_SparkLight", "POINT", tuple(Vector(origin) + Vector((0, 0, 0.1))), 110, (1.0, 0.6, 0.25), radius=0.15)

# ------------------------------------------------------------------ render setup


def setup_render(width, height, samples):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for backend in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            if any(d.type == backend for d in prefs.devices):
                break
        except Exception:
            continue
    for d in prefs.devices:
        d.use = d.type != "CPU"
    scene.cycles.device = "GPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 6
    scene.cycles.transparent_max_bounces = 16
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.exposure = -0.5  # keeps bright team paint saturated under the stadium wash
    scene.view_settings.look = "AgX - Punchy" if "AgX - Punchy" in \
        [i.identifier for i in type(scene.view_settings).bl_rna.properties["look"].enum_items] else "None"
    world = bpy.data.worlds.new("_World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.03, 0.032, 0.045, 1)
    bg.inputs["Strength"].default_value = 1.0
    # Haze so the spotlight beams read
    haze_m = bpy.data.materials.new("_Haze")
    haze_m.use_nodes = True
    nt = haze_m.node_tree
    nt.nodes.remove(nt.nodes.get("Principled BSDF"))
    vol = nt.nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Density"].default_value = 0.0025
    vol.inputs["Anisotropy"].default_value = 0.5
    link(nt, vol.outputs[0], nt.nodes.get("Material Output").inputs["Volume"])
    h = cube((0, 0, 6), (44, 44, 13), haze_m, "_HazeVolume")
    setup_bloom(scene)


def setup_bloom(scene):
    """Glow on sparks, flames and LEDs. Compositor API differs across Blender versions; skip if unavailable."""
    try:
        tree = bpy.data.node_groups.new("_Comp", "CompositorNodeTree")
        scene.compositing_node_group = tree
        rl = tree.nodes.new("CompositorNodeRLayers")
        glare = tree.nodes.new("CompositorNodeGlare")
        names = [i.name for i in glare.inputs]
        print("glare inputs:", names)
        for key, val in (("Type", "Bloom"), ("Quality", "High")):
            if key in glare.inputs:
                try:
                    glare.inputs[key].default_value = val
                except Exception as e:  # noqa: BLE001
                    print("glare", key, e)
        for name, val in (("Threshold", 1.6), ("Strength", 0.5), ("Size", 0.55), ("Smoothness", 0.2)):
            if name in glare.inputs:
                glare.inputs[name].default_value = val
        tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
        out = tree.nodes.new("NodeGroupOutput")
        tree.links.new(rl.outputs["Image"], glare.inputs["Image"])
        tree.links.new(glare.outputs["Image"], out.inputs[0])
        print("bloom: on")
    except Exception as e:  # noqa: BLE001
        print("bloom: skipped:", e)


def shoot(path, cam_loc, look_at, lens, width=None, height=None, fstop=None):
    scene = bpy.context.scene
    cam_data = scene.camera.data
    cam_data.dof.use_dof = fstop is not None
    if fstop is not None:
        cam_data.dof.focus_distance = (Vector(look_at) - Vector(cam_loc)).length
        cam_data.dof.aperture_fstop = fstop
    if width:
        scene.render.resolution_x, scene.render.resolution_y = width, height
    cam = scene.camera
    cam.data.lens = lens
    cam.location = cam_loc
    cam.rotation_euler = (Vector(look_at) - Vector(cam_loc)).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("rendered", path)


def main():
    os.makedirs(OUT, exist_ok=True)
    P.clear_scene()
    bolt, anvil = build_robots()
    bolt_pos, anvil_pos = (-1.3, -2.9), (1.0, -1.55)
    place(bolt, bolt_pos, anvil_pos)
    place(anvil, anvil_pos, bolt_pos)
    build_arena()
    d = Vector((anvil_pos[0] - bolt_pos[0], anvil_pos[1] - bolt_pos[1], 0)).normalized()
    impact = Vector((bolt_pos[0], bolt_pos[1], 0.75)) + d * 1.0
    sparks(tuple(impact), tuple(-d + Vector((0, -0.6, 0.4))))

    samples = 48 if QUICK else 160
    setup_render(1600, 900, samples)
    cam = bpy.data.objects.new("_Cam", bpy.data.cameras.new("_Cam"))
    bpy.context.collection.objects.link(cam)
    bpy.context.scene.camera = cam

    shoot(os.path.join(OUT, "arena.png"), (0.5, -9.0, 4.4), (0.0, 0.2, 0.7), 22)
    if not QUICK:
        shoot(os.path.join(OUT, "hero.png"), (3.1, -5.5, 1.15), (-0.2, -2.2, 0.7), 30, fstop=0.4)
        for name, pos, toward in (("portrait_blue", bolt_pos, anvil_pos), ("portrait_red", anvil_pos, bolt_pos)):
            fwd = (Vector(toward) - Vector(pos)).normalized()
            side = Vector((-fwd.y, fwd.x))
            # From the robot's open side (away from the clash), slightly ahead, so the robot fills the frame
            sgn = -1 if name == "portrait_blue" else 1
            cam_xy = Vector(pos) + side * 3.0 * sgn + fwd * 1.0
            shoot(os.path.join(OUT, name + ".png"), (cam_xy.x, cam_xy.y, 1.5), (pos[0], pos[1], 0.55), 40, 512, 512)


if __name__ == "__main__":
    main()
