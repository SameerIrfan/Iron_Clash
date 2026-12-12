"""
Robot kit: the parts the owner's roster art (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots) has in common, built on parts.py.

  * Off-road wheels: chunky chevron-tread tyres, dark rims with a hazard-yellow ring, bolted hubs.
  * Hazard stripes painted diagonally across a panel, rivet rows, grille slots and glowing light strips.
  * Every robot is a root empty named RB_<Archetype>_<Name>; its base weapon is a mesh named WEAPON_Base with its
    origin at the weapon's pivot, so the game can animate it (swing, jab, lift); a spinning part is a mesh named
    SPIN_<anything> with its origin on its axle. Moving parts are direct children of the root (see weapon()). Wheels are Wheel_* objects with their origin on the axle.

Conventions as parts.py: metres, Z up, robots face -Y, the robot's left is +X.
"""
import math

import bpy
from mathutils import Vector

import parts as P

# Glow zones for the lights in the art: blue LEDs, red tail lights, orange headlamps
P.ZONES.setdefault("glow_blue", ((0.30, 0.62, 1.0, 1), 0.0, 0.3, (0, 0, 0), 3.0))
P.ZONES.setdefault("glow_red", ((1.0, 0.12, 0.08, 1), 0.0, 0.3, (0, 0, 0), 3.0))
P.ZONES.setdefault("glow_orange", ((1.0, 0.62, 0.18, 1), 0.0, 0.3, (0, 0, 0), 3.0))


def root(name):
    r = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(r)
    return r


def empty(name, loc, parent):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = "ARROWS"
    e.empty_display_size = 0.25
    e.location = loc
    bpy.context.collection.objects.link(e)
    e.parent = parent
    return e


def under(objs, parent):
    """Parents meshes to a moving part without moving them (parent at world location, children keep world place)."""
    for o in objs:
        mw = o.matrix_world.copy()
        o.parent = parent
        o.matrix_world = mw
    return objs


def offroad_wheel(radius, width, loc, name, rim_ring="hazard", lugs=12, rim_zone="secondary"):
    """Chunky off-road tyre with chevron lugs and a dark rim ringed in hazard yellow (most of the roster)."""
    side = 1 if loc[0] > 0 else -1
    tyre = P.cylinder(radius * 0.93, width, loc, "rubber", axis="X", verts=20, bevel=0.03, name=name)
    parts = []
    for i in range(lugs):
        ang = i / lugs * math.tau
        y, z = math.cos(ang) * radius * 0.95, math.sin(ang) * radius * 0.95
        for k, sgn in ((0, 1), (1, -1)):  # two blocks per lug, angled into a chevron
            off = (k - 0.5) * width * 0.48
            b = P.box((width * 0.44, 0.09, 0.06), (loc[0] + off, loc[1] + y, loc[2] + z), "rubber", bevel=0.0,
                      rot=(ang + math.pi / 2, 0, sgn * math.radians(14)))
            parts.append(b)
    rim_x = loc[0] + side * width * 0.06
    parts.append(P.cylinder(radius * 0.62, width * 0.92, (rim_x, loc[1], loc[2]), rim_zone, axis="X", verts=16, bevel=0.0))
    if rim_ring:
        parts.append(P.cylinder(radius * 0.5, width * 0.95, (rim_x, loc[1], loc[2]), rim_ring, axis="X", verts=16, bevel=0.0))
        parts.append(P.cylinder(radius * 0.42, width * 0.97, (rim_x, loc[1], loc[2]), rim_zone, axis="X", verts=16, bevel=0.0))
    parts.append(P.cylinder(radius * 0.2, width * 1.02, (rim_x, loc[1], loc[2]), "metal", axis="X", verts=12, bevel=0.006))
    for i in range(5):
        a = i / 5 * math.tau
        parts.append(P.bolt((loc[0] + side * width * 0.5, loc[1] + math.cos(a) * radius * 0.31, loc[2] + math.sin(a) * radius * 0.31), axis="X", radius=0.02))
    P.join_into(tyre, parts)
    P.set_origin(tyre, loc)
    tyre.name = tyre.data.name = name
    return tyre


def wheels(radius, width, positions, parent, **kw):
    """positions: [(name, x, y)], tyre centre at z = radius."""
    out = []
    for name, x, y in positions:
        w = offroad_wheel(radius, width, (x, y, radius), name, **kw)
        w.parent = parent
        out.append(w)
    return out


def stripes(center, size, normal="Z", count=2, width=0.07, angle=40, zone="hazard"):
    """Diagonal hazard stripes painted on a flat panel. normal is the panel's facing axis: X, -X, Y, -Y or Z."""
    cx, cy, cz = center
    u, v = size
    out = []
    step = u / (count + 1)
    for i in range(count):
        off = -u / 2 + step * (i + 1)
        length = v / math.cos(math.radians(angle)) * 0.9
        if normal == "Z":
            b = P.box((width, length, 0.008), (cx + off, cy, cz), zone, bevel=0.0, rot=(0, 0, math.radians(angle)))
        elif normal in ("X", "-X"):
            b = P.box((0.008, width, length), (cx, cy + off, cz), zone, bevel=0.0, rot=(math.radians(angle), 0, 0))
        else:
            b = P.box((width, 0.008, length), (cx + off, cy, cz), zone, bevel=0.0, rot=(0, math.radians(angle), 0))
        out.append(b)
    return out


def chevrons(center, length, height, axis="X", count=5, zone="hazard", alt="secondary", depth=0.012):
    """Alternating hazard band (yellow and black blocks) along a bumper or edge."""
    cx, cy, cz = center
    out = []
    seg = length / count
    for i in range(count):
        o = -length / 2 + seg * (i + 0.5)
        z = zone if i % 2 == 0 else alt
        if axis == "X":
            out.append(P.box((seg * 0.98, depth, height), (cx + o, cy, cz), z, bevel=0.0))
        else:
            out.append(P.box((depth, seg * 0.98, height), (cx, cy + o, cz), z, bevel=0.0))
    return out


def rivets(start, end, n, axis="Z", radius=0.018):
    a, b = Vector(start), Vector(end)
    return [P.bolt(tuple(a.lerp(b, i / max(1, n - 1))), axis=axis, radius=radius) for i in range(n)]


def grille(center, size, slots=5, normal="-Y", zone="secondary"):
    """Recessed grille: a dark frame with horizontal slots (rear and front vents in the art)."""
    cx, cy, cz = center
    w, h = size
    out = []
    if normal in ("-Y", "Y"):
        out.append(P.box((w, 0.03, h), (cx, cy, cz), zone, bevel=0.006))
        gap = h / (slots + 1)
        for i in range(slots):
            out.append(P.box((w * 0.86, 0.035, gap * 0.38), (cx, cy + (-0.006 if normal == "-Y" else 0.006), cz - h / 2 + gap * (i + 1)), "rubber", bevel=0.0))
    else:  # on a top surface
        out.append(P.box((w, h, 0.03), (cx, cy, cz), zone, bevel=0.006))
        gap = h / (slots + 1)
        for i in range(slots):
            out.append(P.box((w * 0.86, gap * 0.38, 0.035), (cx, cy - h / 2 + gap * (i + 1), cz + 0.006), "rubber", bevel=0.0))
    return out


def light(center, size, zone="glow_blue"):
    return P.box(size, center, zone, bevel=0.004)


def hexplate(center, rx, ry, thick, zone="primary", bevel=0.02, name="HexPlate", pointy_sides=True):
    """Six-sided armour plate (Bolt's deck): points at the left and right sides, flat edges front and back."""
    cx, cy, cz = center
    start = 0 if pointy_sides else 30
    pts = [(rx * math.cos(a), ry * math.sin(a)) for a in [math.radians(start + 60 * i) for i in range(6)]]
    # Build as a loft along Z by swapping axes: profile in XY extruded in Z
    verts = [(cx + x, cy + y, cz) for x, y in pts] + [(cx + x * 0.94, cy + y * 0.94, cz + thick) for x, y in pts]
    faces = [tuple(range(6))[::-1], tuple(range(6, 12))] + [(i, (i + 1) % 6, (i + 1) % 6 + 6, i + 6) for i in range(6)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    return P._finish(obj, zone, bevel)


def prism(points_xz, y0, y1, zone="primary", bevel=0.012, name="Prism"):
    """Extrudes a side profile (x is ignored: points are (y, z)) across X from -half to +half: use for blades and wedges seen from the side.
    points_xz here are (y, z) pairs of a closed side outline; y0/y1 are the X extent (left/right)."""
    verts = [(y0, y, z) for y, z in points_xz] + [(y1, y, z) for y, z in points_xz]
    n = len(points_xz)
    faces = [tuple(range(n))[::-1], tuple(range(n, 2 * n))] + [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    return P._finish(obj, zone, bevel)


def claw(base, length, height, side, zone="glow_blue"):
    """Curved glowing claw (Bolt): a tapered blade curving forward and down from base. side +1/-1 bends it inward."""
    bx, by, bz = base
    sections = []
    n = 6
    for i in range(n):
        t = i / (n - 1)
        y = by - t * length
        z = bz - (t ** 1.6) * height
        w = 0.15 * (1 - t * 0.75)
        h = 0.2 * (1 - t * 0.7)
        x = bx - side * t * 0.06
        sections.append((y, [(x - w / 2, z - h / 2), (x + w / 2, z - h / 2), (x + w / 2, z + h / 2), (x - w / 2, z + h / 2)]))
    return P.loft(sections, zone, bevel=0.01, name="Claw")


def side_plates(root_obj, statics, centre, length, width, tilt=4, thick=0.045, standoff=0.015, zone="primary", stripes=3, mounts=3):
    """Bolt-on armour plates that come off in the damage states (ArtBible 5): Plate_L on the robot's left (+X) and its
    mirror Plate_R, each a direct child of the root with its origin at the plate's centre.

    centre: the left plate's centre. The plate runs along Y (length) and across X (width), its outer edge tilted
    down by tilt degrees (about 75 makes an upright plate on a flank). Hazard stripes and bolts on its face. Mount
    brackets (standoff long, under the plate) stay on the chassis, with torn bolt stubs, so the spot reads as stripped
    once the plate is gone."""
    from mathutils import Matrix
    for side, name in ((1, "Plate_L"), (-1, "Plate_R")):
        # Built flat at the world origin, then turned and moved into place
        plate = P.box((width, length, thick), (0, 0, 0), zone, bevel=0.012)
        parts = []
        top = thick / 2 + 0.004
        step = length / (stripes + 1)
        for i in range(stripes):
            y = -length / 2 + step * (i + 1)
            parts.append(P.box((width * 0.92 / math.cos(math.radians(38)), 0.06, 0.008), (0, y, top), "hazard", bevel=0.0,
                               rot=(0, 0, math.radians(38 * side))))
        for x in (-width / 2 + 0.045, width / 2 - 0.045):
            for k in range(4):
                parts.append(P.bolt((x, -length / 2 + 0.06 + k * (length - 0.12) / 3, thick / 2 + 0.006), radius=0.018))
        P.join_into(plate, parts)
        turn = Matrix.Rotation(math.radians(-side * tilt), 4, "Y")  # outer edge down
        plate.data.transform(turn)
        cx, cy, cz = side * centre[0], centre[1], centre[2]
        plate.location = (cx, cy, cz)
        plate.name = plate.data.name = name
        plate.parent = root_obj

        # Brackets under the plate, with the stubs of the bolts that held it
        for k in range(mounts):
            y = -length / 2 + length * (k + 0.5) / mounts
            local = Vector((0, y, -thick / 2 - standoff / 2))
            p = turn @ local
            b = P.box((0.07, 0.08, standoff), (cx + p.x, cy + p.y, cz + p.z), "metal", bevel=0.006,
                      rot=(0, math.radians(-side * tilt), 0))
            statics.append(b)
            q = turn @ Vector((0, y, -thick / 2 + 0.004))
            statics.append(P.box((0.03, 0.03, 0.03), (cx + q.x, cy + q.y, cz + q.z), "accent", bevel=0.0, rot=(0, math.radians(-side * tilt), 0)))


def finish_robot(root_obj, statics, name="Chassis"):
    """Joins static meshes into one chassis under the root (fewer draw calls in game)."""
    chassis = statics[0]
    P.join_into(chassis, statics[1:])
    chassis.name = chassis.data.name = name
    chassis.parent = root_obj
    return chassis


def weapon(root_obj, pivot, meshes, name="WEAPON_Base"):
    """The base weapon as one mesh named WEAPON_Base, a direct child of the root with its origin on the pivot, so the
    game can swing, jab or lift it about that point. Not a mesh under a pivot empty: Unity imports meshes nested under
    an empty turned over (rot 90 about X) and they end up under the floor."""
    w = meshes[0]
    P.join_into(w, meshes[1:])
    P.set_origin(w, pivot)
    w.name = w.data.name = name
    w.parent = root_obj
    return w


def sockets(root_obj, primary, addon1, addon2, smoke):
    P.socket("SOCKET_Primary", primary, root_obj)
    P.socket("SOCKET_AddOn1", addon1, root_obj)
    P.socket("SOCKET_AddOn2", addon2, root_obj)
    for i, s in enumerate(smoke):
        P.socket("FX_Smoke" + ("" if i == 0 else f"_{i + 1}"), s, root_obj)
