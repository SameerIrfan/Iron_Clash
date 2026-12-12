"""
Robot "IronCrusher" (Vanguard, Uncommon) from the owner's roster art (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots/ironcrusher).

  blender -b --factory-startup -P ArtSource/blender/build_robot_ironcrusher.py -- --out <repo root>

A low, flat wedge-bot: a long ribbed ramp reaching the ground far ahead (base weapon: Flip Wedge, tips up),
a flat deck with hazard-striped corner caps, a triangular rear fin, blue LED strips along the flanks.
Simulation radius 1.1 m. Faces -Y; its left is +X.
"""
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402

HINGE = (0, -0.42, 0.42)


def build():
    root = K.root("RB_Vanguard_IronCrusher")
    s = []
    S = s.append

    S(P.box((1.0, 1.5, 0.32), (0, 0.22, 0.32), "secondary", bevel=0.04))
    S(P.box((1.06, 1.36, 0.1), (0, 0.26, 0.53), "primary", bevel=0.02))                 # flat deck
    s.extend(K.grille((0, 0.3, 0.585), (0.4, 0.4), slots=4, normal="Z"))
    for x in (-0.44, 0.44):
        for y in (-0.36, 0.86):
            S(P.box((0.2, 0.2, 0.12), (x, y, 0.6), "hazard", bevel=0.015))
            s.extend(K.chevrons((x, y, 0.665), 0.18, 0.012, axis="X", count=3, depth=0.18))
    # Triangular rear fin
    S(K.prism([(0.55, 0.58), (0.95, 0.58), (0.78, 0.92)], -0.04, 0.04, "secondary", bevel=0.01, name="Fin"))
    # Flanks: blue LED strips between the wheels, fenders
    for side in (1, -1):
        for z in (0.26, 0.4):
            S(K.light((side * 0.505, 0.24, z), (0.01, 0.4, 0.035), "glow_blue"))
        for y in (-0.22, 0.72):
            S(K.prism([(y - 0.3, 0.55), (y + 0.3, 0.55), (y + 0.24, 0.62), (y - 0.24, 0.62)], side * 0.5, side * 0.78, "secondary", bevel=0.012, name="Fender"))
    s.extend(K.grille((0, 0.98, 0.38), (0.5, 0.2), slots=3, normal="Y"))

    # Bolt-on side armour that comes off in the damage states
    K.side_plates(root, s, (0.67, 0.25, 0.69), 1.5, 0.24, tilt=3)

    K.finish_robot(root, s)

    # Base weapon: the long ribbed ramp, hinged at the deck's front edge
    wedge = [K.prism([(-1.45, 0.04), (-0.42, 0.34), (-0.42, 0.44), (-1.45, 0.08)], -0.6, 0.6, "metal", bevel=0.02, name="Ramp")]
    for x in (-0.3, 0.0, 0.3):
        wedge.append(K.prism([(-1.3, 0.1), (-0.48, 0.44), (-0.48, 0.52), (-1.2, 0.14)], x - 0.05, x + 0.05, "metal", bevel=0.01, name="Rib"))
    wedge.append(P.cylinder(0.06, 1.1, HINGE, "secondary", axis="X", verts=12, bevel=0.005))
    K.weapon(root, HINGE, wedge)

    K.wheels(0.33, 0.28, [("Wheel_FL", 0.64, -0.22), ("Wheel_FR", -0.64, -0.22), ("Wheel_RL", 0.64, 0.72), ("Wheel_RR", -0.64, 0.72)], root,
             rim_ring=None)
    K.sockets(root, primary=(0, -0.9, 0.3), addon1=(0.36, 0.0, 0.62), addon2=(-0.36, 0.0, 0.62), smoke=[(0.2, 0.98, 0.5), (-0.2, 0.98, 0.5)])
    return root


def main():
    robot_common.run("RB_Vanguard_IronCrusher", "IronCrusher", build, height=0.6, distance=4.8, subtitle="Vanguard / Uncommon / Flip Wedge")


if __name__ == "__main__":
    main()
