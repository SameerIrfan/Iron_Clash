"""
Arena kit from the owner's arena pictures (Iron-Clash-Broadcast-Art-Pack/in-game/arenas) and hazard close-ups
(Iron-Clash-Expansion-Pack/arena-hazards). The game assembles each arena from these around the exact hazard layout
in Core (so the art always matches the rules):

  blender -b --factory-startup -P ArtSource/blender/build_arena_kit.py -- --out <repo root>

Pieces (Art/Arenas/Kit, one FBX each):
  AK_YardBarrier     2 m Scrap Yard barrier: hazard-striped base, blue LED strip, chain-link panel, red top rail
  AK_FoundryBarrier  2 m Furnace Pit barrier: yellow-and-black block, steel frame and rail, red post light
  AK_Container       shipping container (team-colour zone recoloured per instance)
  AK_LightTower      truss tower with a floodlight bank facing the arena
  AK_Furnace         foundry crucible with a glowing molten mouth
  AK_Stand           three-tier spectator stand (the crowd picture is laid on it in game)
  HZ_SpikeBlock      1 m hazard-striped block whose two spikes (MOVE) rise when the edge spikes fire
  HZ_SawPit          round pit with a hazard ring; the saw (MOVE + SPIN_Saw) rises and spins
  HZ_FlameGrate      slotted vent grate with a hazard border (flames come from the game's effects)
Pieces face -Y: the side that looks at the arena centre.
"""
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402

P.ZONES.setdefault("glow_white", ((1.0, 0.97, 0.9, 1), 0.0, 0.3, (0, 0, 0), 4.0))


def yard_barrier():
    root = K.root("AK_YardBarrier")
    s = [P.box((2.0, 0.35, 0.45), (0, 0, 0.225), "secondary", bevel=0.02)]
    s.extend(K.chevrons((0, -0.178, 0.3), 2.0, 0.22, axis="X", count=8, depth=0.008))
    s.append(K.light((0, -0.178, 0.08), (1.9, 0.01, 0.05), "glow_blue"))
    for x in (-0.96, 0.96):
        s.append(P.box((0.1, 0.1, 1.6), (x, 0.05, 0.8), "metal", bevel=0.01))
    # chain-link panel: frame and a sparse mesh of bars
    s.append(P.box((1.84, 0.04, 0.04), (0, 0.05, 0.5), "metal", bevel=0.0))
    s.append(P.box((1.84, 0.04, 0.04), (0, 0.05, 1.5), "metal", bevel=0.0))
    for i in range(13):
        x = -0.84 + i * 0.14
        s.append(P.box((0.015, 0.015, 1.0), (x, 0.05, 1.0), "metal", bevel=0.0, rot=(0, math.radians(18 if i % 2 else -18), 0)))
    s.append(P.cylinder(0.04, 2.0, (0, 0.05, 1.6), "glow_red", axis="X", verts=10, bevel=0.0))   # red top rail
    K.finish_robot(root, s, "Barrier")
    return root


def foundry_barrier():
    root = K.root("AK_FoundryBarrier")
    s = [P.box((2.0, 0.4, 0.7), (0, 0, 0.35), "hazard", bevel=0.03)]
    s.extend(K.chevrons((0, -0.205, 0.38), 2.0, 0.4, axis="X", count=6, alt="secondary", depth=0.01))
    for x in (-0.95, 0.95):
        s.append(P.box((0.14, 0.14, 1.5), (x, 0.0, 0.75), "secondary", bevel=0.015))
        s.append(K.light((x, -0.075, 1.0), (0.05, 0.01, 0.3), "glow_red"))
    s.append(P.box((1.9, 0.04, 0.04), (0, 0.0, 0.95), "metal", bevel=0.0))
    s.append(P.cylinder(0.045, 2.0, (0, 0.0, 1.45), "metal", axis="X", verts=10, bevel=0.0))
    for x in (-0.48, 0.0, 0.48):
        s.append(P.box((0.03, 0.03, 0.5), (x, 0.0, 1.2), "metal", bevel=0.0))
    K.finish_robot(root, s, "Barrier")
    return root


def container():
    root = K.root("AK_Container")
    s = [P.box((6.0, 2.44, 2.6), (0, 0, 1.3), "primary", bevel=0.04)]
    for side in (1, -1):
        for i in range(24):
            x = -2.85 + i * 0.248
            s.append(P.box((0.1, 0.04, 2.3), (x, side * 1.235, 1.3), "primary", bevel=0.0))
    for x in (-3.0, 3.0):
        s.append(P.box((0.08, 2.5, 2.66), (x, 0, 1.3), "secondary", bevel=0.01))
    for y in (-0.6, 0.6):
        s.append(P.box((0.06, 0.04, 2.3), (3.04, y, 1.3), "metal", bevel=0.0))   # door bars
    K.finish_robot(root, s, "Container")
    return root


def light_tower():
    root = K.root("AK_LightTower")
    s = []
    h = 7.0
    for x in (-0.3, 0.3):
        for y in (-0.3, 0.3):
            s.append(P.box((0.08, 0.08, h), (x, y, h / 2), "accent", bevel=0.0))
    for k in range(9):
        z = 0.5 + k * 0.75
        for (a, b) in (((-0.3, -0.3), (0.3, -0.3)), ((0.3, -0.3), (0.3, 0.3)), ((0.3, 0.3), (-0.3, 0.3)), ((-0.3, 0.3), (-0.3, -0.3))):
            mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
            horizontal_x = a[1] == b[1]
            s.append(P.box((0.62 if horizontal_x else 0.04, 0.04 if horizontal_x else 0.62, 0.04), (mx, my, z), "accent", bevel=0.0))
    # Floodlight bank facing -Y, tilted down at the arena
    head = [P.box((1.6, 0.25, 0.9), (0, -0.4, h + 0.2), "secondary", bevel=0.02)]
    for i in range(4):
        for j in range(2):
            head.append(P.box((0.3, 0.04, 0.3), (-0.55 + i * 0.37, -0.53, h + 0.0 + j * 0.4), "glow_white", bevel=0.0))
    P.join_into(head[0], head[1:])
    head[0].rotation_euler = (math.radians(-25), 0, 0)
    s.append(head[0])
    K.finish_robot(root, s, "Tower")
    return root


def furnace():
    root = K.root("AK_Furnace")
    s = [P.cylinder(1.5, 3.2, (0, 0, 1.6), "secondary", verts=24, bevel=0.03)]
    s.append(P.cylinder(1.65, 0.3, (0, 0, 3.25), "metal", verts=24, bevel=0.02))
    s.append(P.cylinder(1.3, 0.1, (0, 0, 3.38), "glow_orange", verts=24, bevel=0.0))      # molten mouth
    for z in (0.6, 1.6, 2.6):
        s.append(P.cylinder(1.56, 0.12, (0, 0, z), "metal", verts=24, bevel=0.0))         # bands
    for a in (0, 90, 180, 270):
        r = math.radians(a)
        s.append(P.box((0.3, 0.3, 3.6), (math.cos(r) * 1.9, math.sin(r) * 1.9, 1.8), "hazard" if a % 180 == 0 else "secondary", bevel=0.02))
    s.append(P.box((0.5, 1.2, 0.3), (0, -1.9, 3.1), "metal", bevel=0.02))                # pour spout
    s.append(P.box((0.3, 0.4, 0.06), (0, -2.4, 3.0), "glow_orange", bevel=0.0))
    K.finish_robot(root, s, "Furnace")
    return root


def stand():
    root = K.root("AK_Stand")
    s = []
    for k in range(3):
        s.append(P.box((8.0, 1.4, 0.9 + k * 0.9), (0, k * 1.4, (0.9 + k * 0.9) / 2), "secondary", bevel=0.02))
        s.append(K.light((0, k * 1.4 - 0.71, 0.9 + k * 0.9 - 0.06), (7.8, 0.01, 0.04), "glow_white"))
    for x in (-3.9, -1.3, 1.3, 3.9):
        s.append(P.box((0.06, 0.06, 1.0), (x, -0.68, 1.4), "metal", bevel=0.0))
    s.append(P.cylinder(0.035, 8.0, (0, -0.68, 1.9), "metal", axis="X", verts=8, bevel=0.0))
    K.finish_robot(root, s, "Stand")
    return root


def spike_block():
    root = K.root("HZ_SpikeBlock")
    s = [P.box((1.0, 0.5, 0.18), (0, 0, 0.09), "hazard", bevel=0.015)]
    s.extend(K.chevrons((0, -0.252, 0.09), 1.0, 0.14, axis="X", count=4, alt="secondary", depth=0.006))
    for x in (-0.25, 0.25):
        s.append(P.box((0.3, 0.3, 0.04), (x, 0, 0.17), "rubber", bevel=0.0))          # slots
        s.append(P.bolt((x - 0.18, -0.2, 0.185), radius=0.02))
    K.finish_robot(root, s, "Block")
    spikes = []
    for x in (-0.25, 0.25):
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.17, depth=0.5, location=(x, 0, 0.18 + 0.25), rotation=(0, 0, math.radians(45)))
        cone = bpy.context.active_object
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        spikes.append(P._finish(cone, "metal", 0.0, name="Spike"))
    P.join_into(spikes[0], spikes[1:])
    # The spikes are the moving part themselves (MOVE_*), a direct child of the root: nested children of an empty come
    # out of the FBX space bake turned over
    spikes[0].name = spikes[0].data.name = "MOVE_Spikes"
    K.under([spikes[0]], root)
    return root


def saw_pit():
    root = K.root("HZ_SawPit")
    s = [P.cylinder(1.0, 0.06, (0, 0, 0.03), "secondary", verts=28, bevel=0.01)]
    s.append(P.cylinder(0.78, 0.07, (0, 0, 0.035), "rubber", verts=28, bevel=0.0))   # the dark pit
    for i in range(8):
        a = i / 8 * math.tau
        seg = P.box((0.36, 0.16, 0.02), (math.cos(a) * 0.89, math.sin(a) * 0.89, 0.065), "hazard" if i % 2 == 0 else "metal", bevel=0.0, rot=(0, 0, a + math.pi / 2))
        s.append(seg)
        s.append(P.bolt((math.cos(a + 0.4) * 0.89, math.sin(a + 0.4) * 0.89, 0.075), radius=0.022))
    K.finish_robot(root, s, "Pit")
    move = K.empty("MOVE", (0, 0, 0), root)
    saw = P.saw_disc(0.7, 0.04, (0, 0, 0.0), teeth=24, axis="X", name="SPIN_Saw")
    K.under([saw], move)
    return root


def flame_grate():
    root = K.root("HZ_FlameGrate")
    s = [P.box((2.6, 2.6, 0.06), (0, 0, 0.03), "hazard", bevel=0.01)]
    s.append(P.box((2.1, 2.1, 0.07), (0, 0, 0.035), "secondary", bevel=0.008))
    s.append(P.box((1.9, 1.9, 0.075), (0, 0, 0.035), "rubber", bevel=0.0))
    for i in range(7):
        y = -0.81 + i * 0.27
        s.append(P.box((1.9, 0.09, 0.08), (0, y, 0.04), "metal", bevel=0.0))
    for x in (-1.15, 1.15):
        for y in (-1.15, 1.15):
            s.append(P.bolt((x, y, 0.07), radius=0.03))
    K.finish_robot(root, s, "Grate")
    return root


ONLY = [a for a in sys.argv[sys.argv.index("--") + 1:] if a.startswith(("AK_", "HZ_"))] if "--" in sys.argv else []


def main():
    for name, fn, hgt, dist in (("AK_YardBarrier", yard_barrier, 0.8, 4.0), ("AK_FoundryBarrier", foundry_barrier, 0.8, 4.0),
                                ("AK_Container", container, 1.3, 12.0), ("AK_LightTower", light_tower, 4.0, 14.0),
                                ("AK_Furnace", furnace, 2.0, 11.0), ("AK_Stand", stand, 1.5, 12.0),
                                ("HZ_SpikeBlock", spike_block, 0.3, 2.5), ("HZ_SawPit", saw_pit, 0.3, 3.5), ("HZ_FlameGrate", flame_grate, 0.2, 5.0)):
        if ONLY and name not in ONLY:
            continue
        robot_common.run(name, "Kit", fn, height=hgt, distance=dist, subtitle="Arena kit", category="Arenas", budget=4000)


if __name__ == "__main__":
    main()
