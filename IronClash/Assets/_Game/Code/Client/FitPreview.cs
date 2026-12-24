using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Autoplay check sheet for the add-on models (-fitshot robot_id): the robot bare, with every add-on it can carry and with
    /// every pair of them, in rows. "-fitshot robot_id-rear" looks from behind, and "-fitshot robot_id-12" shows one cell close up.
    /// </summary>
    public sealed class FitPreview : MonoBehaviour
    {
        readonly List<RobotView> _views = new List<RobotView>();
        readonly List<Vector3> _spots = new List<Vector3>();
        readonly List<Canvas> _hidden = new List<Canvas>();
        float _heading;

        public static GameObject Build(string page)
        {
            var go = new GameObject("Fit Preview");
            go.transform.position = new Vector3(0f, -200f, 0f);
            var bits = page.Split('-');
            int only = bits.Skip(1).Select(b => int.TryParse(b, out int n) ? n : -1).DefaultIfEmpty(-1).Max();
            go.AddComponent<FitPreview>().Setup(GameData.Robot(bits[0]), bits.Contains("rear"), only);
            return go;
        }

        void Setup(RobotDef robot, bool rear, int only)
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas) { c.enabled = false; _hidden.Add(c); }
            Greybox.Box(transform, new Vector3(0f, -0.05f, 0f), new Vector3(60f, 0.1f, 60f), new Color(0.3f, 0.31f, 0.33f), "Floor");
            _heading = (rear ? -25f : 155f) * Mathf.Deg2Rad;

            var kinds = GameData.AllAddOns().Where(robot.CanMount).ToList();
            var sets = new List<AddOnDef[]> { new AddOnDef[0] };
            sets.AddRange(kinds.Select(k => new[] { k }));
            for (int i = 0; i < kinds.Count; i++)
                for (int j = i + 1; j < kinds.Count; j++) sets.Add(new[] { kinds[i], kinds[j] });
            Debug.Log($"[IronClash] Fit sheet {robot.Name}: " + string.Join("; ", sets.Select((s, i) =>
                $"{i} {(s.Length == 0 ? "bare" : string.Join("+", Fittings.For(robot, s).Select(f => f.Model + (f.Rear ? " (rear)" : ""))))}")));
            var fx = FindFirstObjectByType<Fx>();
            const int columns = 6;
            for (int i = 0; i < sets.Count; i++)
            {
                if (only >= 0 && i != only) continue;
                var loadout = RobotLoadout.For(robot, sets[i]);
                var sim = Simulation.CreateMatch(Arenas.ScrapYard, loadout, loadout, 1).Robots[0];
                _views.Add(RobotView.Create(sim, PracticeSession.PlayerPaint, fx, transform));
                _spots.Add(only >= 0 ? Vector3.zero : new Vector3(-10f + i % columns * 4f, 0f, 9f - i / columns * 4.6f));
            }
            Update();

            var cam = new GameObject("Fit Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localRotation = Quaternion.Euler(32f, 0f, 0f);
            cam.transform.localPosition = (only >= 0 ? Vector3.up * 0.5f : Vector3.zero) - cam.transform.localRotation * Vector3.forward * 30f;
            cam.orthographic = true;
            cam.orthographicSize = only >= 0 ? 1.6f : 6.6f;
            cam.depth = 100f;
            cam.farClipPlane = 80f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.055f, 0.07f);
        }

        void Update()
        {
            for (int i = 0; i < _views.Count; i++)
            {
                _views[i].Render(Vec2.Zero, _heading, 1f);
                _views[i].transform.localPosition = _spots[i];
                _views[i].transform.localRotation = Greybox.Yaw(_heading);
            }
        }

        void OnDestroy()
        {
            foreach (var c in _hidden) if (c != null) c.enabled = true;
        }
    }
}
