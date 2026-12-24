"""
The bits of metal hits throw off, for the particle systems (Fx.cs): four chips and four heavier scraps in one FBX, each
about 1 m long (the particles scale them down), with bevelled edges that catch the light.

  & "D:\\Blender\\blender.exe" -b --factory-startup -P ArtSource/blender/make_vfx_scraps.py -- --out IronClash/Assets/_Game/Resources/Vfx/FxScraps.fbx
"""
import math
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete()


def made(name, bm):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    lo = Vector([min(v.co[i] for v in bm.verts) for i in range(3)])
    hi = Vector([max(v.co[i] for v in bm.verts) for i in range(3)])
    k = 1 / max(hi - lo)
    for v in bm.verts:
        v.co = (v.co - (lo + hi) / 2) * k
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    print("PIECE", name, sum(len(p.vertices) - 2 for p in me.polygons), "triangles")


def plate(name, outline, thick, bend=0.0, twist=0.0, cuts=0, bevel=0.03, seed=1):
    """A torn piece of plate: an outline given thickness, a bevel, then bent and twisted along its length."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    face = bm.faces.new([bm.verts.new((x, y, 0)) for x, y in outline])
    up = bmesh.ops.extrude_face_region(bm, geom=[face])
    bmesh.ops.translate(bm, vec=(0, 0, thick), verts=[g for g in up["geom"] if isinstance(g, bmesh.types.BMVert)])
    for i in range(cuts):
        x = min(p[0] for p in outline) + (i + 1) / (cuts + 1) * (max(p[0] for p in outline) - min(p[0] for p in outline))
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(x, 0, 0), plane_no=(1, 0, 0))
    if bevel:
        sharp = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 1.0]
        bmesh.ops.bevel(bm, geom=sharp, offset=bevel, segments=1, affect="EDGES", profile=0.5, clamp_overlap=True)
    for v in bm.verts:
        v.co.z += bend * v.co.x * v.co.x + rnd.uniform(-1, 1) * thick * 0.08
        v.co = Matrix.Rotation(twist * v.co.x, 3, "X") @ v.co
    made(name, bm)


def swarf(name, turns=1.4, seg=14):
    """A curl of cut metal, as a saw throws."""
    bm = bmesh.new()
    rows = []
    for i in range(seg + 1):
        t = i / seg
        a = t * turns * math.tau
        r = 0.22 + 0.16 * t
        w = 0.13 * math.sin(math.pi * min(1, t * 1.3 + 0.12)) + 0.02
        x = t * 0.75
        rows.append([bm.verts.new((x + s * w, r * math.cos(a), r * math.sin(a))) for s in (-1, 1)])
    for a, b in zip(rows, rows[1:]):
        f = bm.faces.new((a[0], a[1], b[1], b[0]))
        f.smooth = True
    up = bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.03)
    made(name, bm)


def prism(bm, sides, r0, r1, z0, z1, turn=0.0):
    a = [bm.verts.new((r0 * math.cos(turn + i * math.tau / sides), r0 * math.sin(turn + i * math.tau / sides), z0)) for i in range(sides)]
    b = [bm.verts.new((r1 * math.cos(turn + i * math.tau / sides), r1 * math.sin(turn + i * math.tau / sides), z1)) for i in range(sides)]
    for i in range(sides):
        bm.faces.new((a[i], a[(i + 1) % sides], b[(i + 1) % sides], b[i]))
    return a, b


def bolt(name):
    bm = bmesh.new()
    for r0, r1, z0, z1, n in ((0.24, 0.27, 0.0, 0.03, 6), (0.27, 0.27, 0.03, 0.17, 6), (0.27, 0.22, 0.17, 0.21, 6), (0.13, 0.13, -0.66, 0.0, 8), (0.09, 0.13, -0.72, -0.66, 8)):
        a, b = prism(bm, n, r0, r1, z0, z1)
        bm.faces.new(a[::-1])
        bm.faces.new(b)
    made(name, bm)


def nut(name):
    bm = bmesh.new()
    a, b = prism(bm, 6, 0.5, 0.5, -0.18, 0.18)
    c, d = prism(bm, 6, 0.27, 0.27, -0.18, 0.18)
    for i in range(6):
        j = (i + 1) % 6
        bm.faces.new((a[i], a[j], c[j], c[i]))
        bm.faces.new((b[i], b[j], d[j], d[i]))
    made(name, bm)


def gear(name):
    """A broken piece of a gear wheel, four teeth long."""
    pts = []
    teeth, step = 4, 0.3
    for i in range(teeth):
        a = i * step
        pts += [(1.0, a), (1.22, a + 0.05), (1.22, a + 0.15), (1.0, a + 0.2)]
    pts += [(0.62, teeth * step - 0.12), (0.7, teeth * step * 0.5), (0.58, 0.1)]
    plate(name, [(r * math.cos(a), r * math.sin(a)) for r, a in pts], 0.2, bevel=0.0)


plate("Chip0", [(-0.5, -0.05), (-0.1, -0.16), (0.5, -0.02), (0.15, 0.12), (-0.2, 0.09)], 0.05, bend=0.5, twist=0.8, cuts=2, bevel=0.012)
plate("Chip1", [(-0.4, -0.3), (0.35, -0.22), (0.5, 0.1), (0.0, 0.36), (-0.22, 0.12)], 0.07, bend=0.25, twist=0.4, cuts=1, bevel=0.018, seed=2)
swarf("Chip2")
plate("Chip3", [(-0.5, -0.03), (0.2, -0.09), (0.5, 0.0), (0.1, 0.07)], 0.04, bend=-0.7, twist=1.4, cuts=3, bevel=0.0, seed=4)
plate("Scrap0", [(-0.5, -0.32), (-0.05, -0.38), (0.12, -0.26), (0.46, -0.34), (0.5, 0.05), (0.3, 0.16), (0.36, 0.34), (-0.12, 0.3), (-0.3, 0.38), (-0.52, 0.1)],
      0.07, bend=0.55, twist=0.5, cuts=3, bevel=0.016, seed=5)
bolt("Scrap1")
nut("Scrap2")
gear("Scrap3")
out = sys.argv[sys.argv.index("--out") + 1]
bpy.ops.export_scene.fbx(filepath=out, object_types={"MESH"}, mesh_smooth_type="FACE", bake_anim=False, axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL")
