"""
IRON CLASH weapon models (original designs), built from the shared parts library.

Each build function creates the weapon around its mount point at the origin, facing -Y like the robots,
so it drops straight onto a robot's SOCKET_Primary. Reach matches the simulation (GameData):
  Sledge Hammer reach 1.6 m beyond the robot edge; Spinning Blade 0.6 m (360 degrees).

Run headless to export and render all weapons:
  blender -b --factory-startup -P ArtSource/blender/weapons.py -- --out <repo root>
"""
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_common  # noqa: E402


def build_hammer(robot_radius=0.9):
    """Sledge Hammer: box-section arm with lightening holes, pneumatic actuator, pick-and-hammer head.
    The arm pivots about X at the origin; 'Arm' is a child that the game rotates to swing."""
    root = bpy.data.objects.new("WP_Hammer", None)
    bpy.context.collection.objects.link(root)
    reach = robot_radius + 1.6 - 0.3  # head centre sits just inside full reach
    base = [
        P.box((0.42, 0.34, 0.16), (0, 0.10, -0.10), "secondary", bevel=0.02),
        P.cylinder(0.09, 0.50, (0, 0, 0), "metal", axis="X", verts=14, bevel=0.01),       # pivot axle
        P.box((0.07, 0.26, 0.24), (-0.2, 0.02, -0.02), "primary", bevel=0.01),            # cheek plates
        P.box((0.07, 0.26, 0.24), (0.2, 0.02, -0.02), "primary", bevel=0.01),
    ]
    mount = base[0]
    P.join_into(mount, base[1:])
    mount.name = mount.data.name = "Mount"
    mount.parent = root

    arm_root = bpy.data.objects.new("Arm", None)
    bpy.context.collection.objects.link(arm_root)
    arm_root.parent = root

    arm_parts = [P.box((0.16, reach, 0.18), (0, -reach / 2, 0.0), "secondary", bevel=0.02)]
    # Lightening holes: dark insets along the box-section arm
    for i in range(4):
        y = -0.35 - i * (reach - 0.7) / 3.5
        arm_parts.append(P.box((0.17, 0.16, 0.08), (0, y, 0.0), "rubber", bevel=0.0))
    # Head: hammer face toward the target, pick spike on top, hazard band
    hy = -reach
    arm_parts.append(P.box((0.46, 0.34, 0.40), (0, hy, -0.08), "metal", bevel=0.04))
    arm_parts.append(P.box((0.48, 0.08, 0.42), (0, hy - 0.2, -0.08), "accent", bevel=0.01))      # striking face
    arm_parts.append(P.box((0.47, 0.06, 0.06), (0, hy + 0.1, 0.13), "hazard", bevel=0.0))
    bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.12, depth=0.34, location=(0, hy, 0.28))
    spike = bpy.context.active_object
    P._finish(spike, "metal", 0.0)
    arm_parts.append(spike)
    arm = arm_parts[0]
    P.join_into(arm, arm_parts[1:])
    arm.name = arm.data.name = "ArmMesh"
    arm.parent = arm_root

    # Pneumatic actuator: cylinder on the mount pushing the arm from behind the pivot
    act = P.piston((0, 0.32, -0.12), (0, -0.45, 0.16), radius=0.06)
    for o in act:
        o.parent = root
    P.socket("FX_Impact", (0, hy - 0.25, -0.1), arm_root)
    return root


def build_spinner(robot_radius=1.15):
    """Spinning Blade: thick steel bar with hardened impact teeth on a belt-driven hub.
    'Rotor' spins about Z in game."""
    root = bpy.data.objects.new("WP_SpinningBlade", None)
    bpy.context.collection.objects.link(root)
    span = (robot_radius + 0.6) * 1.75
    hub = [
        P.cylinder(0.24, 0.20, (0, 0, -0.05), "secondary", verts=18, bevel=0.015),       # motor housing
        P.box((0.30, 0.48, 0.12), (0, 0.32, -0.08), "secondary", bevel=0.015),          # belt guard
        P.cylinder(0.08, 0.14, (0, 0.52, -0.06), "metal", verts=12, bevel=0.01),        # motor pulley
    ]
    housing = hub[0]
    P.join_into(housing, hub[1:])
    housing.name = housing.data.name = "Housing"
    housing.parent = root

    rotor = bpy.data.objects.new("Rotor", None)
    bpy.context.collection.objects.link(rotor)
    rotor.parent = root
    rotor_parts = [P.box((span, 0.30, 0.09), (0, 0, 0.12), "metal", bevel=0.02)]
    rotor_parts.append(P.cylinder(0.16, 0.14, (0, 0, 0.12), "accent", verts=16, bevel=0.01))
    for sx in (-1, 1):
        tip = sx * span / 2
        rotor_parts.append(P.box((0.22, 0.36, 0.13), (tip - sx * 0.1, 0, 0.12), "hazard", bevel=0.01))   # impact tooth
        rotor_parts.append(P.box((0.08, 0.38, 0.14), (tip - sx * 0.02, 0.0, 0.12), "accent", bevel=0.005))
        for k in (-0.08, 0.08):
            rotor_parts.append(P.bolt((tip - sx * 0.12, k, 0.19)))
    bar = rotor_parts[0]
    P.join_into(bar, rotor_parts[1:])
    bar.name = bar.data.name = "Bar"
    bar.parent = rotor
    return root


def main():
    repo = robot_common.repo_root()
    for name, folder, build, h, dist in (("WP_Hammer", "Hammer", build_hammer, 0.5, 4.5),
                                         ("WP_SpinningBlade", "SpinningBlade", build_spinner, 0.3, 4.5)):
        P.clear_scene()
        build()
        tris = P.triangle_count([o for o in bpy.data.objects if o.type == "MESH"])
        fbx = os.path.join(repo, "IronClash", "Assets", "_Game", "Art", "Weapons", folder, name + ".fbx")
        robot_common.export_fbx(fbx)
        print(f"{name}: {tris} triangles (budget 2,500) -> {fbx}")


if __name__ == "__main__":
    main()
