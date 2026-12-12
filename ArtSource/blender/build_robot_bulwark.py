"""
Robot "Bulwark" (Juggernaut, Epic) from the owner's roster art (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots/bulwark).

  blender -b --factory-startup -P ArtSource/blender/build_robot_bulwark.py -- --out <repo root>

A tall armoured cab behind a huge slotted dozer blade (base weapon: Flip Wedge, the blade tips up), orange lamps
in a dark face, a roof grille and handle, wide wheels half hidden by side skirts, red tail lights.
Simulation radius 1.25 m. Faces -Y; its left is +X.
"""
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402

BLADE_HINGE = (0, -0.82, 0.2)


def build():
    root = K.root("RB_Juggernaut_Bulwark")
    s = []
    S = s.append

    S(P.box((1.2, 1.7, 0.34), (0, 0.1, 0.34), "secondary", bevel=0.04))
    # Stepped team-colour body and cab
    S(K.prism([(-0.78, 0.48), (0.95, 0.48), (0.95, 0.72), (-0.6, 0.76)], -0.62, 0.62, "primary", bevel=0.02, name="Body"))
    S(K.prism([(-0.5, 0.74), (0.55, 0.74), (0.5, 1.02), (-0.36, 1.02)], -0.42, 0.42, "secondary", bevel=0.02, name="Cab"))
    S(P.box((0.36, 0.06, 0.12), (0, -0.48, 0.9), "rubber", bevel=0.005))              # visor
    for x in (-0.3, 0.3):
        S(K.light((x, -0.66, 0.7), (0.12, 0.03, 0.06), "glow_orange"))
    s.extend(K.grille((0, 0.15, 1.03), (0.42, 0.42), slots=5, normal="Z"))
    s.extend(K.chevrons((0, 0.15, 1.04), 0.42, 0.012, axis="X", count=5, depth=0.06))
    S(P.box((0.04, 0.04, 0.16), (-0.12, -0.2, 1.1), "metal", bevel=0.0))
    S(P.box((0.04, 0.04, 0.16), (0.12, -0.2, 1.1), "metal", bevel=0.0))
    S(P.box((0.28, 0.04, 0.04), (0, -0.2, 1.18), "metal", bevel=0.0))                  # handle
    # Side skirts over the wheels with hazard stripes
    for side in (1, -1):
        S(K.prism([(-0.78, 0.22), (0.9, 0.22), (0.9, 0.7), (-0.62, 0.72)], side * 0.62, side * 0.92, "primary", bevel=0.02, name="Skirt"))
        s.extend(K.stripes((side * 0.925, 0.1, 0.48), (0.6, 0.3), "X", count=3, width=0.06, angle=35))
    # Rear: tail lights, tow hooks, grille
    for x in (-0.4, 0.4):
        S(K.light((x, 0.96, 0.6), (0.14, 0.03, 0.06), "glow_red"))
        S(P.box((0.06, 0.08, 0.1), (x * 0.6, 0.98, 0.3), "metal", bevel=0.01))
    s.extend(K.grille((0, 0.96, 0.6), (0.4, 0.18), slots=3, normal="Y"))

    # Bolt-on side armour that comes off in the damage states
    K.side_plates(root, s, (0.77, 0.06, 0.775), 1.5, 0.3, tilt=3, zone="secondary")

    K.finish_robot(root, s)

    # Base weapon: the dozer blade, hinged low at the front so it can tip a robot up
    blade = [K.prism([(-1.25, 0.05), (-1.02, 0.05), (-0.86, 0.66), (-0.98, 0.7), (-1.12, 0.32)], -1.0, 1.0, "metal", bevel=0.025, name="Blade")]
    for x in (-0.55, -0.18, 0.18, 0.55):
        blade.append(P.box((0.08, 0.04, 0.2), (x, -1.13, 0.28), "rubber", bevel=0.0))     # slots
    for x in (-0.95, 0.95):
        blade.append(P.box((0.1, 0.3, 0.6), (x, -1.05, 0.36), "secondary", bevel=0.015))  # blade cheeks
    K.weapon(root, BLADE_HINGE, blade)

    K.wheels(0.38, 0.32, [("Wheel_FL", 0.76, -0.5), ("Wheel_FR", -0.76, -0.5), ("Wheel_RL", 0.76, 0.6), ("Wheel_RR", -0.76, 0.6)], root)
    K.sockets(root, primary=(0, -1.05, 0.4), addon1=(0.48, 0.3, 0.82), addon2=(-0.48, 0.3, 0.82), smoke=[(0.3, 0.95, 0.8), (-0.3, 0.95, 0.8)])
    return root


def main():
    robot_common.run("RB_Juggernaut_Bulwark", "Bulwark", build, height=1.05, distance=5.0, subtitle="Juggernaut / Epic / Flip Wedge")


if __name__ == "__main__":
    main()
