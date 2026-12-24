"""Writes Core/Runtime/Data/FittingTable.cs from the owner's weapon and shield pack (README, Appendix A 7n).

The pack (ArtSource/OwnerArtPacks/Weapons) has one model for each robot and add-on, and a layout for every pair:
which part keeps its place and how the other is moved or turned round to leave it room. This turns both into the table the
rules and the game read. Run ArtSource/blender/measure_addons.py first; its output gives how far each working end reaches.

    blender -b --factory-startup -P ArtSource/blender/measure_addons.py > measured.txt
    python ArtSource/tools/make_fittings.py measured.txt
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
PACK = ROOT / "ArtSource/OwnerArtPacks/Weapons"
ROBOTS = {"AN": ("jugg_anvil", "Anvil"), "BO": ("brawler_bolt", "Bolt"), "BU": ("jugg_bulwark", "Bulwark"), "DA": ("striker_dart", "Dart"),
          "IC": ("vanguard_ironcrusher", "IronCrusher"), "RI": ("brawler_riveter", "Riveter"), "RR": ("ripper_roborage", "RoboRage"),
          "YD": ("trickster_yarddog", "YardDog")}
TYPES = {"Flamethrower": ("flamer", "FX_Muzzle"), "Spinning_blade": ("blade", "SPIN_"), "Chainsaw": ("chainsaw", "ChainGuide"),
         "Electric_shockers": ("shocker", "FX_Tip"), "Hammer": ("hammer", "MOVE_Hammer"), "Front_shield": ("shield_front", None),
         "Wrap_armour": ("shield_wrap", None)}
# Three robots have two flamethrowers. The front one is used alone and beside wrap armour; the rear one (Anvil, RoboRage) when
# something else has the front, so that stays facing forward. Yard Dog's larger one goes with the chainsaw: both then face forward.
ALONE = {("AN", "flamer"): "AN-01", ("RR", "flamer"): "RR-02B", ("YD", "flamer"): "YD-04"}


def variant(robot, kind, other):
    if robot == "AN" and kind == "flamer":
        return "AN-01" if other == "shield_wrap" else "AN-02"
    if robot == "RR" and kind == "flamer":
        return "RR-02B" if other == "shield_wrap" else "RR-02"
    if robot == "YD" and kind == "flamer":
        return "YD-04B" if other == "chainsaw" else "YD-04"
    return None


kinds, tips = {}, {}
model = None
for line in open(sys.argv[1], encoding="utf-8", errors="replace"):
    if line.startswith("## "):
        model = line[3:].strip()
        continue
    m = re.match(r"\s+([ME]) (\S+) < (\S+) (.*)", line)
    if not m or model is None:
        continue
    name = m[2][len(model) + 1:]
    if m[3] == "-":
        kinds[model] = TYPES[name][0]
        want = TYPES[name][1]
    if m[1] == "M":
        ys = [float(v) for v in re.findall(r"-?[\d.]+", m[4].split("],")[0].split("]")[0])][2:4]
    else:
        ys = [float(v) for v in re.findall(r"-?[\d.]+", m[4].split("]")[0])][1:2]
    tips.setdefault(model, []).append((name, ys))

reach = {}  # forward positive: + in front, - behind
for model, parts in tips.items():
    key = [k for k in TYPES.values() if k[0] == kinds[model]][0][1]
    if key is None:
        continue
    ys = [y for n, v in parts if n.startswith(key) for y in v]
    reach[model] = max((-y for y in ys), key=abs)
hammers = {m: max(-y for n, v in p if n == "MOVE_Hammer" for y in v) for m, p in tips.items() if m.startswith("AN")}

out = []
missing = []
pairs = 0
for code, (rid, folder) in ROBOTS.items():
    have = {}
    for m, k in sorted(kinds.items()):
        if m.startswith(code):
            have.setdefault(k, []).append(m)
    out.append(f'            ["{rid}"] = new Robot')
    out.append("            {")
    out.append("                Models =")
    out.append("                {")
    for m, k in sorted(kinds.items()):
        if m.startswith(code):
            extra = f", hammer: {hammers[m]:.2f}f" if m in hammers else ""
            out.append(f'                    ["{m}"] = new Model("{k}"' + (f", {reach[m]:.2f}f" if m in reach else ", 0f") + extra + "),")
    out.append("                },")
    out.append("                Alone = { " + ", ".join(f'"{ALONE.get((code, k), v[0])}"' for k, v in have.items()) + " },")
    out.append("                Pairs =")
    out.append("                {")
    for row in json.loads((PACK / "Layouts" / f"{folder}.json").read_text()):
        a, b, m = row["primary"], row["secondary"], row["secondary_matrix"]
        ka, kb = kinds[a], kinds[b]
        if (variant(code, ka, kb) or a) != a or (variant(code, kb, ka) or b) != b:
            continue
        turned = m[0][0] < 0
        s = [abs(m[i][i]) for i in range(3)]
        assert all(abs(m[i][j]) < 1e-5 for i in range(3) for j in range(3) if i != j), row
        x, y, z = (m[i][3] for i in range(3))
        args = [f'"{a}"', f'"{b}"']
        if turned:
            args.append("turned: true")
        # Blender's x, y (back) and z (up) to the game's right, up and forward
        for label, v in (("x", -x), ("y", z), ("z", -y)):
            if abs(v) > 1e-4:
                args.append(f"{label}: {v:.3f}f")
        for label, v in (("wide", s[0]), ("long_", s[1]), ("tall", s[2])):
            if abs(v - 1) > 1e-4:
                args.append(f"{label}: {v:.3f}f")
        if row["hammer_source"]:
            h = row["hammer_source"]
            args.append(f'hammer: "{h if h in (a, b) else (a if h[:5] in ("AN-01", "AN-02") else h)}"')
        out.append("                    new Pair(" + ", ".join(args) + "),")
        pairs += 1
    want = len(have) * (len(have) - 1) // 2
    assert sum(1 for l in out[-want:] if "new Pair" in l) == want, (code, want)
    out += ["                },", "            },"]
    gone = [k for k, _ in TYPES.values() if k not in have]
    if gone:
        missing.append(f"{folder}: {', '.join(gone)}")

text = """// Written by ArtSource/tools/make_fittings.py from the owner's weapon and shield pack. Do not edit by hand.
using System.Collections.Generic;

namespace IronClash.Core.Data
{
    public static partial class Fittings
    {
        // Model: the add-on it is, and how far its working end reaches from the robot's centre (metres, forward positive; behind
        // when negative). Anvil's models each bring a longer hammer for its own arm. Pair: the second part's place beside the first.
        static readonly Dictionary<string, Robot> Table = new Dictionary<string, Robot>
        {
""" + "\n".join(out) + """
        };
    }
}
"""
(ROOT / "Core/Runtime/Data/FittingTable.cs").write_text(text, encoding="utf-8", newline="\n")
print(len(kinds), "models,", pairs, "pairs; no model for:", "; ".join(missing))
