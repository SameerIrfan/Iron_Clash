"""
Robot "Anvil" (Juggernaut, Uncommon) from the owner's roster art (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots/anvil).

  blender -b --factory-startup -P ArtSource/blender/build_robot_anvil.py -- --out <repo root>

A low, heavy body with a wide plough at the front and a long hammer arm on a rear hinge, driven by two yellow
hydraulic rams, ending in a block hammer head held high out past the plough (base weapon: Sledge Hammer). The arm is long enough
that the head, held out past the plough, comes down on a robot within the weapon's reach (0.45 m past the front).
Simulation radius 1.15 m. Faces -Y; its left is +X.
"""
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402

HINGE = (0, 0.48, 0.92)


def build():
    root = K.root("RB_Juggernaut_Anvil")
    s = []
    S = s.append

    S(P.box((1.1, 1.6, 0.3), (0, 0.05, 0.32), "secondary", bevel=0.04))
    # Team-colour upper body with grilles on both shoulders
    S(P.loft([(-0.7, [(-0.56, 0.46), (0.56, 0.46), (0.5, 0.62), (-0.5, 0.62)]),
              (0.82, [(-0.56, 0.46), (0.56, 0.46), (0.5, 0.66), (-0.5, 0.66)])], "primary", bevel=0.02, name="Upper"))
    for x in (-0.33, 0.33):
        s.extend(K.grille((x, -0.42, 0.63), (0.24, 0.26), slots=4, normal="Z"))
        s.extend(K.stripes((x, 0.3, 0.665), (0.2, 0.36), "Z", count=2, width=0.05, angle=35))
    # Wide plough at the front, hazard caps at its corners
    S(K.prism([(-1.12, 0.06), (-0.72, 0.06), (-0.66, 0.42), (-0.86, 0.36)], -0.86, 0.86, "metal", bevel=0.02, name="Plough"))
    for x in (-0.78, 0.78):
        S(P.box((0.14, 0.2, 0.2), (x, -0.98, 0.18), "hazard", bevel=0.01))
    # Hinge tower and fenders
    S(P.box((0.42, 0.36, 0.36), (0.0, 0.48, 0.78), "secondary", bevel=0.02))
    for side in (1, -1):
        for y in (-0.48, 0.55):
            S(K.prism([(y - 0.34, 0.6), (y + 0.34, 0.6), (y + 0.28, 0.7), (y - 0.28, 0.7)], side * 0.56, side * 0.9, "secondary", bevel=0.012, name="Fender"))
        S(P.box((0.04, 0.26, 0.14), (side * 0.575, 0.05, 0.4), "hazard", bevel=0.005))
    s.extend(K.grille((0, 0.86, 0.42), (0.5, 0.2), slots=4, normal="Y"))

    # Bolt-on side armour that comes off in the damage states
    K.side_plates(root, s, (0.73, 0.03, 0.745), 1.66, 0.34, tilt=3)

    K.finish_robot(root, s)

    # Base weapon: hammer arm on the rear hinge, rams and the block head held over the nose
    hx, hy, hz = HINGE
    # The arm rises from the hinge to an elbow, then runs forward to the head held high over the nose
    arm = [K.prism([(hy + 0.12, hz - 0.08), (hy + 0.12, hz + 0.12), (0.1, 1.42), (0.1, 1.24)], -0.1, 0.1, "secondary", bevel=0.015, name="ArmRise"),
           K.prism([(0.16, 1.24), (0.16, 1.42), (-1.45, 1.47), (-1.45, 1.33)], -0.09, 0.09, "secondary", bevel=0.015, name="ArmReach")]
    arm.append(P.cylinder(0.13, 0.42, HINGE, "metal", axis="X", verts=16, bevel=0.01))
    arm.append(P.cylinder(0.1, 0.24, (0, 0.12, 1.33), "metal", axis="X", verts=12, bevel=0.01))        # elbow
    arm.append(P.box((0.38, 0.36, 0.4), (0, -1.57, 1.4), "metal", bevel=0.03))                         # hammer head
    arm.extend(K.stripes((0, -0.65, 1.45), (0.16, 0.36), "Z", count=2, width=0.04, angle=35))
    for x in (-0.15, 0.15):
        arm.extend(P.piston((x, 0.34, 0.66), (x, -0.05, 1.28), radius=0.05))
    K.weapon(root, HINGE, arm)

    K.wheels(0.37, 0.32, [("Wheel_FL", 0.74, -0.48), ("Wheel_FR", -0.74, -0.48), ("Wheel_RL", 0.74, 0.55), ("Wheel_RR", -0.74, 0.55)], root)
    K.sockets(root, primary=(0, -1.57, 1.4), addon1=(0.42, -0.1, 0.7), addon2=(-0.42, -0.1, 0.7), smoke=[(0.25, 0.85, 0.6), (-0.25, 0.85, 0.6)])
    return root


def main():
    robot_common.run("RB_Juggernaut_Anvil", "Anvil", build, height=1.2, distance=5.2, subtitle="Juggernaut / Uncommon / Sledge Hammer")


if __name__ == "__main__":
    main()
