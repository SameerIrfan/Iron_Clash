using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Autoplay check sheet for the chainsaws' chains (-sawshot): every robot that can carry one, close up, in ten pictures a
    /// moment apart: four ticking over (saw_0 to saw_3), four cutting (saw_4 to saw_7) and two stopped (the top row knocked
    /// out, the bottom row stunned or without power). The chains' speeds are in the log. "-sawshot far" shows the far meshes.
    /// </summary>
    public sealed class SawPreview : MonoBehaviour
    {
        const int Pictures = 10, Cut = 4, Stop = 8;
        readonly List<RobotView> _views = new List<RobotView>();
        readonly List<RobotSim> _sims = new List<RobotSim>();
        readonly List<Vector3> _spots = new List<Vector3>();
        readonly List<Canvas> _hidden = new List<Canvas>();
        const float Heading = 100f;
        int _taken;
        bool _far;

        public static GameObject Build(string page)
        {
            var go = new GameObject("Saw Preview");
            go.transform.position = new Vector3(0f, -200f, 0f);
            go.AddComponent<SawPreview>().Setup(page == "far");
            return go;
        }

        /// <summary>After a picture: the wait until the next one, and its name.</summary>
        public float Next(ref string shot)
        {
            Debug.Log($"[AutoPlay] {shot} chain speeds " + string.Join(" ", _views.Select(v => v.ChainSpeed(0).ToString("0.00"))));
            if (++_taken >= Pictures) return -1f;
            shot = $"saw_{_taken}.png";
            if (_taken == Stop)
            {
                for (int i = 0; i < _sims.Count; i++)
                    if (i < 3) _sims[i].Disabled = true;
                    else if (i == 3) _sims[i].StunTimer = 99f;
                    else _sims[i].PowerCutTimer = 99f;
                foreach (var v in _views) v.HoldStrike(-2);
                return 1f; // run down
            }
            if (_taken != Cut) return 0.05f;
            foreach (var v in _views) v.HoldStrike(0);
            return 0.6f; // up to speed
        }

        void Setup(bool far)
        {
            _far = far;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas) { c.enabled = false; _hidden.Add(c); }
            Greybox.Box(transform, new Vector3(0f, -0.05f, 0f), new Vector3(60f, 0.1f, 60f), new Color(0.3f, 0.31f, 0.33f), "Floor");
            var fx = FindFirstObjectByType<Fx>();
            var saw = GameData.AllAddOns().First(a => a.Id == "chainsaw_t0");
            foreach (var robot in GameData.Robots.Where(r => r.CanMount(saw)))
            {
                var loadout = RobotLoadout.For(robot, saw);
                var sim = Simulation.CreateMatch(Arenas.ScrapYard, loadout, loadout, 1).Robots[0];
                _sims.Add(sim);
                _views.Add(RobotView.Create(sim, PracticeSession.PlayerPaint, fx, transform));
                int i = _spots.Count;
                _spots.Add(new Vector3(-3.3f + i % 3 * 2.9f, 0f, 1.3f - i / 3 * 2.4f));
            }
            Update();

            var cam = new GameObject("Saw Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localRotation = Quaternion.Euler(38f, 0f, 0f);
            cam.transform.localPosition = Vector3.up * 0.6f - cam.transform.localRotation * Vector3.forward * 30f;
            cam.orthographic = true;
            cam.orthographicSize = 2.4f;
            cam.depth = 100f;
            cam.farClipPlane = 80f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.055f, 0.07f);
        }

        void Update()
        {
            for (int i = 0; i < _views.Count; i++)
            {
                _views[i].Render(Vec2.Zero, Heading * Mathf.Deg2Rad, 1f);
                _views[i].transform.localPosition = _spots[i];
                _views[i].transform.localRotation = Greybox.Yaw(Heading * Mathf.Deg2Rad);
            }
        }

        void LateUpdate()
        {
            foreach (var v in _views)
                foreach (var r in v.GetComponentsInChildren<MeshRenderer>())
                    if (r.GetComponent<MeshFilter>().sharedMesh is Mesh m && m.lodCount > 1) r.forceMeshLod = (short)(_far ? 1 : 0);
        }

        void OnDestroy()
        {
            foreach (var c in _hidden) if (c != null) c.enabled = true;
        }
    }
}
