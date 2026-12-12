"""
Robot "RoboRage" (Ripper, Rare) from the owner's roster art (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots/roborage).

  blender -b --factory-startup -P ArtSource/blender/build_robot_roborage.py -- --out <repo root>

A long, boxy saw-bot: a big vertical buzz saw at the nose between two hazard-capped armour cheeks (base weapon:
Buzz Saw, spins), an open top bay with a chain run and motors, flame graphics on the flanks and race wheels.
Simulation radius 0.95 m. Faces -Y; its left is +X.
"""
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402

SAW = (0, -1.02, 0.44)


def build():
    root = K.root("RB_Ripper_RoboRage")
    s = []
    S = s.append

    S(P.box((0.9, 1.9, 0.18), (0, 0.05, 0.2), "secondary", bevel=0.02))
    # Flanks: tall team-colour side boxes, open between them
    for side in (1, -1):
        S(K.prism([(-0.82, 0.14), (0.98, 0.14), (0.98, 0.6), (0.2, 0.66), (-0.74, 0.62)], side * 0.26, side * 0.5, "primary", bevel=0.02, name="Flank"))
        # Flame graphic: three hazard-yellow tongues along each flank
        for i, (y, l) in enumerate(((0.05, 0.42), (0.2, 0.34), (0.32, 0.24))):
            S(K.prism([(y, 0.34 + i * 0.04), (y + l, 0.4 + i * 0.03), (y + l * 0.3, 0.44 + i * 0.03)], side * 0.5, side * 0.51, "hazard", bevel=0.0, name="Flame"))
        # Front cheeks around the saw, hazard caps
        S(K.prism([(-1.0, 0.16), (-0.7, 0.16), (-0.7, 0.62), (-0.92, 0.56)], side * 0.12, side * 0.3, "secondary", bevel=0.015, name="Cheek"))
        S(P.box((0.2, 0.08, 0.2), (side * 0.38, -0.84, 0.5), "hazard", bevel=0.01))
    # Open bay: motors, chain run up to the saw, cross members
    for x in (-0.12, 0.12):
        S(P.cylinder(0.08, 0.4, (x, 0.35, 0.38), "metal", axis="Y", verts=12, bevel=0.005))
    for i in range(10):
        S(P.box((0.06, 0.06, 0.03), (0, -0.1 - i * 0.07, 0.5 + i * 0.006), "metal", bevel=0.0))
    for y in (-0.55, 0.0, 0.7):
        S(P.box((0.54, 0.05, 0.05), (0, y, 0.62), "metal", bevel=0.005))
    S(P.box((0.36, 0.24, 0.12), (0, 0.72, 0.5), "secondary", bevel=0.01))
    s.extend(K.grille((0, 1.0, 0.36), (0.5, 0.24), slots=4, normal="Y"))

    # Bolt-on side armour that comes off in the damage states
    K.side_plates(root, s, (0.38, 0.1, 0.69), 1.4, 0.26, tilt=5, standoff=0.04)

    K.finish_robot(root, s)

    # Base weapon: the buzz saw (SPIN_Saw spins) on a short fork
    saw = P.saw_disc(0.42, 0.03, SAW, teeth=32, name="SPIN_Saw")   # origin on its axle
    saw.parent = root
    K.weapon(root, SAW, [P.box((0.1, 0.36, 0.08), (0, -0.84, 0.44), "metal", bevel=0.01, name="SawFork")])

    for name, x, y, r, w in (("Wheel_FL", 0.62, -0.42, 0.3, 0.26), ("Wheel_FR", -0.62, -0.42, 0.3, 0.26),
                             ("Wheel_RL", 0.62, 0.62, 0.32, 0.28), ("Wheel_RR", -0.62, 0.62, 0.32, 0.28)):
        wh = P.race_wheel(r, w, (x, y, r), name=name)
        wh.name = wh.data.name = name
        wh.parent = root
    K.sockets(root, primary=SAW, addon1=(0.38, 0.2, 0.7), addon2=(-0.38, 0.2, 0.7), smoke=[(0.2, 1.0, 0.5), (-0.2, 1.0, 0.5)])
    return root


def main():
    robot_common.run("RB_Ripper_RoboRage", "RoboRage", build, height=0.7, distance=4.6, subtitle="Ripper / Rare / Buzz Saw")


if __name__ == "__main__":
    main()
