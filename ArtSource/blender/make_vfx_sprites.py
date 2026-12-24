"""
The game's still effect pictures, drawn as light: each is a sum of thin hot lines and their glow, so the core is sharp and
the halo soft. White, with the shape in the alpha: the game gives them their colour (Fx.cs).

  & "D:\\Blender\\blender.exe" -b --factory-startup -P ArtSource/blender/make_vfx_sprites.py -- --out IronClash/Assets/_Game/Resources/Vfx

Sim_Lightning_2x2 (four tangles of branching lightning), Sim_Glint_2x2 (four bursts for the instant of a hit),
Sim_Ring (a shockwave), Sim_Slash (the arc a blade cuts through the air).
Run inside Blender only because its Python has numpy.
"""
import math
import os
import random
import sys

import bpy
import numpy as np


def grid(n):
    x = (np.arange(n) + 0.5) / n * 2 - 1
    return np.meshgrid(x, x)


def strokes(n, segs):
    """Light from line pieces (x0, y0, x1, y1, core width, strength): a hard core and a wide faint glow."""
    X, Y = grid(n)
    core = np.zeros((n, n))
    glow = np.zeros((n, n))
    for x0, y0, x1, y1, w0, w1, s0, s1 in segs:
        dx, dy = x1 - x0, y1 - y0
        L = dx * dx + dy * dy + 1e-9
        t = np.clip(((X - x0) * dx + (Y - y0) * dy) / L, 0, 1)
        d = np.hypot(X - x0 - dx * t, Y - y0 - dy * t)
        w, s = w0 + (w1 - w0) * t, s0 + (s1 - s0) * t
        core = np.maximum(core, s * np.exp(-(d / w) ** 2))
        glow = np.maximum(glow, s * 0.34 / (1 + (d / (w * 3.2)) ** 2))
    return np.clip(core + glow, 0, 1)


def rim(n, a, start=0.8):
    X, Y = grid(n)
    r = np.maximum(np.abs(X), np.abs(Y))
    return a * np.clip((1 - r) / (1 - start), 0, 1) ** 1.5


def bolt(rnd, p, q, wobble, depth):
    pts = [p, q]
    for _ in range(depth):
        out = [pts[0]]
        for a, b in zip(pts, pts[1:]):
            mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
            nx, ny = -(b[1] - a[1]), b[0] - a[0]
            k = rnd.uniform(-wobble, wobble)
            out += [(mx + nx * k, my + ny * k), b]
        pts = out
    return pts


def lightning(n, seed):
    rnd = random.Random(seed)
    segs = []

    def run(p, ang, length, w, s, level):
        q = (p[0] + math.cos(ang) * length, p[1] + math.sin(ang) * length)
        pts = bolt(rnd, p, q, 0.24, 4)
        m = len(pts) - 1
        for i in range(m):
            f0, f1 = 1 - i / m, 1 - (i + 1) / m
            segs.append((*pts[i], *pts[i + 1], w * (0.35 + 0.65 * f0), w * (0.35 + 0.65 * f1), s * (0.25 + 0.75 * f0), s * (0.25 + 0.75 * f1)))
        if level < 2:
            for _ in range(rnd.randint(2, 3)):
                i = rnd.randint(2, m - 3)
                run(pts[i], ang + rnd.choice((-1, 1)) * rnd.uniform(0.4, 1.0), length * rnd.uniform(0.3, 0.55), w * 0.55, s * 0.6, level + 1)

    arms = rnd.randint(3, 4)
    turn = rnd.uniform(0, math.tau)
    at = (rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12))
    for k in range(arms):
        run(at, turn + k * math.tau / arms + rnd.uniform(-0.4, 0.4), rnd.uniform(0.55, 0.85), 0.012, 1.0, 0)
    X, Y = grid(n)
    d = np.hypot(X - at[0], Y - at[1])
    return rim(n, np.clip(strokes(n, segs) + 0.5 * np.exp(-(d / 0.12) ** 2), 0, 1))


def glint(n, seed):
    """An uneven burst: a few long needles, many short ones, a white-hot middle."""
    rnd = random.Random(seed)
    segs = []
    longs = rnd.randint(4, 6)
    turn = rnd.uniform(0, math.tau)
    for k in range(longs + 26):
        long = k < longs
        a = turn + k * math.tau / longs + rnd.uniform(-0.35, 0.35) if long else rnd.uniform(0, math.tau)
        L = rnd.uniform(0.6, 0.92) if long else rnd.uniform(0.16, 0.45)
        w = rnd.uniform(0.012, 0.02) if long else rnd.uniform(0.006, 0.012)
        s = 1.0 if long else rnd.uniform(0.4, 0.8)
        segs.append((0, 0, math.cos(a) * L, math.sin(a) * L, w, 0.0025, s, 0.0))
    X, Y = grid(n)
    d = np.hypot(X, Y)
    return rim(n, np.clip(strokes(n, segs) + 1.1 * np.exp(-(d / 0.1) ** 2) + 0.4 * np.exp(-(d / 0.3) ** 2), 0, 1))


def wave(a, seed, octaves):
    """Smooth noise round a circle: a sum of whole waves, so it meets itself."""
    rnd = random.Random(seed)
    out = np.zeros_like(a)
    for f, amp in octaves:
        for _ in range(3):
            out += amp * np.sin(a * rnd.randint(int(f * 0.7), int(f * 1.3)) + rnd.uniform(0, math.tau)) / 3
    return out


def ring(n):
    X, Y = grid(n)
    r, a = np.hypot(X, Y), np.arctan2(Y, X)
    R = 0.86 + 0.004 * wave(a, 1, ((5, 1), (13, 0.6), (34, 0.4)))
    d = r - R
    power = np.clip(0.72 + 0.5 * wave(a, 2, ((7, 1), (19, 0.7), (60, 0.5))), 0.12, 1)
    front = np.where(d > 0, np.exp(-(d / 0.010) ** 2), np.exp(-(-d / 0.020) ** 2))  # a crisp front
    streak = np.clip(0.7 + 0.5 * wave(a, 3, ((40, 1), (90, 0.9), (150, 0.7))), 0, 1)
    wake = np.where(d < 0, np.exp(d / 0.055), 0) * streak * 0.32  # torn air dragged behind it
    return rim(n, np.clip(front * power + wake * power, 0, 1), 0.94)


def slash(n):
    X, Y = grid(n)
    cy = 0.62
    r, a = np.hypot(X, Y - cy), np.arctan2(X, -(Y - cy))  # 0 straight down
    span = 1.05
    t = np.clip(1 - np.abs(a) / span, 0, 1)
    edge = 1.24
    thick = 0.03 + 0.34 * t ** 1.2
    k = (edge - r) / thick  # 0 at the cutting edge, 1 at the tail of the blur
    lines = np.clip(0.7 + 0.5 * wave(r * 6.0, 5, ((9, 1), (23, 0.8), (51, 0.6))), 0.1, 1)
    body = np.where((k > 0) & (k < 1), (1 - k) ** 1.7 * lines, 0)
    hot = np.exp(-((r - edge) / 0.011) ** 2)
    return rim(n, np.clip(body * 0.75 + hot, 0, 1) * t ** 0.7, 0.9)


def save(path, a):
    h, w = a.shape
    px = np.ones((h, w, 4), np.float32)
    px[..., 3] = np.clip(a, 0, 1)
    img = bpy.data.images.new("S", w, h, alpha=True)
    img.alpha_mode = "STRAIGHT"
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()
    print("WROTE", path, a.shape)


out = os.path.abspath(sys.argv[sys.argv.index("--out") + 1])  # Blender would save a relative path elsewhere
four = lambda f, n, s: np.block([[f(n, s), f(n, s + 1)], [f(n, s + 2), f(n, s + 3)]])
save(os.path.join(out, "Sim_Lightning_2x2.png"), four(lightning, 384, 11))
save(os.path.join(out, "Sim_Glint_2x2.png"), four(glint, 256, 21))
save(os.path.join(out, "Sim_Ring.png"), ring(768))
save(os.path.join(out, "Sim_Slash.png"), slash(384))
