"""
Robot "Riveter" (Brawler, Rare, wheels in the owner's art) from ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots/riveter.

  blender -b --factory-startup -P ArtSource/blender/build_robot_riveter.py -- --out <repo root>

A riveted armoured box: two heavy side jaws sloping down to the front, a tunnel between them housing a square
piston ram (base weapon: Piston Ram), two flat prongs below, a raised spine and a rear spoiler bar.
Simulation radius 1.0 m. Faces -Y; its left is +X.
"""
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402


def build():
    root = K.root("RB_Brawler_Riveter")
    s = []
    S = s.append

    S(P.box((1.06, 1.5, 0.3), (0, 0.05, 0.32), "secondary", bevel=0.04))                    # lower hull
    # Side jaws: team-colour armour sloping down to the front, riveted along the top edge
    for side in (1, -1):
        S(K.prism([(-0.92, 0.14), (0.78, 0.14), (0.78, 0.66), (-0.3, 0.7), (-0.82, 0.36)], side * 0.2, side * 0.56, "primary", bevel=0.02, name="Jaw"))
        s.extend(K.rivets((side * 0.38, -0.72, 0.43), (side * 0.38, 0.7, 0.71), 7))
        s.extend(K.stripes((side * 0.38, -0.05, 0.705), (0.22, 0.4), "Z", count=2, width=0.05, angle=35))
        # Fenders over the wheels
        for y in (-0.48, 0.52):
            S(K.prism([(y - 0.33, 0.6), (y + 0.33, 0.6), (y + 0.27, 0.7), (y - 0.27, 0.7)], side * 0.56, side * 0.84, "secondary", bevel=0.012, name="Fender"))
    # Raised spine with a vent, and the rear spoiler bar with a hazard top
    S(P.box((0.36, 1.05, 0.12), (0, 0.15, 0.74), "primary", bevel=0.02))
    s.extend(K.grille((0, -0.1, 0.81), (0.26, 0.3), slots=4, normal="Z"))
    # Low rear spoiler: an angled plate on two short struts, hazard-striped along its top
    for x in (-0.3, 0.3):
        S(P.box((0.06, 0.1, 0.12), (x, 0.7, 0.78), "secondary", bevel=0.01))
    S(K.prism([(0.6, 0.82), (0.86, 0.82), (0.86, 0.9), (0.66, 0.88)], -0.46, 0.46, "secondary", bevel=0.015, name="Spoiler"))
    s.extend(K.chevrons((0, 0.76, 0.9), 0.9, 0.015, axis="X", count=7, depth=0.18))
    # Tunnel roof and back plate the ram slides in
    S(P.box((0.42, 0.5, 0.06), (0, -0.55, 0.62), "secondary", bevel=0.01))
    S(P.box((0.42, 0.06, 0.4), (0, -0.3, 0.38), "metal", bevel=0.01))
    # Two flat prongs below the tunnel
    for x in (-0.3, 0.3):
        S(K.prism([(-1.2, 0.1), (-0.7, 0.1), (-0.7, 0.2), (-1.12, 0.14)], x - 0.07, x + 0.07, "metal", bevel=0.01, name="Prong"))
    # Rear grille
    s.extend(K.grille((0, 0.81, 0.4), (0.6, 0.22), slots=4, normal="Y"))
    s.extend(K.chevrons((0, 0.82, 0.2), 0.9, 0.08, axis="X", count=7, depth=0.02))

    # Bolt-on side armour that comes off in the damage states
    K.side_plates(root, s, (0.7, 0.02, 0.74), 1.62, 0.3, tilt=3)

    K.finish_robot(root, s)

    # Base weapon: square ram head on a piston, punching forward along the tunnel
    ram = [P.box((0.34, 0.3, 0.32), (0, -0.78, 0.38), "metal", bevel=0.03),
           P.box((0.36, 0.04, 0.34), (0, -0.62, 0.38), "secondary", bevel=0.01)]
    ram.extend(P.piston((0, -0.32, 0.38), (0, -0.62, 0.38), radius=0.07))
    K.weapon(root, (0, -0.62, 0.38), ram)

    K.wheels(0.36, 0.3, [("Wheel_FL", 0.7, -0.48), ("Wheel_FR", -0.7, -0.48), ("Wheel_RL", 0.7, 0.52), ("Wheel_RR", -0.7, 0.52)], root)
    K.sockets(root, primary=(0, -0.62, 0.38), addon1=(0.38, -0.2, 0.78), addon2=(-0.38, -0.2, 0.78), smoke=[(0.2, 0.8, 0.5), (-0.2, 0.8, 0.5)])
    return root


def main():
    robot_common.run("RB_Brawler_Riveter", "Riveter", build, height=0.85, distance=4.4, subtitle="Brawler / Rare / wheels / Piston Ram")


if __name__ == "__main__":
    main()
