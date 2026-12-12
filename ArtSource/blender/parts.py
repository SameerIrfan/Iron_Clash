"""
IRON CLASH shared parts library for Blender (5.x, run headless).

Every robot, weapon and arena prop is assembled from these parametric parts, so the whole cast
shares one hard-surface language: bevelled plates, bolts, pistons, vents, wheels and treads.

Conventions (workflow Appendix C):
  * 1 Blender unit = 1 metre, Z up, robots face -Y (exports to Unity +Z forward).
  * Left and right are the ROBOT's own sides. Facing -Y, the robot's left is +X and its right is -X.
  * Every part is tagged with a paint zone. Zones become material slots for previews and a
    vertex-colour mask ("PaintMask": R primary, G secondary, B accent) for in-game recolouring.
"""
import math
import bpy
import bmesh
from mathutils import Vector

# ---------------------------------------------------------------- zones and materials

ZONES = {
    # name: (preview RGBA, metallic, roughness, mask RGB, emission strength)
    "primary":   ((0.95, 0.62, 0.08, 1), 0.25, 0.45, (1, 0, 0), 0.0),
    "secondary": ((0.10, 0.11, 0.13, 1), 0.35, 0.55, (0, 1, 0), 0.0),
    "accent":    ((0.80, 0.80, 0.83, 1), 0.85, 0.30, (0, 0, 1), 0.0),
    "metal":     ((0.45, 0.46, 0.48, 1), 0.90, 0.40, (0, 0, 0), 0.0),
    "rubber":    ((0.05, 0.05, 0.055, 1), 0.0, 0.85, (0, 0, 0), 0.0),
    "light":     ((1.00, 0.85, 0.55, 1), 0.0, 0.30, (0, 0, 0), 6.0),
    "hazard":    ((0.95, 0.80, 0.05, 1), 0.10, 0.50, (0, 0, 1), 0.0),
}


# True while a model is built again for far away (robot_common.run): the same parts, fewer bevels and facets
DISTANT = False


def material(zone):
    name = "M_" + zone.capitalize()
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    color, metallic, rough, _, emit = ZONES[zone]
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = rough
    if emit > 0:
        bsdf.inputs["Emission Color"].default_value = color
        bsdf.inputs["Emission Strength"].default_value = emit
    mat.diffuse_color = color
    return mat


def _finish(obj, zone, bevel=0.0, segments=2, name=None):
    """Assigns zone material and mask colour, adds a bevel, applies it and sets shading."""
    if name:
        obj.name = name
        obj.data.name = name
    obj["zone"] = zone
    if DISTANT:
        segments = 1
        if bevel <= 0.02:
            bevel = 0.0
    obj.data.materials.clear()
    obj.data.materials.append(material(zone))
    if bevel > 0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = segments
        mod.limit_method = "ANGLE"
        mod.angle_limit = math.radians(40)
        mod.harden_normals = True
        apply_modifiers(obj)
    mask = ZONES[zone][3]
    attr = obj.data.color_attributes.new("PaintMask", "BYTE_COLOR", "CORNER")
    for d in attr.data:
        d.color = (mask[0], mask[1], mask[2], 1.0)
    shade(obj)
    return obj


def apply_modifiers(obj):
    with bpy.context.temp_override(object=obj, active_object=obj, selected_objects=[obj]):
        for m in list(obj.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)


def shade(obj, angle=35):
    with bpy.context.temp_override(object=obj, active_object=obj, selected_objects=[obj], selected_editable_objects=[obj]):
        try:
            bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
        except Exception:
            bpy.ops.object.shade_flat()


def _link(obj, parent):
    if parent is not None:
        obj.parent = parent
    return obj

# ---------------------------------------------------------------- primitives


def box(size, loc, zone="primary", bevel=0.03, rot=(0, 0, 0), parent=None, name=None, segments=2):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return _link(_finish(obj, zone, bevel, segments, name), parent)


def cylinder(radius, depth, loc, zone="metal", axis="Z", verts=16, bevel=0.01, parent=None, name=None):
    if DISTANT:
        verts, bevel = max(5 if verts > 6 else 4, round(verts * 0.6)), 0.0
    rot = {"X": (0, math.radians(90), 0), "Y": (math.radians(90), 0, 0), "Z": (0, 0, 0)}[axis]
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return _link(_finish(obj, zone, bevel, segments=1, name=name), parent)


def wedge(width, depth, height, loc, zone="primary", bevel=0.02, parent=None, name=None):
    """Ramp that slopes down toward -Y (the front)."""
    mesh = bpy.data.meshes.new(name or "Wedge")
    w, d, h = width / 2, depth / 2, height
    verts = [(-w, -d, 0), (w, -d, 0), (w, d, 0), (-w, d, 0), (-w, d, h), (w, d, h)]
    faces = [(0, 1, 2, 3), (3, 2, 5, 4), (0, 3, 4), (1, 5, 2), (0, 4, 5, 1)]
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name or "Wedge", mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    return _link(_finish(obj, zone, bevel), parent)


def loft(sections, zone="primary", bevel=0.012, name="Loft", parent=None, cap=True):
    """Faceted body through cross-sections. sections = [(y, [(x, z), ...]), ...], every profile a closed
    polygon in the XZ plane with the same number of points. Ideal for angular, car-like armour."""
    import bmesh as _bm
    verts, faces = [], []
    n = len(sections[0][1])
    for y, prof in sections:
        assert len(prof) == n, "all profiles need the same point count"
        verts.extend((x, y, z) for x, z in prof)
    for s in range(len(sections) - 1):
        a, b = s * n, (s + 1) * n
        for i in range(n):
            j = (i + 1) % n
            faces.append((a + i, a + j, b + j, b + i))
    if cap:
        faces.append(tuple(range(n))[::-1])
        last = (len(sections) - 1) * n
        faces.append(tuple(range(last, last + n)))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    bm = _bm.new()
    bm.from_mesh(mesh)
    _bm.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    return _link(_finish(obj, zone, bevel), parent)


def saw_disc(radius, thickness, loc, teeth=36, axis="X", zone="accent", name="SawDisc", parent=None):
    """Toothed circular saw blade with a hub, axis along X (vertical blade facing sideways) by default."""
    import bmesh as _bm
    verts = []
    for i in range(teeth * 2):
        a = math.tau * i / (teeth * 2)
        r = radius if i % 2 == 0 else radius * 0.88
        a += 0.035 if i % 2 == 0 else 0.0
        verts.append((0.0, math.cos(a) * r, math.sin(a) * r))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], [list(range(len(verts)))])
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    sol = obj.modifiers.new("Solid", "SOLIDIFY")
    sol.thickness = thickness
    sol.offset = 0.0
    bpy.context.view_layer.objects.active = obj
    apply_modifiers(obj)
    obj.location = loc
    _finish(obj, zone, 0.0)
    hub = cylinder(radius * 0.22, thickness * 3, loc, "metal", axis="X", verts=12, bevel=0.005)
    nut = cylinder(radius * 0.09, thickness * 4, loc, "secondary", axis="X", verts=6, bevel=0.0)
    join_into(obj, [hub, nut])
    obj.name = obj.data.name = name
    return _link(obj, parent)


def race_wheel(radius, width, loc, name="Wheel", parent=None):
    """Chunky combat wheel: thick tyre with tread blocks, recessed rim with spokes, hub cap.
    Axis along X; origin at the wheel centre so it can spin in game."""
    side = 1 if loc[0] > 0 else -1
    tyre = cylinder(radius, width, loc, "rubber", axis="X", verts=20, bevel=0.035, name=name)
    parts_ = []
    treads = 10 if DISTANT else 22
    for i in range(treads):  # shallow tread blocks: grip texture, not gear teeth
        ang = i / treads * math.tau
        y, z = math.cos(ang) * radius, math.sin(ang) * radius
        parts_.append(box((width * 0.78, 0.05, 0.018), (loc[0], loc[1] + y, loc[2] + z), "rubber", bevel=0.0, rot=(ang + math.pi / 2, 0, 0)))
    rim_x = loc[0] + side * width * 0.08
    parts_.append(cylinder(radius * 0.62, width * 0.9, (rim_x, loc[1], loc[2]), "secondary", axis="X", verts=20, bevel=0.01))
    parts_.append(cylinder(radius * 0.5, width * 0.95, (rim_x, loc[1], loc[2]), "metal", axis="X", verts=20, bevel=0.005))
    for i in range(5):
        ang = i / 5 * math.tau
        parts_.append(box((0.03, radius * 0.08, radius * 0.42), (loc[0] + side * width * 0.5, loc[1] + math.cos(ang) * radius * 0.25,
                                                               loc[2] + math.sin(ang) * radius * 0.25), "secondary", bevel=0.0, rot=(ang, 0, 0)))
    parts_.append(cylinder(radius * 0.16, width * 1.08, loc, "accent", axis="X", verts=10, bevel=0.005))
    join_into(tyre, parts_)
    set_origin(tyre, loc)
    return _link(tyre, parent)


def bolt(loc, axis="Z", radius=0.025, parent=None):
    return cylinder(radius, 0.02, loc, "accent", axis=axis, verts=6, bevel=0.0, parent=parent, name="Bolt")


def bolts_on_rect(center, size_x, size_y, z, inset=0.06, parent=None):
    cx, cy = center
    for sx in (-1, 1):
        for sy in (-1, 1):
            bolt((cx + sx * (size_x / 2 - inset), cy + sy * (size_y / 2 - inset), z), parent=parent)


def plate(size, loc, zone="secondary", bolts=True, rot=(0, 0, 0), parent=None, name="Plate"):
    """Armour plate with corner bolts. Plates stay separate objects so they can break off in damage states."""
    p = box(size, loc, zone, bevel=0.015, rot=rot, name=name)
    if bolts and rot == (0, 0, 0):
        heads = []
        cx, cy = loc[0], loc[1]
        for sx in (-1, 1):
            for sy in (-1, 1):
                heads.append(bolt((cx + sx * (size[0] / 2 - 0.05), cy + sy * (size[1] / 2 - 0.05), loc[2] + size[2] / 2 + 0.005)))
        join_into(p, heads)
    return _link(p, parent)


def vent(width, depth, loc, slats=5, parent=None):
    """Grille of slats on a recessed frame."""
    frame = box((width, depth, 0.03), loc, "secondary", bevel=0.008, name="VentFrame")
    gap = depth / (slats + 1)
    parts = []
    for i in range(slats):
        y = loc[1] - depth / 2 + gap * (i + 1)
        parts.append(box((width * 0.85, gap * 0.45, 0.02), (loc[0], y, loc[2] + 0.025), "metal", bevel=0.0,
                         rot=(math.radians(25), 0, 0), name="Slat"))
    join_into(frame, parts)
    return _link(frame, parent)


def piston(start, end, radius=0.04, parent=None):
    """Hydraulic piston from start to end: thick barrel, thin chrome rod."""
    a, b = Vector(start), Vector(end)
    mid = a.lerp(b, 0.55)
    length = (b - a).length
    direction = (b - a).normalized()
    objs = []
    for (p0, p1, r, zone) in ((a, mid, radius, "secondary"), (mid, b, radius * 0.55, "accent")):
        seg = Vector(p1) - Vector(p0)
        bpy.ops.mesh.primitive_cylinder_add(vertices=6 if DISTANT else 12, radius=r, depth=seg.length, location=(Vector(p0) + Vector(p1)) / 2)
        obj = bpy.context.active_object
        obj.rotation_mode = "QUATERNION"
        obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(direction)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        objs.append(_link(_finish(obj, zone, 0.005, segments=1, name="Piston"), parent))
    return objs


def wheel(radius, width, loc, parent=None, name="Wheel"):
    """Tyre + hub + lug bolts, axis along X. Returned as one object so it can spin in game."""
    tyre = cylinder(radius, width, loc, "rubber", axis="X", verts=20, bevel=0.025, name=name)
    # Tread blocks
    for i in range(12):
        ang = i / 12 * math.tau
        y, z = math.cos(ang) * radius, math.sin(ang) * radius
        b = box((width * 0.9, 0.06, 0.035), (loc[0], loc[1] + y, loc[2] + z), "rubber", bevel=0.0,
                rot=(ang + math.pi / 2, 0, 0), name="Tread")
        join_into(tyre, [b])
    side = 1 if loc[0] > 0 else -1
    hub = cylinder(radius * 0.55, width * 1.05, loc, "accent", axis="X", verts=12, bevel=0.01, name="Hub")
    cap = cylinder(radius * 0.22, width * 1.2, loc, "secondary", axis="X", verts=8, bevel=0.0, name="Cap")
    lugs = []
    for i in range(5):
        ang = i / 5 * math.tau
        lugs.append(bolt((loc[0] + side * width * 0.55, loc[1] + math.cos(ang) * radius * 0.35, loc[2] + math.sin(ang) * radius * 0.35), axis="X"))
    join_into(tyre, [hub, cap] + lugs)
    set_origin(tyre, loc)
    return _link(tyre, parent)


def tread(length, width, height, loc, parent=None, name="Tread"):
    """Tank tread unit: rounded belt with road wheels and track pads."""
    belt = box((width, length, height), loc, "rubber", bevel=height * 0.45, name=name)
    pads = []
    # Pads only along the flat top and bottom runs, so nothing sticks out past the rounded ends.
    flat = length - height
    n = int(flat / 0.12)
    for i in range(n):
        y = loc[1] - flat / 2 + (i + 0.5) * flat / n
        pads.append(box((width * 0.96, 0.05, 0.025), (loc[0], y, loc[2] + height / 2 + 0.005), "secondary", bevel=0.0))
        pads.append(box((width * 0.96, 0.05, 0.025), (loc[0], y, loc[2] - height / 2 - 0.005), "secondary", bevel=0.0))
    for i in range(4):
        y = loc[1] - flat * 0.42 + i * flat * 0.84 / 3
        pads.append(cylinder(height * 0.26, width * 1.03, (loc[0], y, loc[2]), "metal", axis="X", verts=10))
    join_into(belt, pads)
    return _link(belt, parent)


def socket(name, loc, parent=None):
    """Empty marking where weapons or effects attach (SOCKET_Primary, FX_Smoke...)."""
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = "ARROWS"
    e.empty_display_size = 0.2
    e.location = loc
    bpy.context.collection.objects.link(e)
    return _link(e, parent)

# ---------------------------------------------------------------- utilities


def join_into(target, others):
    if not others:
        return target
    for o in others:
        o.parent = None
    with bpy.context.temp_override(active_object=target, object=target, selected_objects=[target] + others,
                                   selected_editable_objects=[target] + others):
        bpy.ops.object.join()
    return target


def set_origin(obj, point):
    point = Vector(point)
    offset = point - obj.location
    obj.data.transform(__import__("mathutils").Matrix.Translation(-offset))
    obj.location = point


def mirror_x(objs):
    """Duplicates objects mirrored across X (left/right symmetry)."""
    out = []
    for o in objs:
        c = o.copy()
        c.data = o.data.copy()
        bpy.context.collection.objects.link(c)
        c.location.x = -o.location.x
        c.data.transform(__import__("mathutils").Matrix.Scale(-1, 4, (1, 0, 0)))
        c.data.flip_normals()
        out.append(c)
    return out


def triangle_count(objs):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    total = 0
    for o in objs:
        if o.type != "MESH":
            continue
        ev = o.evaluated_get(depsgraph)
        mesh = ev.to_mesh()
        mesh.calc_loop_triangles()
        total += len(mesh.loop_triangles)
        ev.to_mesh_clear()
    return total


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
