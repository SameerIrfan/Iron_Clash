using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Autoplay check sheet for the weapon tier looks (-tiershot): each add-on weapon (across) at Common, Uncommon, Rare
    /// and Epic (front to back), and behind them Bolt carrying a Sledge Hammer and an Electric Shocker at each tier.
    /// </summary>
    public sealed class TierPreview : MonoBehaviour
    {
        static readonly WeaponType[] Types =
            { WeaponType.SledgeHammer, WeaponType.Flamethrower, WeaponType.Chainsaw, WeaponType.ElectricShocker, WeaponType.SpinningBlade };

        readonly List<RobotView> _views = new List<RobotView>();
        readonly List<Canvas> _hidden = new List<Canvas>();

        public static GameObject Build()
        {
            var go = new GameObject("Tier Preview");
            go.transform.position = new Vector3(0f, -200f, 0f);
            go.AddComponent<TierPreview>().Setup();
            return go;
        }

        void Setup()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas) { c.enabled = false; _hidden.Add(c); }
            Greybox.Box(transform, new Vector3(0f, -0.05f, 1.5f), new Vector3(16f, 0.1f, 10f), new Color(0.2f, 0.21f, 0.23f), "Floor");

            for (int x = 0; x < Types.Length; x++)
            for (int t = 0; t < 4; t++)
            {
                var model = Resources.Load<GameObject>("Weapons/WP_" + Types[x]);
                if (model == null) continue;
                var inst = Instantiate(model, transform, false);
                inst.transform.localPosition = new Vector3(-2f + x, 0f, -0.9f + t * 0.85f);
                inst.transform.localRotation = Quaternion.Euler(0f, 150f, 0f);
                WeaponLook.Apply(inst, (Tier)t);
            }

            var fx = FindFirstObjectByType<Fx>();
            for (int t = 0; t < 4; t++)
            {
                var loadout = MatchSetup.Loadout("brawler_bolt", new[] { "hammer_t" + t, "shocker_t" + t });
                var sim = Simulation.CreateMatch(Arenas.ScrapYard, loadout, loadout, 1).Robots[0];
                sim.Pos = Vec2.Zero;
                var holder = new GameObject("Robot" + t).transform;
                holder.SetParent(transform, false);
                holder.localPosition = new Vector3(-4.2f + t * 2.8f, 0f, 4.6f);
                _views.Add(RobotView.Create(sim, PracticeSession.PlayerPaint, fx, holder));
            }
            Update();

            var cam = new GameObject("Tier Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = new Vector3(0f, 3.3f, -4.2f);
            cam.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);
            cam.fieldOfView = 50f;
            cam.depth = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.055f, 0.07f);
        }

        void Update()
        {
            foreach (var v in _views)
            {
                v.Render(Vec2.Zero, Mathf.PI * 0.85f, 1f);
                v.transform.localPosition = Vector3.zero;
            }
        }

        void OnDestroy()
        {
            foreach (var c in _hidden) if (c != null) c.enabled = true;
        }
    }
}
