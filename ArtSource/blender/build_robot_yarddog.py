"""
Robot "Yard Dog" (Trickster, Common) from the owner's roster art (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots/yard-dog).

  blender -b --factory-startup -P ArtSource/blender/build_robot_yarddog.py -- --out <repo root>

A boxy forklift brawler: two long flat forks with hazard stripes reaching ahead (base weapon: Lifter Forks, they
lift), hydraulic rams above them, red and blue warning lights, big yellow-rimmed wheels, a rear grille.
Simulation radius 1.0 m. Faces -Y; its left is +X. The game loads it as RB_Trickster_YardDog.
"""
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402

HINGE = (0, -0.6, 0.24)


def build():
    root = K.root("RB_Trickster_YardDog")
    s = []
    S = s.append

    S(P.box((0.96, 1.4, 0.34), (0, 0.1, 0.34), "secondary", bevel=0.04))
    S(K.prism([(-0.62, 0.5), (0.8, 0.5), (0.8, 0.7), (-0.42, 0.74), (-0.62, 0.62)], -0.5, 0.5, "primary", bevel=0.02, name="Body"))
    s.extend(K.grille((0, 0.3, 0.73), (0.34, 0.3), slots=4, normal="Z"))
    for x in (-0.36, 0.36):
        s.extend(K.stripes((x, 0.1, 0.725), (0.16, 0.5), "Z", count=2, width=0.04, angle=30))
    # Warning lights: red at the front corners, blue on the flanks
    for side in (1, -1):
        S(K.light((side * 0.42, -0.63, 0.66), (0.1, 0.03, 0.05), "glow_red"))
        S(K.light((side * 0.505, -0.2, 0.56), (0.01, 0.2, 0.05), "glow_blue"))
        for y in (-0.38, 0.55):
            S(K.prism([(y - 0.33, 0.62), (y + 0.33, 0.62), (y + 0.27, 0.72), (y - 0.27, 0.72)], side * 0.5, side * 0.84, "secondary", bevel=0.012, name="Fender"))
    # Fork frame at the front: two uprights and a cross bar
    for x in (-0.3, 0.3):
        S(P.box((0.08, 0.1, 0.5), (x, -0.62, 0.42), "metal", bevel=0.01))
    S(P.box((0.7, 0.08, 0.08), (0, -0.62, 0.66), "hazard", bevel=0.01))
    s.extend(K.grille((0, 0.81, 0.4), (0.56, 0.24), slots=4, normal="Y"))

    # Bolt-on side armour that comes off in the damage states
    K.side_plates(root, s, (0.67, 0.085, 0.755), 1.56, 0.32, tilt=3)

    K.finish_robot(root, s)

    # Base weapon: two long flat forks with hazard stripes and the rams that lift them
    forks = []
    for x in (-0.28, 0.28):
        forks.append(K.prism([(-1.42, 0.06), (-0.62, 0.06), (-0.62, 0.16), (-1.34, 0.12)], x - 0.08, x + 0.08, "metal", bevel=0.008, name="Fork"))
        forks.extend(K.chevrons((x, -1.0, 0.13), 0.6, 0.012, axis="Y", count=5, depth=0.14))
        forks.extend(P.piston((x, -0.62, 0.6), (x, -0.95, 0.2), radius=0.045))
    forks.append(P.box((0.72, 0.08, 0.16), (0, -0.64, 0.18), "secondary", bevel=0.01))
    K.weapon(root, HINGE, forks)

    K.wheels(0.37, 0.32, [("Wheel_FL", 0.68, -0.38), ("Wheel_FR", -0.68, -0.38), ("Wheel_RL", 0.68, 0.55), ("Wheel_RR", -0.68, 0.55)], root)
    K.sockets(root, primary=(0, -1.0, 0.2), addon1=(0.34, 0.0, 0.76), addon2=(-0.34, 0.0, 0.76), smoke=[(0.2, 0.8, 0.5), (-0.2, 0.8, 0.5)])
    return root


def main():
    robot_common.run("RB_Trickster_YardDog", "YardDog", build, height=0.75, distance=4.6, subtitle="Trickster / Common / Lifter Forks")


if __name__ == "__main__":
    main()
