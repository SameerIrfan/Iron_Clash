using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Autoplay check sheet for the robots' colours (-coloursheet garage, or an arena's id): all eight in clean red and blue from
    /// the angle of the owner's own renders (OwnerArtPacks/Robots/models/Roster.jpg), under that place's light. Two pictures:
    /// colours_red and colours_blue. ArtSource/tools/compare_colours.py puts them beside the owner's and measures the difference.
    /// </summary>
    public sealed class ColourPreview : MonoBehaviour
    {
        readonly List<RobotView> _red = new List<RobotView>(), _blue = new List<RobotView>();
        readonly List<Canvas> _hidden = new List<Canvas>();
        string _place;
        bool _second, _taken;
        float _y;

        public static GameObject Build(string place)
        {
            var go = new GameObject("Colour Preview");
            go.AddComponent<ColourPreview>().Setup(place);
            return go;
        }

        void Setup(string place)
        {
            _place = place;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas) { c.enabled = false; _hidden.Add(c); }
            var fx = FindFirstObjectByType<Fx>();
            var arena = place == "garage" ? null : Arenas.ById(place);
            if (arena != null) ArenaView.Create(arena, fx, transform);
            else
            {
                _y = -200f;
                Greybox.Box(transform, new Vector3(0f, _y - 0.05f, 0f), new Vector3(60f, 0.1f, 60f), new Color(0.02f, 0.025f, 0.03f), "Floor");
            }
            // -finish metallic (matte, candy, chrome): the same sheet in another finish
            string finish = AutoPlay.Arg("-finish", "");
            var paint = finish == "" ? null : new Core.Progression.Customisation { FinishId = finish, MasteryRank = Core.Progression.Mastery.MaxRank };
            foreach (var robot in GameData.Robots)
            {
                var loadout = RobotLoadout.For(robot);
                var sim = Simulation.CreateMatch(Arenas.ScrapYard, loadout, loadout, 1).Robots[0];
                _red.Add(RobotView.Create(sim, PracticeSession.PlayerPaint, fx, transform, paint));
                _blue.Add(RobotView.Create(sim, PracticeSession.OpponentPaint, fx, transform, paint));
            }
            Update();

            var cam = new GameObject("Colour Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localRotation = Quaternion.Euler(31f, 0f, 0f);
            cam.transform.localPosition = new Vector3(0f, _y + 0.4f, 0f) - cam.transform.localRotation * Vector3.forward * 30f;
            cam.orthographic = true;
            cam.orthographicSize = 2.9f;
            cam.depth = 100f;
            cam.nearClipPlane = 20f; // past an arena's walls
            cam.farClipPlane = 80f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.025f, 0.03f);
        }

        void Update()
        {
            const float heading = 199f * Mathf.Deg2Rad; // as the owner's camera has it, a little from its side
            for (int i = 0; i < _red.Count; i++)
                foreach (var (v, on) in new[] { (_red[i], !_second), (_blue[i], _second) })
                {
                    v.gameObject.SetActive(on);
                    v.Render(Vec2.Zero, heading, 1f);
                    v.transform.localPosition = new Vector3((i % 4 - 1.5f) * 2.55f, _y, i < 4 ? 2.6f : -2.6f);
                    v.transform.localRotation = Greybox.Yaw(heading);
                }
        }

        /// <summary>The blue ones after the red ones; below 0 when both are taken.</summary>
        public float Next(ref string shot)
        {
            if (_taken) return -1f;
            _taken = true;
            StartCoroutine(Blue()); // the picture is taken at the end of the frame
            shot = $"colours_{_place}_blue.png";
            return 0.5f;
        }

        System.Collections.IEnumerator Blue()
        {
            yield return null;
            yield return null;
            _second = true;
        }

        void OnDestroy()
        {
            foreach (var c in _hidden) if (c != null) c.enabled = true;
        }
    }
}
