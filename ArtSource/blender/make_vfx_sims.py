"""
The game's fire, smoke and explosion flipbooks: real gas simulations (Mantaflow) rendered in Cycles, one sheet each.

  & "D:\\Blender\\blender.exe" -b --factory-startup -P ArtSource/blender/make_vfx_sims.py -- --kind explosion --work <folder> --out <sheet.png>

Kinds: explosion (a fireball that rolls up into black smoke, played once), fireball (a lick of flame that burns out, played
once), flame (a tall flame, looping), smoke (a grey-white puff that thins out, played once; the game tints it).
--res 48 --cell 96 gives a quick look.

A sheet holds straight colour with an alpha of max(cover, light), so ordinary alpha blending shows the smoke covering what
is behind it and the fire shining over it, and stacked fire never burns out to a white blob.
"""
import argparse
import math
import os
import random
import sys

import bpy
import mathutils
import numpy as np

KINDS = {
    # grid: frames across and down; first: the simulation frame of the first cell; step: simulation frames a cell
    "explosion": dict(grid=8, first=2, step=1.0, size=(6.4, 6.4, 5.6), view=4.9, pitch=38, look=1.75, fade=0.5),
    "fireball": dict(grid=6, sheet=(8, 4), first=3, step=0.8, size=(3.2, 3.2, 3.8), view=2.5, pitch=30, look=1.45),
    "flame": dict(grid=8, first=44, step=1.0, size=(2.6, 2.6, 4.6), view=4.4, pitch=12, look=2.12, loop=16),
    "smoke": dict(grid=8, first=5, step=1.0, size=(4.4, 4.4, 4.4), view=3.1, pitch=35, look=1.65, fade=0.35),
}


def args():
    p = argparse.ArgumentParser()
    p.add_argument("--kind", choices=list(KINDS), required=True)
    p.add_argument("--work", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--res", type=int, default=112)
    p.add_argument("--cell", type=int, default=256)
    p.add_argument("--samples", type=int, default=48)
    p.add_argument("--regrade", action="store_true", help="put the sheet together again from the pictures already rendered")
    p.add_argument("--hot", type=float, default=0.55, help="fire: how soon it goes white")
    p.add_argument("--bite", type=float, default=2.2, help="fire: contrast")
    p.add_argument("--every", type=int, default=1, help="render only every n-th cell (a quick look)")
    return p.parse_args(sys.argv[sys.argv.index("--") + 1:])


def flow(name, at, radius, kind, frames, fuel=1.0, density=1.0, temperature=1.0, velocity=None, outward=0.0, lumps=0.25, seed=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=4, radius=radius, location=at)
    o = bpy.context.object
    o.name = name
    rnd = random.Random(seed)
    turn = mathutils.Vector((rnd.random() * 40, rnd.random() * 40, rnd.random() * 40))
    for v in o.data.vertices:  # a lumpy source: a smooth ball makes a smooth, dull cloud
        v.co *= 1.0 + lumps * mathutils.noise.fractal(v.co * (1.6 / radius) + turn, 1.0, 2.0, 3)
    m = o.modifiers.new("Fluid", "FLUID")
    m.fluid_type = "FLOW"
    f = m.flow_settings
    f.flow_type = kind
    f.flow_behavior = "INFLOW"
    f.surface_distance = 0.6
    f.fuel_amount = fuel
    f.density = density
    f.temperature = temperature
    if velocity or outward:
        f.use_initial_velocity = True
        f.velocity_normal = outward
        f.velocity_coord = velocity or (0, 0, 0)
    start, end = frames
    if start > 1:
        f.use_inflow = False
        f.keyframe_insert("use_inflow", frame=1)
    f.use_inflow = True
    f.keyframe_insert("use_inflow", frame=start)
    f.use_inflow = False
    f.keyframe_insert("use_inflow", frame=end + 1)
    o.hide_render = True
    return o


def domain(k, a, last):
    sx, sy, sz = k["size"]
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, sz / 2))
    d = bpy.context.object
    d.name = "Domain"
    d.scale = (sx, sy, sz)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    m = d.modifiers.new("Fluid", "FLUID")
    m.fluid_type = "DOMAIN"
    s = m.domain_settings
    s.domain_type = "GAS"
    s.resolution_max = a.res
    s.use_adaptive_domain = False
    s.cache_directory = os.path.join(a.work, "cache_" + a.kind)
    s.cache_type = "ALL"
    s.cache_frame_start = 1
    s.cache_frame_end = last
    s.use_noise = a.res >= 80
    if s.use_noise:
        s.noise_scale = 2
        s.noise_strength = 0.55
    s.vorticity = 0.18
    s.use_collision_border_bottom = a.kind == "explosion"
    return d, s


def material(d, density, albedo, glow, ramp, bite):
    """Smoke that scatters light, and the flame channel as light: dark red at its edge, orange, yellow, near white in the core."""
    mat = bpy.data.materials.new("Gas")
    mat.use_nodes = True
    n, l = mat.node_tree.nodes, mat.node_tree.links
    n.clear()
    out = n.new("ShaderNodeOutputMaterial")
    vol = n.new("ShaderNodeVolumePrincipled")
    l.new(vol.outputs[0], out.inputs["Volume"])
    vol.inputs["Color"].default_value = (*albedo, 1)
    vol.inputs["Density Attribute"].default_value = ""
    vol.inputs["Temperature Attribute"].default_value = ""
    vol.inputs["Anisotropy"].default_value = 0.15
    at = n.new("ShaderNodeAttribute")
    at.attribute_name = "density"
    mul = n.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = density
    l.new(at.outputs["Fac"], mul.inputs[0])
    l.new(mul.outputs[0], vol.inputs["Density"])
    if glow > 0:
        fl = n.new("ShaderNodeAttribute")
        fl.attribute_name = "flame"
        cr = n.new("ShaderNodeValToRGB")
        e = cr.color_ramp.elements
        while len(e) > 2:
            e.remove(e[-1])
        for i, (pos, col) in enumerate(ramp):
            el = e[i] if i < 2 else e.new(pos)
            el.position = pos
            el.color = (*col, 1)
        st = n.new("ShaderNodeMath")
        st.operation = "MULTIPLY"
        st.inputs[1].default_value = glow
        l.new(fl.outputs["Fac"], cr.inputs["Fac"])
        pw = n.new("ShaderNodeMath")  # the higher the bite, the more the light keeps to the hottest gas
        pw.operation = "POWER"
        pw.inputs[1].default_value = bite
        l.new(fl.outputs["Fac"], pw.inputs[0])
        l.new(pw.outputs[0], st.inputs[0])
        l.new(cr.outputs["Color"], vol.inputs["Emission Color"])
        l.new(st.outputs[0], vol.inputs["Emission Strength"])
    d.data.materials.append(mat)


HOT = [(0.0, (0.35, 0.02, 0.0)), (0.22, (0.9, 0.12, 0.01)), (0.5, (1.0, 0.36, 0.04)), (0.8, (1.0, 0.68, 0.2)), (1.0, (1.0, 0.9, 0.6))]


# Thin flame, seen on its own: deeper colours, or it washes out to beige
FIRE = [(0.0, (0.4, 0.02, 0.0)), (0.3, (1.0, 0.13, 0.005)), (0.65, (1.0, 0.33, 0.02)), (1.0, (1.0, 0.58, 0.1))]


def build(a, k, last):
    d, s = domain(k, a, last)
    if a.kind == "explosion":
        s.alpha, s.beta = 0.4, 1.6
        s.burning_rate, s.flame_smoke, s.flame_vorticity = 0.42, 2.2, 0.9
        s.flame_ignition, s.flame_max_temp = 1.4, 2.6
        rnd = random.Random(7)
        flow("Heart", (0, 0, 1.0), 0.46, "BOTH", (1, 4), fuel=2.6, density=1.2, temperature=2.2, outward=3.2, lumps=0.5, seed=3)
        for i in range(7):  # lobes thrown out of the heart, so the ball is never a ball
            t = i / 7 * math.tau + rnd.uniform(-0.3, 0.3)
            up = rnd.uniform(0.15, 0.9)
            way = mathutils.Vector((math.cos(t), math.sin(t), up)).normalized()
            flow(f"Lobe{i}", mathutils.Vector((0, 0, 1.0)) + way * 0.55, rnd.uniform(0.16, 0.27), "BOTH", (1, 4), fuel=2.2, density=1.0,
                 temperature=2.0, velocity=tuple(way * rnd.uniform(4.0, 7.5)), lumps=0.5, seed=10 + i)
        material(d, 13.0, (0.17, 0.145, 0.13), 120.0, HOT, 2.4)
    elif a.kind == "fireball":
        s.alpha, s.beta = 0.1, 1.5
        s.burning_rate, s.flame_smoke, s.flame_vorticity = 0.6, 0.12, 0.9
        s.flame_ignition, s.flame_max_temp = 1.5, 3.0
        s.use_dissolve_smoke, s.dissolve_speed = True, 14
        rnd = random.Random(5)
        for i in range(4):
            t = i / 4 * math.tau + 0.4
            flow(f"Lick{i}", (0.24 * math.cos(t), 0.24 * math.sin(t), 0.95 + rnd.uniform(-0.12, 0.2)), rnd.uniform(0.18, 0.3), "FIRE", (1, 6),
                 fuel=1.5, temperature=2.0, velocity=(0.8 * math.cos(t), 0.8 * math.sin(t), 0.9), lumps=0.6, seed=20 + i)
        material(d, 1.2, (0.2, 0.15, 0.12), 6.0, FIRE, 1.9)
    elif a.kind == "flame":
        s.alpha, s.beta = 0.05, 1.9
        s.burning_rate, s.flame_smoke, s.flame_vorticity = 0.62, 0.05, 0.75
        s.flame_ignition, s.flame_max_temp = 1.5, 3.0
        s.use_dissolve_smoke, s.dissolve_speed = True, 10
        for i in range(3):
            t = i / 3 * math.tau
            flow(f"Jet{i}", (0.3 * math.cos(t), 0.3 * math.sin(t), 0.3), 0.25, "FIRE", (1, last), fuel=1.4, temperature=2.2,
                 velocity=(0, 0, 2.4), lumps=0.5, seed=30 + i)
        material(d, 0.8, (0.2, 0.15, 0.12), 5.0, FIRE, 1.9)
    else:
        s.alpha, s.beta = 0.0, 0.55
        s.vorticity = 0.3
        rnd = random.Random(9)
        for i in range(6):
            t = i / 6 * math.tau
            way = mathutils.Vector((math.cos(t), math.sin(t), rnd.uniform(-0.1, 0.8))).normalized()
            flow(f"Puff{i}", mathutils.Vector((0, 0, 1.35)) + way * 0.32, rnd.uniform(0.24, 0.36), "SMOKE", (1, 5), density=1.0, temperature=0.8,
                 velocity=tuple(way * rnd.uniform(1.0, 2.6)), lumps=0.6, seed=40 + i)
        material(d, 9.0, (0.95, 0.95, 0.95), 0.0, HOT, 1.0)
    return d


def stage(a, k):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    p = bpy.context.preferences.addons["cycles"].preferences
    p.compute_device_type = "OPTIX"
    p.get_devices()
    for dev in p.devices:
        dev.use = dev.type == "OPTIX"
    sc.cycles.device = "GPU"
    sc.cycles.samples = a.samples
    sc.cycles.use_denoising = True
    sc.cycles.volume_bounces = 2 if a.kind in ("smoke", "explosion") else 0
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = a.cell
    sc.render.image_settings.file_format = "OPEN_EXR"
    sc.render.image_settings.color_mode = "RGBA"
    sc.render.image_settings.color_depth = "16"
    w = bpy.data.worlds.new("Sky")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.68, 0.8, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.55
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sc.collection.objects.link(sun)
    sun.data.energy = 5.0
    sun.data.angle = 0.3
    sun.rotation_euler = (math.radians(38), 0, math.radians(-35))  # high, over the camera's left shoulder
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    sc.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = k["view"]
    e = math.radians(k["pitch"])
    cam.location = (0, -12 * math.cos(e), k["look"] + 12 * math.sin(e))
    cam.rotation_euler = (math.radians(90) - e, 0, 0)
    sc.camera = cam


def read(path, cell):
    img = bpy.data.images.load(path)
    px = np.empty(cell * cell * 4, np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(cell, cell, 4)  # bottom row first


def heat(raw, k, bite):
    """Fire coloured by how much of it there is: dark red wisps, orange, yellow, and white where it is thickest."""
    top = raw.max(-1)
    h = 1 - np.exp(-np.power(top * k, bite))
    at = (0.0, 0.12, 0.34, 0.62, 0.86, 1.0)
    col = ((0.10, 0.0, 0.0), (0.42, 0.03, 0.0), (0.95, 0.17, 0.01), (1.0, 0.48, 0.05), (1.0, 0.82, 0.32), (1.0, 0.97, 0.8))
    return np.stack([np.interp(h, at, [c[i] for c in col]) for i in range(3)], -1) * np.clip(h / 0.16, 0, 1)[..., None]


def main():
    a = args()
    a.work, a.out = os.path.abspath(a.work), os.path.abspath(a.out)
    os.makedirs(a.work, exist_ok=True)
    os.chdir(a.work)  # the gas solver leaves a 25 MB noise file wherever it is started
    k = KINDS[a.kind]
    if a.regrade:
        n = k["grid"] ** 2 + k.get("loop", 0)
        assemble(a, k, {i: read(os.path.join(a.work, f"{a.kind}_{i:03d}.exr"), a.cell) for i in range(n) if os.path.exists(os.path.join(a.work, f"{a.kind}_{i:03d}.exr"))})
        return
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    sc = bpy.context.scene
    sc.render.fps = 24
    g = k["grid"]
    loop = k.get("loop", 0)
    need = g * g + loop
    last = int(k["first"] + (need - 1) * k["step"]) + 1
    sc.frame_start, sc.frame_end = 1, last
    d = build(a, k, last)
    stage(a, k)
    bpy.context.view_layer.objects.active = d
    d.select_set(True)
    with bpy.context.temp_override(object=d, active_object=d, selected_objects=[d]):
        bpy.ops.fluid.bake_all()
    print("BAKED", a.kind, last, flush=True)
    cells = {}
    for i in range(0, need, a.every):
        sc.frame_set(int(round(k["first"] + i * k["step"])))
        path = os.path.join(a.work, f"{a.kind}_{i:03d}.exr")
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        cells[i] = read(path, a.cell)
    assemble(a, k, cells)


def assemble(a, k, cells):
    loop = k.get("loop", 0)
    cols, rows = k.get("sheet", (k["grid"], k["grid"]))  # a power of two each way, or phones cannot compress it
    frames = cols * rows
    # A loop: the frames after the end fade into the first ones
    for i in range(loop):
        if i in cells and frames + i in cells:
            t = (i + 1) / (loop + 1)
            cells[i] = cells[i] * t + cells[frames + i] * (1 - t)
    c = a.cell
    edge = np.minimum(1, np.minimum(*np.meshgrid(*[np.minimum(np.arange(c), np.arange(c)[::-1]) / (c * 0.05)] * 2)))  # nothing touches a cell's rim
    sheet = np.zeros((rows * c, cols * c, 4), np.float32)
    for i in range(frames):
        if i not in cells:
            continue
        px = cells[i] * edge[..., None]
        if a.kind == "flame":  # the nozzle end melts away instead of showing the source's flat bottom
            px = px * np.clip((np.arange(c) / c - 0.03) / 0.16, 0, 1)[:, None, None]
        if a.kind in ("explosion", "smoke"):  # a column that climbs out of the cell thins out instead of being cut
            px = px * np.clip((1 - np.arange(c) / c - 0.02) / 0.2, 0, 1)[:, None, None] ** 0.7
        fade = k.get("fade")  # smoke thins out over the last part of a sheet played once
        if fade and i / (frames - 1) > fade:
            t = (i / (frames - 1) - fade) / (1 - fade)
            thin = np.clip(px[..., 3:4] * (1 - t) - 0.55 * t * (1 - px[..., 3:4]), 0, 1) / np.maximum(px[..., 3:4], 1e-4)
            px = px * np.minimum(thin, 1 - t * 0.999)
        raw = np.maximum(px[..., :3], 0) * 1.25
        top = np.maximum(raw.max(-1, keepdims=True), 1e-6)
        # Mostly by brightness, so orange stays orange; a little by channel, so only the very hottest goes white
        light = 0.62 * raw / top * (1 - np.exp(-top)) + 0.38 * (1 - np.exp(-raw))
        if a.kind in ("fireball", "flame"):
            light = heat(np.maximum(px[..., :3], 0), a.hot, a.bite)
        if a.kind == "explosion":  # its fire in deeper colours; the grey smoke round it has none to deepen
            most = light.max(-1, keepdims=True)
            light = most * np.power(light / np.maximum(most, 1e-5), (1.0, 1.15, 1.45))
        cover = np.clip(px[..., 3], 0, 1)
        alpha = np.maximum(cover, light.max(-1))
        if a.kind in ("fireball", "flame"):  # light as it is, hiding a little over half of what is behind it (Fx.cs, Burning)
            rgb, alpha = light, light.max(-1) * 0.6
        else:
            rgb = light / np.maximum(alpha, 1e-4)[..., None]
        rgb = np.where(rgb <= 0.0031308, rgb * 12.92, 1.055 * np.power(np.clip(rgb, 0, 1), 1 / 2.4) - 0.055)
        row, col = i // cols, i % cols
        y = (rows - 1 - row) * c
        sheet[y:y + c, col * c:(col + 1) * c, :3] = rgb
        sheet[y:y + c, col * c:(col + 1) * c, 3] = alpha
    img = bpy.data.images.new("Sheet", cols * c, rows * c, alpha=True)
    img.alpha_mode = "STRAIGHT"
    img.pixels.foreach_set(sheet.ravel())
    img.filepath_raw = a.out
    img.file_format = "PNG"
    img.save()
    print("SHEET", a.out, flush=True)


main()
