"""
The chainsaw's chain, taken off the bar as a part of its own (CHAIN0_48: chain 0, 48 links) so the game can run it round.

The owner models the chain standing still: link after link round a stretched ring, each with its rivets and tooth. Nothing is
reshaped here. Every link only learns its number and whether it is a plate or a rivet or tooth (a second UV channel), and four empties say where the ring lies:
CHAIN0_A and CHAIN0_B its rear and front sprocket, CHAIN0_V the first link's pin, straight out from A, CHAIN0_H the way
the pins point.
Robot.shader (_CHAIN) moves each link along the ring from pin to pin; ride() below is the same sum, and proves on import that
a chain moved on by whole links lies exactly where the owner put it.
"""
import math

import bmesh
import bpy
import numpy as np

PIECES = ["M_Black", "M_Iron", "M_Edge", "M_Iron", "M_Edge", "M_Edge"]  # a link: body, side plate + rivet twice, tooth
RIGID = (2, 4)
MARK = "Link"


def is_bar(name):
    return name.startswith("ChainGuide")


def _islands(me):
    up = list(range(len(me.vertices)))

    def top(a):
        while up[a] != a:
            up[a] = up[up[a]]
            a = up[a]
        return a

    for e in me.edges:
        a, b = top(e.vertices[0]), top(e.vertices[1])
        up[max(a, b)] = min(a, b)
    found = {}
    for i in range(len(up)):
        found.setdefault(top(i), []).append(i)
    zone = {}
    for p in me.polygons:
        zone[top(p.vertices[0])] = me.materials[p.material_index].name.split(".")[0]
    return [(zone[k], v) for k, v in sorted(found.items())]


class Ring:
    """The path of the pins: two straights and two half rounds. A bar that slopes is a level one pushed up as it goes, so
    lengths along it are measured on the flat."""

    def __init__(self, a, b, pin, across, links):
        self.v = pin - a
        along = b - a
        self.radius = np.linalg.norm(self.v)
        self.length = math.hypot(along[0], along[1])
        self.u = along / self.length
        self.mid = (a + b) / 2
        self.total = 2 * self.length + 2 * math.pi * self.radius
        self.pitch = self.total / links
        n = np.cross(self.u, self.v)
        self.n = n / np.linalg.norm(n)
        self.h = across / np.linalg.norm(across)

    def pin(self, s):
        s %= self.total
        half = self.total / 2
        side = -1 if s >= half else 1
        s -= half if s >= half else 0
        turn = max(s - self.length, 0) / self.radius
        return self.mid + side * (self.u * (min(s, self.length) - self.length / 2 + self.radius * math.sin(turn)) + self.v * math.cos(turn))

    def ride(self, pts, link, by, rigid):
        """Points of a link after the chain has run on by so many metres. Plates span from pin to pin; rivets and teeth keep
        their size and hang on the first pin."""
        p0, q0 = self.pin(link * self.pitch), self.pin(link * self.pitch + by)
        t0, t1 = self.pin((link + 1) * self.pitch) - p0, self.pin((link + 1) * self.pitch + by) - q0
        c0, c1 = np.linalg.norm(t0), np.linalg.norm(t1)
        t0, t1 = t0 / c0, t1 / c1
        w0, w1 = np.cross(self.n, t0), np.cross(self.n, t1)
        d = pts - p0
        side = np.outer(d @ self.n / (self.h @ self.n), self.h)
        d = d - side
        return q0 + np.outer(d @ t0 * (1 if rigid else c1 / c0), t1) + np.outer(d @ w0, w1) + side


def split(o, number):
    """Takes the chain off the bar o (its mesh in the robot's space). Returns the chain, its far copy and the empties."""
    me = o.data
    at = np.array([list(v.co) for v in me.vertices])
    parts = _islands(me)
    pieces = [(z, v) for z, v in parts if len(v) == 16 and z != "M_Stripe"]
    links = [pieces[i:i + 6] for i in range(0, len(pieces), 6)]
    if any([z for z, _ in link] != PIECES for link in links):
        raise RuntimeError(f"{o.name}: the chain is not built link by link any more")
    pins = np.array([(at[link[2][1]].mean(0) + at[link[4][1]].mean(0)) / 2 for link in links])
    # The two sprockets: the black washers on both sides of the bar
    hubs = [at[v].mean(0) for z, v in parts if z == "M_Black" and len(v) == 24]
    near = sorted(hubs, key=lambda h: np.linalg.norm(h - pins[0]))
    a, b = (near[0] + near[1]) / 2, (near[2] + near[3]) / 2
    ring = Ring(a, b, pins[0], near[0] - near[1], len(links))

    n = len(links)
    off = max(np.linalg.norm(ring.pin(i * ring.pitch) - pins[i]) for i in range(n))
    step, tooth = 0.0, 0.0
    for i in range(n):
        for piece, on in [(k, 1) for k in range(5)] + [(5, 2)]:  # the teeth lean left and right in turn
            j = i + on
            if j >= n:
                continue  # an odd number of links has one place where two teeth lean the same way
            moved = ring.ride(at[links[i][piece][1]], i, on * ring.pitch, piece in RIGID)
            gap = np.linalg.norm(moved[:, None] - at[links[j][piece][1]][None], axis=2).min(1).max()
            if piece == 5:
                tooth = max(tooth, gap)
            else:
                step = max(step, gap)
    print(f"[chain] {o.name}: {n} links, ring {ring.length:.3f} m by {ring.radius:.3f} m, pins off {off * 1000:.2f} mm, "
          f"a link run on to the next off {step * 1000:.2f} mm, its tooth {tooth * 1000:.2f} mm")
    # A tooth where a sloping bar turns was modelled a little longer; one that runs round keeps its own length
    if off > 0.001 or step > 0.005 or tooth > 0.025:
        raise RuntimeError(f"{o.name}: the chain does not follow its ring")

    owner = {}
    for i, link in enumerate(links):
        for k, (_, verts) in enumerate(link):
            for v in verts:
                owner[v] = (i, k)
    name = f"CHAIN{number}_{n}"
    chain = _part(o, name, lambda f: f.verts[0].index in owner, owner, n)
    # From far away a link is what shows of it: the faces that look out and to the sides, and the tooth
    far = _part(o, name + "_LOW", lambda f: f.verts[0].index in owner and _shows(f, owner[f.verts[0].index], ring), owner, n)
    _keep(o, lambda f: f.verts[0].index not in owner)
    marks = []
    for end, p in (("A", a), ("B", b), ("V", pins[0]), ("H", a + ring.h * 0.1)):
        e = bpy.data.objects.new(f"CHAIN{number}_{end}", None)
        bpy.context.scene.collection.objects.link(e)
        e.location = p
        marks.append(e)
    return chain, far, marks


def _shows(f, of, ring):
    link, piece = of
    if piece in (2, 4):
        return False  # rivets
    p0, p1 = ring.pin(link * ring.pitch), ring.pin((link + 1) * ring.pitch)
    along = (p1 - p0) / np.linalg.norm(p1 - p0)
    middle = (p0 + p1) / 2
    out = np.cross(ring.n, along)
    centre = ring.mid + ring.u * np.clip((middle - ring.mid) @ ring.u / (ring.u @ ring.u), -ring.length / 2, ring.length / 2)
    out = out if out @ (middle - centre) > 0 else -out
    f.normal_update()
    n = np.array(list(f.normal))
    area = f.calc_area()
    if piece == 0:
        return n @ out > 0.9 or abs(n @ ring.n) > 0.9
    if piece in (1, 3):
        side = np.sign((np.array(list(f.calc_center_median())) - ring.mid) @ ring.n)
        return n @ ring.n * side > 0.9
    return n @ along > 0.5 or (area > 1e-4 and (n @ out > 0.5 or abs(n @ ring.n) > 0.9))


def _part(o, name, wanted, owner, n):
    copy = o.copy()
    copy.data = o.data.copy()
    copy.name = copy.data.name = name
    bpy.context.scene.collection.objects.link(copy)
    bm = bmesh.new()
    bm.from_mesh(copy.data)
    mark = bm.loops.layers.uv.new(MARK)
    for f in bm.faces:
        for corner in f.loops:
            if corner.vert.index in owner:
                link, piece = owner[corner.vert.index]
                corner[mark].uv = ((link + 0.5) / n, 0.75 if piece in RIGID else 0.25)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not wanted(f)], context="FACES")
    bm.to_mesh(copy.data)
    bm.free()
    _used_zones(copy)
    return copy


def _keep(o, wanted):
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not wanted(f)], context="FACES")
    bm.to_mesh(o.data)
    bm.free()


def _used_zones(o):
    """Drops the zones the part does not have (the bar's stripes and rim)."""
    used = {p.material_index for p in o.data.polygons}
    for i in reversed(range(len(o.data.materials))):
        if i not in used:
            o.data.materials.pop(index=i)
