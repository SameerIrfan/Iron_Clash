"""
Style frames for the art-direction decision (workflow Phase 1, gate G1).

Renders the same scene, Bolt (player) against Anvil (opponent) in a small arena, in three looks:
  A  Factory Fresh   clean, saturated, glossy paint, bright studio light (toy-like appeal)
  B  Scrapyard Grit  muted, weathered paint with rust and grime, low warm light (gritty, mechanical)
  C  Neon League     dark gunmetal with glowing team colours, dark arena with light strips (sport spectacle)

Run headless:
  blender -b --factory-startup -P ArtSource/blender/style_frames.py -- --out <repo root>
Writes ArtSource/out/StyleFrames/style_<A|B|C>_<arena|hero>.png
"""
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
import parts as P  # noqa: E402
import build_robot_bolt  # noqa: E402
import build_robot_anvil  # noqa: E402
import robot_common  # noqa: E402

PLAYER = (0.95, 0.62, 0.08)    # team colour: amber
OPPONENT = (0.85, 0.16, 0.12)  # team colour: red

STYLES = {
    "A": {
        "name": "Factory Fresh",
        "paint_rough": 0.25, "paint_metal": 0.1, "sat": 1.15,
        "secondary": (0.12, 0.14, 0.18), "metal": (0.75, 0.76, 0.78), "metal_rough": 0.25,
        "floor": ((0.55, 0.57, 0.6), (0.48, 0.5, 0.53)), "floor_rough": 0.45, "wall": (0.2, 0.22, 0.27),
        "world": (0.55, 0.62, 0.72), "world_strength": 0.9,
        "key": (4.0, (1.0, 0.97, 0.92)), "fill": (300, (0.75, 0.85, 1.0)), "rim": (500, (1, 1, 1)),
        "grime": 0.0, "glow": 0.0,
    },
    "B": {
        "name": "Scrapyard Grit",
        "paint_rough": 0.7, "paint_metal": 0.25, "sat": 0.7,
        "secondary": (0.09, 0.085, 0.08), "metal": (0.42, 0.40, 0.37), "metal_rough": 0.6,
        "floor": ((0.24, 0.2, 0.16), (0.2, 0.17, 0.14)), "floor_rough": 0.9, "wall": (0.16, 0.12, 0.1),
        "world": (0.32, 0.26, 0.2), "world_strength": 0.5,
        "key": (3.0, (1.0, 0.78, 0.55)), "fill": (120, (0.6, 0.55, 0.5)), "rim": (350, (1.0, 0.7, 0.45)),
        "grime": 1.0, "glow": 0.0,
    },
    "C": {
        "name": "Neon League",
        "paint_rough": 0.35, "paint_metal": 0.6, "sat": 1.0,
        "secondary": (0.05, 0.055, 0.065), "metal": (0.3, 0.32, 0.36), "metal_rough": 0.3,
        "floor": ((0.05, 0.055, 0.07), (0.04, 0.045, 0.06)), "floor_rough": 0.35, "wall": (0.03, 0.035, 0.05),
        "world": (0.02, 0.025, 0.05), "world_strength": 0.4,
        "key": (1.2, (0.7, 0.8, 1.0)), "fill": (150, (0.3, 0.6, 1.0)), "rim": (900, (1.0, 0.3, 0.8)),
        "grime": 0.0, "glow": 1.0, "dark_paint": True,
    },
}


def saturate(rgb, amount):
    grey = sum(rgb) / 3
    return tuple(max(0.0, min(1.0, grey + (c - grey) * amount)) for c in rgb)


def principled(mat):
    return mat.node_tree.nodes.get("Principled BSDF")


def add_grime(mat, base_rgb, amount):
    """Procedural wear: noise-driven rust patches and darker crevice tone mixed into the base colour."""
    nt = mat.node_tree
    bsdf = principled(mat)
    coord = nt.nodes.new("ShaderNodeTexCoord")
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 6.0
    noise.inputs["Detail"].default_value = 8.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.45
    ramp.color_ramp.elements[1].position = 0.7
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.inputs["A"].default_value = (*base_rgb, 1)
    mix.inputs["B"].default_value = (0.28, 0.13, 0.06, 1)  # rust
    nt.links.new(coord.outputs["Object"], noise.inputs["Vector"])
    nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], mix.inputs["Factor"])
    nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
    ramp.color_ramp.elements[1].color = (amount, amount, amount, 1)


def style_robot(root, style, team_rgb, suffix):
    """Copies each material on this robot and restyles it for the chosen look and team colour."""
    done = {}
    for obj in [root] + list(root.children_recursive):
        if obj.type != "MESH":
            continue
        for slot in obj.material_slots:
            src = slot.material
            if src is None:
                continue
            if src.name not in done:
                m = src.copy()
                m.name = f"{src.name}_{suffix}"
                apply_style(m, src.name, style, team_rgb)
                done[src.name] = m
            slot.material = done[src.name]


def apply_style(m, zone_mat, s, team_rgb):
    b = principled(m)
    zone = zone_mat[2:].lower()
    if zone == "primary":
        rgb = saturate(team_rgb, s["sat"])
        if s.get("dark_paint"):
            rgb = tuple(c * 0.25 for c in rgb)  # neon look: dark paint, colour carried by the glow strips
        b.inputs["Base Color"].default_value = (*rgb, 1)
        b.inputs["Roughness"].default_value = s["paint_rough"]
        b.inputs["Metallic"].default_value = s["paint_metal"]
        if s["grime"] > 0:
            add_grime(m, rgb, s["grime"])
    elif zone == "secondary":
        b.inputs["Base Color"].default_value = (*s["secondary"], 1)
        if s["grime"] > 0:
            add_grime(m, s["secondary"], 0.6)
    elif zone in ("metal", "accent"):
        b.inputs["Base Color"].default_value = (*s["metal"], 1)
        b.inputs["Roughness"].default_value = s["metal_rough"]
        if s["grime"] > 0:
            add_grime(m, s["metal"], 0.8)
        if s["glow"] > 0 and zone == "accent":
            # Neon look: trim (bolts, rings, bumpers, plates) glows in the team colour so robots stay readable.
            b.inputs["Emission Color"].default_value = (*team_rgb, 1)
            b.inputs["Emission Strength"].default_value = 1.2
    elif zone in ("hazard", "light") and s["glow"] > 0:
        b.inputs["Emission Color"].default_value = (*team_rgb, 1)
        b.inputs["Emission Strength"].default_value = 8.0
        b.inputs["Base Color"].default_value = (*team_rgb, 1)


def flat_mat(name, rgb, rough=0.6, emit=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = principled(m)
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    if emit > 0:
        b.inputs["Emission Color"].default_value = (*rgb, 1)
        b.inputs["Emission Strength"].default_value = emit
    return m


def floor_mat(s):
    m = bpy.data.materials.new("_Floor_" + s["name"])
    m.use_nodes = True
    nt = m.node_tree
    b = principled(m)
    brick = nt.nodes.new("ShaderNodeTexBrick")
    brick.offset = 0.0
    brick.inputs["Scale"].default_value = 0.5           # 2 m plates
    brick.inputs["Mortar Size"].default_value = 0.012
    brick.inputs["Brick Width"].default_value = 1.0
    brick.inputs["Row Height"].default_value = 1.0
    brick.inputs["Color1"].default_value = (*s["floor"][0], 1)
    brick.inputs["Color2"].default_value = (*s["floor"][1], 1)
    mortar = (0.9, 0.5, 0.1, 1) if s["glow"] == 0 else (0.1, 0.6, 1.0, 1)
    brick.inputs["Mortar"].default_value = mortar if s["glow"] else (0.12, 0.12, 0.13, 1)
    coord = nt.nodes.new("ShaderNodeTexCoord")
    nt.links.new(coord.outputs["Object"], brick.inputs["Vector"])
    nt.links.new(brick.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = s["floor_rough"]
    if s["glow"]:
        # Glowing seams in the floor plates
        nt.links.new(brick.outputs["Fac"], b.inputs["Emission Strength"])
        b.inputs["Emission Color"].default_value = (0.1, 0.55, 1.0, 1)
    if s["grime"]:
        add_grime_floor(m)
    return m


def add_grime_floor(m):
    nt = m.node_tree
    b = principled(m)
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 1.5
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.25
    nt.links.new(noise.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])


def build_arena(s):
    half = 6.0
    bpy.ops.mesh.primitive_plane_add(size=half * 2, location=(0, 0, 0))
    floor = bpy.context.active_object
    floor.name = "_ArenaFloor"
    floor.data.materials.append(floor_mat(s))
    wall_m = flat_mat("_Wall_" + s["name"], s["wall"], 0.7)
    stripe_rgb = (1.0, 0.8, 0.05) if not s["glow"] else (0.1, 0.6, 1.0)
    stripe_m = flat_mat("_Stripe_" + s["name"], stripe_rgb, 0.5, emit=6.0 if s["glow"] else 0.0)
    spike_m = flat_mat("_Spike_" + s["name"], s["metal"], 0.3)
    stand_m = flat_mat("_Stand_" + s["name"], tuple(c * 0.6 for c in s["wall"]), 0.9)
    for (x, y, sx, sy) in ((0, half + 0.3, half * 2 + 1.2, 0.6), (0, -half - 0.3, half * 2 + 1.2, 0.6),
                           (half + 0.3, 0, 0.6, half * 2), (-half - 0.3, 0, 0.6, half * 2)):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, 0.6))
        w = bpy.context.active_object
        w.name = "_Wall"
        w.scale = (sx, sy, 1.2)
        w.data.materials.append(wall_m)
    # Hazard band and spikes along the back and right edges (lethal boundary, GDD 8.2)
    for (x, y, sx, sy, along) in ((0, half - 0.6, half * 2, 1.2, "x"), (half - 0.6, 0, 1.2, half * 2, "y")):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, 0.005))
        band = bpy.context.active_object
        band.name = "_Band"
        band.scale = (sx, sy, 0.01)
        band.data.materials.append(stripe_m)
        for i in range(-5, 6):
            px, py = (i, y) if along == "x" else (x, i)
            bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.12, depth=0.45, location=(px, py, 0.22))
            spike = bpy.context.active_object
            spike.name = "_Spike"
            spike.data.materials.append(spike_m)
    # Stands with a crowd silhouette band (kept very low detail; players never get close)
    for (x, y, sx, sy) in ((0, half + 2.5, half * 2.8, 3.0), (half + 2.5, 0, 3.0, half * 2.8)):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, 1.8))
        st = bpy.context.active_object
        st.name = "_Stand"
        st.scale = (sx, sy, 3.6)
        st.data.materials.append(stand_m)
    if s["glow"]:
        # Light strips along the top of the walls
        glow = flat_mat("_Glow_" + s["name"], (1.0, 0.25, 0.7), 0.4, emit=10.0)
        for (x, y, sx, sy) in ((0, half + 0.3, half * 2, 0.08), (half + 0.3, 0, 0.08, half * 2)):
            bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, 1.22))
            g = bpy.context.active_object
            g.name = "_GlowStrip"
            g.scale = (sx, sy, 0.05)
            g.data.materials.append(glow)


def place(root, pos, face_toward):
    root.location = (pos[0], pos[1], 0)
    d = Vector(face_toward) - Vector(pos)
    root.rotation_euler = (0, 0, math.atan2(d.x, -d.y))


def lights(s):
    def light(name, kind, loc, energy, color, size=4.0, target=(0, 0, 0.5)):
        data = bpy.data.lights.new(name, kind)
        data.energy = energy
        data.color = color
        if kind == "AREA":
            data.size = size
        obj = bpy.data.objects.new(name, data)
        obj.location = loc
        bpy.context.collection.objects.link(obj)
        obj.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    light("_Key", "SUN", (5, -6, 8), s["key"][0], s["key"][1])
    light("_Fill", "AREA", (-6, -4, 4), s["fill"][0], s["fill"][1], size=6)
    light("_Rim", "AREA", (2, 7, 4), s["rim"][0], s["rim"][1], size=5)


def render_shot(path, cam_loc, look_at, lens):
    scene = bpy.context.scene
    cam = scene.camera
    cam.data.lens = lens
    cam.location = cam_loc
    cam.rotation_euler = (Vector(look_at) - Vector(cam_loc)).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    repo = robot_common.repo_root()
    out = os.path.join(repo, "ArtSource", "out", "StyleFrames")
    os.makedirs(out, exist_ok=True)
    for key, s in STYLES.items():
        P.clear_scene()
        bolt = build_robot_bolt.build()
        anvil = build_robot_anvil.build()
        style_robot(bolt, s, PLAYER, "player")
        style_robot(anvil, s, OPPONENT, "opponent")
        place(bolt, (-1.3, -0.9), (1.5, 0.6))
        place(anvil, (1.5, 0.6), (-1.3, -0.9))
        build_arena(s)

        scene = bpy.context.scene
        for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES"):
            try:
                scene.render.engine = engine
                break
            except TypeError:
                continue
        scene.render.resolution_x, scene.render.resolution_y = 1280, 720
        world = bpy.data.worlds.new("_World")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (*s["world"], 1)
        bg.inputs["Strength"].default_value = s["world_strength"]
        lights(s)
        cam = bpy.data.objects.new("_Cam", bpy.data.cameras.new("_Cam"))
        bpy.context.collection.objects.link(cam)
        scene.camera = cam

        # Gameplay camera (angled, elevated, as in the game) and a low hero shot
        render_shot(os.path.join(out, f"style_{key}_arena.png"), (0.2, -7.6, 6.6), (0.2, 0.0, 0.4), 32)
        render_shot(os.path.join(out, f"style_{key}_hero.png"), (1.8, -4.8, 1.3), (0.1, -0.15, 0.5), 30)
        print(f"style {key} ({s['name']}) rendered")


if __name__ == "__main__":
    main()
