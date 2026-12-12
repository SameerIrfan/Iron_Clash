"""
Robot "Bolt" (Brawler, Common, wheels) from the owner's roster art (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots/bolt).

  blender -b --factory-startup -P ArtSource/blender/build_robot_bolt.py -- --out <repo root>

A wide, low brawler on four tall off-road wheels tucked under its armour: a big hexagonal team-colour deck with
two hazard stripes and a vent slot, a wide dark front block whose corners carry two glowing shock claws (base
weapon: Shock Claws), angled armour over the wheels and twin honeycomb grilles at the back.
Simulation radius 0.9 m. Faces -Y; its left is +X.
"""
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402


def build():
    root = K.root("RB_Brawler_Bolt")
    s = []
    S = s.append

    # Lower hull (dark) and sloping upper sides
    S(P.box((1.0, 1.36, 0.32), (0, 0.0, 0.34), "secondary", bevel=0.04))
    S(P.loft([(-0.66, [(-0.5, 0.48), (0.5, 0.48), (0.56, 0.56), (-0.56, 0.56)]),
              (0.7, [(-0.5, 0.48), (0.5, 0.48), (0.56, 0.56), (-0.56, 0.56)])], "secondary", bevel=0.015, name="Shoulders"))
    # Big hexagonal deck in team colour, pointed at the sides, with stripes, vent and rivets
    S(K.hexplate((0, 0.02, 0.56), 0.64, 0.74, 0.1, "primary", bevel=0.025))
    s.extend(K.stripes((0.05, 0.16, 0.665), (0.56, 0.6), "Z", count=2, width=0.08, angle=-38))
    s.extend(K.grille((0, -0.42, 0.66), (0.32, 0.12), slots=3, normal="Z"))
    for x, y in ((-0.5, -0.2), (0.5, -0.2), (-0.5, 0.25), (0.5, 0.25), (-0.18, 0.6), (0.18, 0.6), (-0.18, -0.62), (0.18, -0.62)):
        S(P.bolt((x, y, 0.665), radius=0.02))
    S(P.box((0.36, 0.16, 0.08), (0, 0.66, 0.66), "secondary", bevel=0.015))   # rear hatch

    # Wide front block with a bolted face plate and angled corner armour
    S(K.prism([(-0.88, 0.12), (-0.64, 0.12), (-0.62, 0.52), (-0.76, 0.5)], -0.44, 0.44, "secondary", bevel=0.02, name="FrontBlock"))
    S(P.box((0.34, 0.04, 0.22), (0, -0.885, 0.26), "metal", bevel=0.01))
    for x in (-0.12, 0.12):
        for z in (0.19, 0.33):
            S(P.bolt((x, -0.91, z), axis="Y", radius=0.02))
    for side in (1, -1):
        S(K.prism([(-0.82, 0.14), (-0.6, 0.14), (-0.58, 0.54), (-0.72, 0.5)], side * 0.44, side * 0.56, "secondary", bevel=0.015, name="Corner"))
        # Angled armour over each wheel, front and rear
        for y in (-0.5, 0.5):
            S(K.prism([(y - 0.32, 0.6), (y + 0.32, 0.6), (y + 0.24, 0.7), (y - 0.24, 0.7)], side * 0.52, side * 0.84, "secondary", bevel=0.015, name="Fender"))
        S(P.box((0.06, 0.3, 0.12), (side * 0.6, 0.0, 0.52), "hazard", bevel=0.01))   # hazard tag between the wheels
        s.extend(K.chevrons((side * 0.635, 0.0, 0.52), 0.26, 0.1, axis="Y", count=3, depth=0.008))

    # Rear: twin honeycomb grilles framed in hazard yellow, bumper
    for x in (-0.27, 0.27):
        S(P.box((0.3, 0.04, 0.18), (x, 0.69, 0.44), "hazard", bevel=0.01))
        S(P.box((0.24, 0.05, 0.13), (x, 0.695, 0.44), "rubber", bevel=0.0))
        for i in range(3):
            S(P.cylinder(0.026, 0.06, (x - 0.07 + i * 0.07, 0.7, 0.44), "metal", axis="Y", verts=6, bevel=0.0))
    S(P.box((0.86, 0.12, 0.14), (0, 0.72, 0.22), "secondary", bevel=0.02))

    # Bolt-on side armour that comes off in the damage states
    K.side_plates(root, s, (0.68, 0.0, 0.745), 1.5, 0.32, tilt=3)

    K.finish_robot(root, s)

    # Base weapon: two thick glowing shock claws at the front block's corners, jabbing forward from this pivot
    claws = [K.claw((x, -0.82, 0.36), 0.42, 0.26, 1 if x > 0 else -1) for x in (0.3, -0.3)]
    for x in (0.3, -0.3):
        claws.append(P.box((0.18, 0.12, 0.22), (x, -0.84, 0.36), "metal", bevel=0.015))
    K.weapon(root, (0, -0.84, 0.36), claws)

    K.wheels(0.37, 0.32, [("Wheel_FL", 0.68, -0.5), ("Wheel_FR", -0.68, -0.5), ("Wheel_RL", 0.68, 0.5), ("Wheel_RR", -0.68, 0.5)], root)
    K.sockets(root, primary=(0, -0.84, 0.36), addon1=(0.36, -0.15, 0.7), addon2=(-0.36, -0.15, 0.7), smoke=[(0.27, 0.72, 0.5), (-0.27, 0.72, 0.5)])
    return root


def main():
    robot_common.run("RB_Brawler_Bolt", "Bolt", build, height=0.75, distance=4.0, subtitle="Brawler / Common / wheels / Shock Claws")


if __name__ == "__main__":
    main()
