"""
Finds where race numbers and stickers fit on each robot, looking straight down (the battle camera sees mostly the top):

  blender -b --factory-startup -P ArtSource/blender/paint_layout.py

Only body paint (M_Primary) counts, away from bolted-on parts, the base weapon and the add-on mounts. Prints the C# rows
of Client/PaintLayout.cs: x, z (metres, forward is +Z), half width, half height, turn (1 = reads along the robot).
"""
import glob
import os

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CELL = 0.02

for path in sorted(glob.glob(os.path.join(ROOT, "IronClash/Assets/_Game/Art/Robots/*/*.fbx"))):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    verts, tris, paint, sockets = [], [], [], []
    for o in bpy.data.objects:
        if o.type == "EMPTY" and o.name.startswith("SOCKET_AddOn"):
            p = o.matrix_world.translation
            sockets.append((-p.x, -p.y))
        if o.type != "MESH":
            continue
        base = len(verts)
        verts += [o.matrix_world @ v.co for v in o.data.vertices]
        o.data.calc_loop_triangles()
        for t in o.data.loop_triangles:
            tris.append([base + i for i in t.vertices])
            paint.append(o.data.materials[t.material_index].name.startswith("M_Primary"))
    bvh = BVHTree.FromPolygons(verts, tris)
    # Unity: x = -Blender x, z = -Blender y
    n = int(3.2 / CELL)
    free = np.zeros((n, n))
    for i in range(n):
        for j in range(n):
            x, z = (j + 0.5) * CELL - 1.6, (i + 0.5) * CELL - 1.6
            loc, normal, idx, _ = bvh.ray_cast(Vector((-x, -z, 5)), Vector((0, 0, -1)))
            if idx is not None and paint[idx] and normal.z > 0.8 and all((x - a) ** 2 + (z - b) ** 2 > 0.2 ** 2 for a, b in sockets):
                free[i, j] = 1
    table = np.zeros((n + 1, n + 1))

    def prepare():
        table[1:, 1:] = free.cumsum(0).cumsum(1)

    def fits(x, z, hw, hh):
        a, b = int(round((z - hh + 1.6) / CELL)), int(round((z + hh + 1.6) / CELL))
        c, d = int(round((x - hw + 1.6) / CELL)), int(round((x + hw + 1.6) / CELL))
        return (table[b, d] - table[a, d] - table[b, c] + table[a, c]) >= 0.93 * (b - a) * (d - c)

    def take(x, z, hw, hh):
        a, b = int(round((z - hh + 1.6) / CELL)), int(round((z + hh + 1.6) / CELL))
        c, d = int(round((x - hw + 1.6) / CELL)), int(round((x + hw + 1.6) / CELL))
        free[a:b, c:d] = 0
        prepare()

    prepare()
    xs = np.round(np.arange(-1.0, 1.01, CELL), 3)
    out = []
    # The number: three digits side by side, as large as fits; flat across the robot if possible
    best = None
    for hh in np.arange(0.20, 0.05, -0.02):
        hw = hh * 1.7
        for turn, (w, h) in ((0, (hw, hh)), (1, (hh, hw))):
            spots = [(abs(x) + 0.3 * abs(z + 0.3), x, z) for x in xs for z in xs if fits(x, z, w, h)]
            if spots:
                _, x, z = min(spots)
                best = (x, z, w, h, turn)
                break
        if best:
            break
    out.append(best)
    take(*best[:4])
    # Stickers: a mirrored pair, then one more
    for pair in (True, False):
        for hh in np.arange(0.19, 0.05, -0.02):
            spots = [(0.4 * abs(z - 0.1) + (0 if pair else abs(x)), x, z) for x in xs for z in xs
                     if fits(x, z, hh, hh) and (not pair or (x > hh and fits(-x, z, hh, hh)))]
            if spots:
                _, x, z = min(spots)
                for s in ((1, -1) if pair else (1,)):
                    out.append((s * x, z, hh, hh, 0))
                    take(s * x, z, hh, hh)
                break
    rows = ", ".join("(%.2ff, %.2ff, %.2ff, %.2ff, %d)" % r for r in out)
    print('ROW ["%s"] = new[] { %s }, // sockets %s' % (os.path.basename(path)[:-4].split("_")[-1], rows, [(round(a, 2), round(b, 2)) for a, b in sockets]), flush=True)
