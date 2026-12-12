"""
Robot "Dart" (Striker, Common) from the owner's roster art (ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots/dart).

  blender -b --factory-startup -P ArtSource/blender/build_robot_dart.py -- --out <repo root>

A slim racer: a long twin-blade spike lance (base weapon: Spike Lance), a narrow fuselage with a dark canopy,
front pods with blue LED eyes, a tall rear fin and race wheels, the rear pair larger.
Simulation radius 0.8 m. Faces -Y; its left is +X.
"""
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402


def build():
    root = K.root("RB_Striker_Dart")
    s = []
    S = s.append

    # Fuselage: tapers to the nose, team colour on top
    S(P.loft([(-0.72, [(-0.16, 0.14), (0.16, 0.14), (0.12, 0.34), (-0.12, 0.34)]),
              (-0.1, [(-0.3, 0.12), (0.3, 0.12), (0.26, 0.48), (-0.26, 0.48)]),
              (0.62, [(-0.3, 0.12), (0.3, 0.12), (0.26, 0.5), (-0.26, 0.5)])], "primary", bevel=0.015, name="Fuselage"))
    S(P.loft([(-0.36, [(-0.13, 0.46), (0.13, 0.46), (0.08, 0.6), (-0.08, 0.6)]),
              (0.12, [(-0.16, 0.48), (0.16, 0.48), (0.11, 0.66), (-0.11, 0.66)])], "rubber", bevel=0.01, name="Canopy"))
    # Front pods with LED eyes, faceted
    for side in (1, -1):
        S(P.loft([(-0.55, [(side * 0.22, 0.14), (side * 0.48, 0.14), (side * 0.46, 0.34), (side * 0.24, 0.4)]),
                  (-0.05, [(side * 0.22, 0.14), (side * 0.52, 0.14), (side * 0.5, 0.4), (side * 0.24, 0.46)])], "primary", bevel=0.012, name="Pod"))
        S(K.light((side * 0.36, -0.565, 0.24), (0.14, 0.02, 0.04), "glow_blue"))
        s.extend(K.stripes((side * 0.35, -0.3, 0.43), (0.12, 0.3), "Z", count=1, width=0.04, angle=25))
    # Rear: tall fin, tail lights, diffuser
    S(K.prism([(0.2, 0.5), (0.62, 0.5), (0.66, 0.98), (0.52, 0.98)], -0.03, 0.03, "primary", bevel=0.008, name="Fin"))
    S(P.box((0.58, 0.08, 0.05), (0, 0.6, 0.62), "secondary", bevel=0.01))
    for x in (-0.18, 0.18):
        S(K.light((x, 0.625, 0.36), (0.12, 0.02, 0.04), "glow_red"))
    s.extend(K.grille((0, 0.625, 0.24), (0.3, 0.12), slots=3, normal="Y"))

    # Bolt-on side armour that comes off in the damage states
    K.side_plates(root, s, (0.2, 0.3, 0.53), 0.5, 0.2, tilt=10, stripes=2, mounts=2)

    K.finish_robot(root, s)

    # Base weapon: twin blades converging to a point far ahead of the nose
    lance = []
    for side in (1, -1):
        lance.append(P.loft([(-0.62, [(side * 0.02, 0.18), (side * 0.18, 0.18), (side * 0.16, 0.32), (side * 0.04, 0.3)]),
                             (-1.55, [(side * 0.0, 0.24), (side * 0.01, 0.24), (side * 0.01, 0.25), (side * 0.0, 0.25)])], "metal", bevel=0.0, name="Blade"))
    lance.append(P.box((0.38, 0.08, 0.16), (0, -0.64, 0.26), "secondary", bevel=0.01))
    K.weapon(root, (0, -0.64, 0.26), lance)

    for name, x, y, r, w in (("Wheel_FL", 0.5, -0.3, 0.24, 0.2), ("Wheel_FR", -0.5, -0.3, 0.24, 0.2),
                             ("Wheel_RL", 0.52, 0.42, 0.3, 0.26), ("Wheel_RR", -0.52, 0.42, 0.3, 0.26)):
        wh = P.race_wheel(r, w, (x, y, r), name=name)
        wh.name = wh.data.name = name
        wh.parent = root
    K.sockets(root, primary=(0, -0.64, 0.26), addon1=(0.3, 0.1, 0.52), addon2=(-0.3, 0.1, 0.52), smoke=[(0.15, 0.64, 0.45), (-0.15, 0.64, 0.45)])
    return root


def main():
    robot_common.run("RB_Striker_Dart", "Dart", build, height=0.6, distance=4.6, subtitle="Striker / Common / Spike Lance")


if __name__ == "__main__":
    main()
