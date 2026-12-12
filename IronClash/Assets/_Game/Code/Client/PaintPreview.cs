using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using IronClash.Core.Progression;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Autoplay check sheet for paint jobs (-paintshot): every robot with a pattern, a three-digit number and three
    /// stickers, seen from behind and above as in battle, with the menus hidden. One row red, one row blue.
    /// </summary>
    public sealed class PaintPreview : MonoBehaviour
    {
        readonly List<RobotView> _views = new List<RobotView>();
        readonly List<Canvas> _hidden = new List<Canvas>();

        public static GameObject Build()
        {
            var go = new GameObject("Paint Preview");
            go.transform.position = new Vector3(0f, -200f, 0f);
            go.AddComponent<PaintPreview>().Setup();
            return go;
        }

        void Setup()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas) { c.enabled = false; _hidden.Add(c); }
            var fx = FindFirstObjectByType<Fx>();
            Greybox.Box(transform, new Vector3(0f, -0.05f, 0f), new Vector3(20f, 0.1f, 12f), new Color(0.2f, 0.21f, 0.23f), "Floor");
            for (int i = 0; i < GameData.Robots.Count; i++)
            {
                var loadout = MatchSetup.Loadout(GameData.Robots[i].Id, new string[0]);
                var sim = Simulation.CreateMatch(Arenas.ScrapYard, loadout, loadout, 1).Robots[0];
                var holder = new GameObject("Slot" + i).transform;
                holder.SetParent(transform, false);
                holder.localPosition = new Vector3(-4.2f + (i % 4) * 2.8f, 0f, i < 4 ? 1.9f : -1.6f);
                var paint = new Customisation { PatternId = Cosmetics.Patterns[1 + i], NumberPlate = (107 + i * 37).ToString(), AccentColor = Cosmetics.Colours[i % 2 == 0 ? 1 : 4 + i].Rgba };
                for (int k = 0; k < 3; k++) paint.DecalIds[k] = Cosmetics.Stickers[(i * 3 + k) % Cosmetics.Stickers.Length];
                _views.Add(RobotView.Create(sim, i % 2 == 0 ? PracticeSession.PlayerPaint : PracticeSession.OpponentPaint, fx, holder, paint));
            }
            Update();

            var cam = new GameObject("Paint Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = new Vector3(0f, 7.2f, -5.6f);
            cam.transform.localRotation = Quaternion.Euler(54f, 0f, 0f);
            cam.fieldOfView = 48f;
            cam.depth = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.055f, 0.07f);
        }

        void Update()
        {
            foreach (var v in _views)
            {
                v.Render(Vec2.Zero, 0f, 1f);
                v.transform.localPosition = Vector3.zero;
                v.transform.localRotation = Quaternion.identity;
            }
        }

        void OnDestroy()
        {
            foreach (var c in _hidden) if (c != null) c.enabled = true;
        }
    }
}
