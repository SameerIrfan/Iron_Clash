using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Autoplay check sheet for weapon reach (-reachshot, -reachshot addons): each robot faces a Riveter standing just
    /// inside its weapon's reach (Range minus 5 cm past its front, Combat.Hull) and holds the weapon at the end of its
    /// strike, so the picture shows the weapon landing on the target. The add-on page mounts each add-on weapon on a
    /// different robot. Seen from the side, front row nearest. "-reachshot base3" or "addon2" films that one pair close up.
    /// </summary>
    public sealed class ReachPreview : MonoBehaviour
    {
        static readonly string[] Robots =
            { "brawler_bolt", "brawler_riveter", "jugg_anvil", "jugg_bulwark", "striker_dart", "ripper_roborage", "vanguard_ironcrusher", "trickster_yarddog" };

        static readonly (string robot, WeaponType addOn)[] AddOns =
        {
            ("jugg_bulwark", WeaponType.SledgeHammer), ("striker_dart", WeaponType.Flamethrower), ("vanguard_ironcrusher", WeaponType.Chainsaw),
            ("ripper_roborage", WeaponType.ElectricShocker), ("brawler_bolt", WeaponType.SpinningBlade), ("jugg_anvil", WeaponType.SpinningBlade),
        };

        readonly List<(RobotView view, RobotSim sim)> _views = new List<(RobotView, RobotSim)>();
        readonly List<Canvas> _hidden = new List<Canvas>();

        public static GameObject Build(string page)
        {
            var go = new GameObject("Reach Preview");
            go.transform.position = new Vector3(0f, -200f, 0f);
            bool addOns = page.StartsWith("addon");
            int only = int.TryParse(page.Substring(addOns ? 5 : page.StartsWith("base") ? 4 : 0).TrimStart('s'), out int n) ? n : -1;
            go.AddComponent<ReachPreview>().Setup(addOns, only);
            return go;
        }

        void Setup(bool addOns, int only)
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas) { c.enabled = false; _hidden.Add(c); }
            Greybox.Box(transform, new Vector3(0f, -0.05f, 0f), new Vector3(40f, 0.1f, 24f), new Color(0.2f, 0.21f, 0.23f), "Floor");
            var fx = FindFirstObjectByType<Fx>();
            var target = RobotLoadout.For(GameData.Robot("brawler_riveter"));

            int count = addOns ? AddOns.Length : Robots.Length;
            int columns = addOns ? 3 : 4;
            for (int i = 0; i < count; i++)
            {
                if (only >= 0 && i != only) continue;
                var def = GameData.Robot(addOns ? AddOns[i].robot : Robots[i]);
                var loadout = addOns ? RobotLoadout.For(def, AddOnDef.Of(GameData.Weapon(AddOns[i].addOn))) : RobotLoadout.For(def);
                var s = Simulation.CreateMatch(Arenas.ScrapYard, loadout, target, (uint)(i + 1));
                RobotSim a = s.Robots[0], b = s.Robots[1];
                var weapon = addOns ? a.AddOnWeapons[0].Def : a.Primary.Def;
                float gap = Mathf.Max(0f, weapon.Range - 0.05f);
                var centre = only >= 0 ? Vec2.Zero : new Vec2(-7.5f + (i % columns) * (15f / Mathf.Max(1, columns - 1)), 4f - (i / columns) * 6f);
                float d = a.Def.Edge(weapon.Rear) + b.Def.Front + gap;
                a.Pos = centre - new Vec2(d * 0.5f, 0f);
                b.Pos = centre + new Vec2(d * 0.5f, 0f);
                a.Heading = FMath.Pi * (weapon.Rear ? -0.5f : 0.5f);  // the weapon's end towards +X
                b.Heading = -FMath.Pi * 0.5f; // facing back
                var va = RobotView.Create(a, PracticeSession.PlayerPaint, fx, transform);
                var vb = RobotView.Create(b, PracticeSession.OpponentPaint, fx, transform);
                va.Opponent = vb;
                vb.Opponent = va;
                va.HoldStrike(addOns ? 0 : -1);
                _views.Add((va, a));
                _views.Add((vb, b));
            }
            Update();

            var cam = new GameObject("Reach Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = only >= 0 ? new Vector3(0f, 2.6f, -9f) : new Vector3(0f, 9f, -14f);
            cam.transform.localRotation = Quaternion.Euler(only >= 0 ? 12f : 24f, 0f, 0f);
            cam.orthographic = true;
            cam.orthographicSize = only >= 0 ? 1.5f : addOns ? 6.4f : 6.8f;
            cam.depth = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.055f, 0.07f);
        }

        void Update()
        {
            foreach (var (view, sim) in _views)
            {
                view.Render(sim.Pos, sim.Heading, 1f);
                view.transform.localPosition = Greybox.World(sim.Pos);
                view.transform.localRotation = Greybox.Yaw(sim.Heading);
            }
        }

        void OnDestroy()
        {
            foreach (var c in _hidden) if (c != null) c.enabled = true;
        }
    }
}
