"""
Arena kit from the owner's arena pictures (ArtSource/OwnerArtPacks/Iron-Clash-Broadcast-Art-Pack/in-game/arenas) and hazard close-ups
(ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/arena-hazards). The game assembles each arena from these around the exact hazard layout
in Core (so the art always matches the rules):

  blender -b --factory-startup -P ArtSource/blender/build_arena_kit.py -- --out <repo root>

Pieces (Art/Arenas/Kit, one FBX each):
  AK_YardBarrier     2 m Scrap Yard barrier: hazard-striped base, blue LED strip, chain-link panel, red top rail
  AK_FoundryBarrier  2 m Furnace Pit barrier: yellow-and-black block, steel frame and rail, red post light
  AK_Container       shipping container (team-colour zone recoloured per instance)
  AK_LightTower      truss tower with a floodlight bank facing the arena
  AK_Furnace         foundry crucible with a glowing molten mouth
  AK_Stand           three-tier spectator stand (the crowd picture is laid on it in game)
  AK_ArenaWall       2 m combat-box wall: steel kick plate, two polycarbonate panels (M_Glass) in a bolted frame
  AK_ArenaWallLow    the same, one panel high, for the camera side
  AK_ArenaCorner*    corner column (white, Red, Blue corner light strip)
  AK_ArenaGate*      entry gate: steel door in a hazard frame, the corner colour over it (Red, Blue)
  HZ_SpikeBlock      1 m steel block whose two chrome spikes (MOVE) rise when the edge spikes fire
  HZ_SawPit          floor plate with a slot; the saw (MOVE + SPIN_Saw) rises through it and spins
  HZ_FlameGrate      slotted vent grate with a hazard border (flames come from the game's effects)
Pieces face -Y: the side that looks at the arena centre.
"""
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
import parts as P  # noqa: E402
import robot_kit as K  # noqa: E402
import robot_common  # noqa: E402

P.ZONES.setdefault("glow_white", ((1.0, 0.97, 0.9, 1), 0.0, 0.3, (0, 0, 0), 4.0))
# Polycarbonate: the game gives M_Glass its own see-through shader (IronClash/Glass)
P.ZONES.setdefault("glass", ((0.72, 0.82, 0.92, 1), 0.0, 0.05, (0, 0, 0), 0.0))

# ---------------------------------------------------------------- the combat box
# A real robot-combat arena: a steel kick plate along the floor that takes the hits, thick clear polycarbonate panels
# above it in a bolted steel frame, heavy corner columns in the corner colours, steel entry gates. Modules are 2 m
# long and face -Y (the arena side); each carries the frame post at its +X end, and the corner columns close the ends.


def _without(obj, hidden):
    """Leaves out the faces nobody can see: hidden(normal) is true for them. The walls are most of an arena's triangles."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if hidden(f.normal)], context="FACES")
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def _wall_bolt(loc, radius):
    return _without(P.bolt(loc, axis="Y", radius=radius), lambda n: n.y > 0.9)               # its back is in the steel


def _frame_module(s, height, mid=True):
    """Kick plate, angle-iron cap, the post at the +X end, rails, glass panels and their clamp bolts."""
    s.append(P.box((2.0, 0.1, 0.62), (0, 0, 0.31), "secondary", bevel=0.008, segments=1))    # kick plate
    s.append(P.box((2.0, 0.2, 0.05), (0, -0.03, 0.645), "metal", bevel=0.004, segments=1))   # angle-iron cap
    s.extend(_without(c, lambda n: n.y > -0.9) for c in K.chevrons((0, -0.132, 0.645), 2.0, 0.05, axis="X", count=10, depth=0.006))
    for x in [-0.85 + i * 0.34 for i in range(6)]:
        for z in (0.1, 0.5):
            s.append(_wall_bolt((x, -0.06, z), 0.018))
    s.append(P.box((0.12, 0.16, height), (0.94, 0.04, height / 2), "secondary", bevel=0.01, segments=1))  # post
    s.append(P.box((0.2, 0.24, 0.03), (0.94, 0.04, 0.015), "metal", bevel=0.0))              # its base plate
    rails = [0.67, height]
    if mid:
        rails.insert(1, round((0.67 + height) / 2, 2))
    for z in rails[1:]:
        s.append(P.box((2.0, 0.12, 0.09), (0, 0.04, z - 0.045), "secondary", bevel=0.006, segments=1))
    for lo, top in zip(rails[:-1], rails[1:]):
        hi = top - 0.09
        s.append(P.box((1.86, 0.03, hi - lo), (-0.06, 0.04, (lo + hi) / 2), "glass", bevel=0.0))
        for x in (-0.8, -0.4, 0.0, 0.4, 0.8):                                                   # clamp bolts on the rails
            s.append(_wall_bolt((x - 0.06, -0.025, hi + 0.045), 0.014))
    # A diagonal brace behind the post (outside the arena) holding the wall against big hits
    s.append(P.box((0.07, 0.07, height * 0.75), (0.94, 0.5, height * 0.36), "metal", bevel=0.0, rot=(math.radians(-32), 0, 0)))


def arena_wall(name="AK_ArenaWall", height=4.0, mid=True):
    root = K.root(name)
    s = []
    _frame_module(s, height, mid)
    K.finish_robot(root, s, "Wall")
    return root


def arena_wall_low():
    """The camera side: a lower wall (one panel) so it never hides a robot fighting against it."""
    return arena_wall("AK_ArenaWallLow", 2.0, mid=False)


def arena_corner(name="AK_ArenaCorner", glow="glow_white", height=4.2):
    """Corner column: a heavy box section with the corner's light strip facing the arena (-Y) and gussets at the foot."""
    root = K.root(name)
    s = [P.box((0.46, 0.46, height), (0, 0, height / 2), "secondary", bevel=0.02)]
    s.append(K.light((0, -0.235, height * 0.55), (0.12, 0.01, height * 0.8), glow))
    s.append(P.box((0.5, 0.5, 0.12), (0, 0, height + 0.06), "metal", bevel=0.01))            # cap
    s.append(P.box((0.3, 0.12, 0.16), (0, -0.25, height - 0.12), "secondary", bevel=0.01))    # lamp housing
    s.append(K.light((0, -0.315, height - 0.12), (0.24, 0.01, 0.08), "glow_white"))
    for a in range(4):
        r = math.radians(a * 90)
        s.append(P.box((0.06, 0.34, 0.34), (math.sin(r) * 0.3, -math.cos(r) * 0.3, 0.17), "metal", bevel=0.0, rot=(0, 0, r)))
    s.append(P.box((0.8, 0.8, 0.03), (0, 0, 0.015), "metal", bevel=0.005))                     # base plate
    for x in (-0.33, 0.33):
        for y in (-0.33, 0.33):
            s.append(P.bolt((x, y, 0.035), radius=0.025))
    K.finish_robot(root, s, "Corner")
    return root


def arena_gate(name, glow):
    """Entry gate: a steel door in place of the kick plate, a hazard frame round it and the corner colour over it."""
    root = K.root(name)
    s = []
    height = 4.0
    s.append(P.box((1.7, 0.1, 2.2), (-0.06, 0.02, 1.1), "secondary", bevel=0.01))           # door
    for z in (0.35, 0.8, 1.25, 1.7):
        s.append(P.box((1.6, 0.03, 0.08), (-0.06, -0.045, z), "metal", bevel=0.004))         # ribs
    s.append(P.box((0.5, 0.02, 0.3), (-0.06, -0.035, 1.95), "glass", bevel=0.0))              # window
    for x in (-0.94, 0.82):
        s.append(P.box((0.1, 0.12, 2.3), (x, 0.0, 1.15), "hazard", bevel=0.006))
    s.append(P.box((1.86, 0.12, 0.1), (-0.06, 0.0, 2.25), "hazard", bevel=0.006))
    s.append(K.light((-0.06, -0.07, 2.4), (1.6, 0.02, 0.07), glow))
    s.append(P.box((0.12, 0.16, height), (0.94, 0.04, height / 2), "secondary", bevel=0.01))  # post
    for z in (2.5, height):
        s.append(P.box((2.0, 0.12, 0.09), (0, 0.04, z - 0.045), "secondary", bevel=0.006))
    s.append(P.box((1.86, 0.03, height - 2.5 - 0.09), (-0.06, 0.04, (2.5 + height - 0.09) / 2), "glass", bevel=0.0))
    K.finish_robot(root, s, "Gate")
    return root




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
    s = [P.box((1.0, 0.5, 0.18), (0, 0, 0.09), "secondary", bevel=0.015, segments=1)]      # dozens stand along the walls
    s.extend(_without(c, lambda n: n.y > -0.9) for c in K.chevrons((0, -0.252, 0.14), 1.0, 0.05, axis="X", count=6, alt="secondary", depth=0.006))
    for x in (-0.25, 0.25):
        s.append(_without(P.box((0.3, 0.3, 0.04), (x, 0, 0.17), "rubber", bevel=0.0), lambda n: n.z < 0.9))   # slots
        s.append(_without(P.bolt((x - 0.18, -0.2, 0.185), radius=0.02), lambda n: n.z < -0.9))
    K.finish_robot(root, s, "Block")
    spikes = []
    for x in (-0.25, 0.25):
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.17, depth=0.5, location=(x, 0, 0.18 + 0.25), rotation=(0, 0, math.radians(45)))
        cone = bpy.context.active_object
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        spikes.append(P._finish(cone, "accent", 0.0, name="Spike"))
    P.join_into(spikes[0], spikes[1:])
    # The spikes are the moving part themselves (MOVE_*), a direct child of the root: nested children of an empty come
    # out of the FBX space bake turned over
    spikes[0].name = spikes[0].data.name = "MOVE_Spikes"
    K.under([spikes[0]], root)
    return root


def saw_pit():
    """Floor saw: a bolted steel plate with a narrow slot along Y; the blade (MOVE + SPIN_Saw) rises through it."""
    root = K.root("HZ_SawPit")
    s = [P.box((0.7, 1.9, 0.04), (0, 0, 0.02), "secondary", bevel=0.008)]
    s.append(P.box((0.1, 1.6, 0.045), (0, 0, 0.022), "rubber", bevel=0.0))               # the slot
    for x in (-0.33, 0.33):
        s.append(P.box((0.04, 1.9, 0.046), (x, 0, 0.023), "hazard", bevel=0.0))             # painted edges
    for x in (-0.24, 0.24):
        for y in (-0.85, -0.42, 0.0, 0.42, 0.85):
            s.append(P.bolt((x, y, 0.045), radius=0.02))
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
                                ("AK_ArenaWall", arena_wall, 2.0, 7.0), ("AK_ArenaWallLow", arena_wall_low, 1.0, 5.0),
                                ("AK_ArenaCorner", arena_corner, 2.1, 7.0),
                                ("AK_ArenaCornerRed", lambda: arena_corner("AK_ArenaCornerRed", "glow_red"), 2.1, 7.0),
                                ("AK_ArenaCornerBlue", lambda: arena_corner("AK_ArenaCornerBlue", "glow_blue"), 2.1, 7.0),
                                ("AK_ArenaGateRed", lambda: arena_gate("AK_ArenaGateRed", "glow_red"), 2.0, 7.0),
                                ("AK_ArenaGateBlue", lambda: arena_gate("AK_ArenaGateBlue", "glow_blue"), 2.0, 7.0),
                                ("AK_Container", container, 1.3, 12.0), ("AK_LightTower", light_tower, 4.0, 14.0),
                                ("AK_Furnace", furnace, 2.0, 11.0), ("AK_Stand", stand, 1.5, 12.0),
                                ("HZ_SpikeBlock", spike_block, 0.3, 2.5), ("HZ_SawPit", saw_pit, 0.3, 3.5), ("HZ_FlameGrate", flame_grate, 0.2, 5.0)):
        if ONLY and name not in ONLY:
            continue
        robot_common.run(name, "Kit", fn, height=hgt, distance=dist, subtitle="Arena kit", category="Arenas", budget=4000)


if __name__ == "__main__":
    main()
