"""Checks the robots' corner colours against colour blindness (README 7l).

Each set (as in Client/PracticeSession.cs) is shown as a protan, a deutan and a tritan would see it (Machado, Oliveira and
Fernandes 2009, full strength), and the closest two colours are measured apart in CIELAB. Under about 10 two robots are
hard to tell apart; 20 and more is clear at a glance.

    python Tools/colour_check.py
"""
import itertools
import math

# Machado et al. 2009, severity 1.0, on linear RGB
CVD = {
    "protan": [[0.152286, 1.052583, -0.204868], [0.114503, 0.786281, 0.099216], [-0.003882, -0.048116, 1.051998]],
    "deutan": [[0.367322, 0.860646, -0.227968], [0.280085, 0.672501, 0.047413], [-0.011820, 0.042940, 0.968881]],
    "tritan": [[1.255528, -0.076749, -0.178779], [-0.078411, 0.930809, 0.147602], [0.004733, 0.691367, 0.303900]],
}

# Keep in step with PracticeSession: the player first, then RumblePaints / SafeRumble
SETS = {
    "standard": [("red (you)", (0.9, 0.12, 0.08)), ("blue", (0.12, 0.43, 1.0)), ("yellow", (1, 0.78, 0.1)),
                 ("green", (0.2, 0.85, 0.45)), ("purple", (0.72, 0.35, 1)), ("cyan", (0.15, 0.9, 0.95)),
                 ("pink", (1, 0.5, 0.85)), ("grey", (0.85, 0.85, 0.85))],
    "colour-blind": [("red (you)", (0.9, 0.12, 0.08)), ("blue", (0, 0.45, 0.8)), ("yellow", (0.94, 0.89, 0.26)),
                     ("sky blue", (0.34, 0.71, 0.91)), ("reddish purple", (0.8, 0.47, 0.65)),
                     ("bluish green", (0, 0.62, 0.45)), ("white", (0.88, 0.88, 0.88)), ("steel grey", (0.42, 0.43, 0.46))],
    # Team Brawl: the player and two team-mates, then the other three (CrewPaints + FoePaints, SafeCrew + SafeFoes)
    "team brawl, standard": [("red (you)", (0.9, 0.12, 0.08)), ("orange", (1, 0.55, 0.12)), ("yellow", (1, 0.82, 0.15)),
                             ("blue", (0.12, 0.43, 1.0)), ("cyan", (0.15, 0.9, 0.95)), ("violet", (0.62, 0.4, 1))],
    "team brawl, colour-blind": [("red (you)", (0.9, 0.12, 0.08)), ("orange", (0.9, 0.62, 0)), ("yellow", (0.94, 0.89, 0.26)),
                                 ("blue", (0, 0.45, 0.8)), ("sky blue", (0.34, 0.71, 0.91)), ("bluish green", (0, 0.62, 0.45))],
}


def linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def lab(rgb):
    r, g, b = rgb
    x = (0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.9505
    y = 0.2126 * r + 0.7152 * g + 0.0722 * b
    z = (0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.089

    def f(t):
        return t ** (1 / 3) if t > 0.008856 else 7.787 * t + 16 / 116

    return 116 * f(y) - 16, 500 * (f(x) - f(y)), 200 * (f(y) - f(z))


def seen(rgb, m):
    lin = [linear(c) for c in rgb]
    return [max(0.0, min(1.0, sum(m[i][j] * lin[j] for j in range(3)))) for i in range(3)]


for name, colours in SETS.items():
    print(name)
    for kind, m in CVD.items():
        labs = [lab(seen(c, m)) for _, c in colours]
        pairs = sorted((math.dist(labs[i], labs[j]), i, j) for i, j in itertools.combinations(range(len(colours)), 2))
        d, i, j = pairs[0]
        you = min(math.dist(labs[0], labs[k]) for k in range(1, len(colours)))
        print(f"  {kind}: closest two {d:5.1f} ({colours[i][0]} / {colours[j][0]}), you to the nearest {you:5.1f}")
