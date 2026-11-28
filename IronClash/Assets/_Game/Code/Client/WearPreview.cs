using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Autoplay check sheet for the wear-and-damage shader (-wearshot): the same robot four times, at Operational,
    /// Damaged, Heavily Damaged and Critical, side by side under the arena light, with the menus hidden.
    /// </summary>
    public sealed class WearPreview : MonoBehaviour
    {
        static readonly float[] Damage = { 0f, 0.35f, 0.6f, 0.9f };

        readonly List<RobotView> _views = new List<RobotView>();
        readonly List<Canvas> _hidden = new List<Canvas>();

        public static GameObject Build(string robotId)
        {
            if (string.IsNullOrEmpty(robotId) || robotId.StartsWith("-")) robotId = "brawler_bolt";
            var go = new GameObject("Wear Preview");
            go.transform.position = new Vector3(0f, -200f, 0f); // out of the way of anything else in the scene
            var p = go.AddComponent<WearPreview>();
            p.Setup(robotId);
            return go;
        }

        void Setup(string robotId)
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas) { c.enabled = false; _hidden.Add(c); }

            var fx = FindFirstObjectByType<Fx>();
            Greybox.Box(transform, new Vector3(0f, -0.05f, 0f), new Vector3(14f, 0.1f, 6f), new Color(0.2f, 0.21f, 0.23f), "Floor");
            for (int i = 0; i < Damage.Length; i++)
            {
                var loadout = MatchSetup.Loadout(robotId, new string[0]);
                var state = Simulation.CreateMatch(Arenas.ScrapYard, loadout, loadout, 1);
                var sim = state.Robots[0];
                sim.Pos = Vec2.Zero;
                sim.Health = sim.MaxHealth * (1f - Damage[i]);
                var holder = new GameObject("Slot" + i).transform;
                holder.SetParent(transform, false);
                holder.localPosition = new Vector3(-4.8f + i * 3.2f, 0f, 0f);
                var view = RobotView.Create(sim, PracticeSession.PlayerPaint, fx, holder);
                view.Render(Vec2.Zero, Mathf.PI * 0.8f, 1f);
                view.transform.localPosition = Vector3.zero;
                _views.Add(view);
            }

            var cam = new GameObject("Wear Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = new Vector3(0f, 3.6f, -6.4f);
            cam.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            cam.fieldOfView = 50f;
            cam.depth = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.055f, 0.07f);
        }

        void Update()
        {
            // Render places the robot at the simulation position; keep each in its own slot, turned to show its side
            foreach (var v in _views)
            {
                v.Render(Vec2.Zero, Mathf.PI * 0.8f, 1f);
                v.transform.localPosition = Vector3.zero;
            }
        }

        void OnDestroy()
        {
            foreach (var c in _hidden) if (c != null) c.enabled = true;
        }
    }
}
