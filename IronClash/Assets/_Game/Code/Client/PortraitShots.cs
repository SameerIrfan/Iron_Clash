using System.Collections.Generic;
using System.IO;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Takes the robots' pictures for the menus and the battle HUD (-portraits): all eight in clean red and blue, as the game
    /// draws them, on a clear background. Saves robot_&lt;name&gt;_&lt;colour&gt;.png in the shot folder; ArtSource/tools/make_robot_pictures.py
    /// trims them into Select_* and Portrait_*. Take them again after a change to the robots or their look.
    /// </summary>
    public sealed class PortraitShots : MonoBehaviour
    {
        const int Size = 1536;
        const float Below = -200f; // under everything else, so nothing stands behind the robots

        readonly List<(RobotView view, string name, float heading)> _shots = new List<(RobotView, string, float)>();

        public static GameObject Build(string dir)
        {
            var go = new GameObject("Portrait Shots");
            var shots = go.AddComponent<PortraitShots>();
            shots.Setup();
            shots.StartCoroutine(shots.Take(dir));
            return go;
        }

        void Setup()
        {
            var fx = FindFirstObjectByType<Fx>();
            foreach (var robot in GameData.Robots)
            {
                var loadout = RobotLoadout.For(robot);
                var sim = Simulation.CreateMatch(Arenas.ScrapYard, loadout, loadout, 1).Robots[0];
                string name = robot.Name.Replace(" ", "").ToLowerInvariant();
                float heading = (name == "roborage" ? 145f : 215f) * Mathf.Deg2Rad; // the saw robot faces the other way, as in the owner's pictures
                _shots.Add((RobotView.Create(sim, PracticeSession.PlayerPaint, fx, transform), name + "_red", heading));
                _shots.Add((RobotView.Create(sim, PracticeSession.OpponentPaint, fx, transform), name + "_blue", heading));
            }
            Update();
        }

        void Update()
        {
            foreach (var (view, _, heading) in _shots)
            {
                view.Render(Vec2.Zero, heading, 1f);
                view.transform.localPosition = new Vector3(0f, Below, 0f);
                view.transform.localRotation = Greybox.Yaw(heading);
            }
        }

        System.Collections.IEnumerator Take(string dir)
        {
            yield return null;
            yield return null;
            var cam = new GameObject("Portrait Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.enabled = false;
            cam.fieldOfView = 17f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.localRotation = Quaternion.Euler(31f, 0f, 0f); // as the owner's camera looks down
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            foreach (var (view, name, _) in _shots)
            {
                foreach (var s in _shots) s.view.gameObject.SetActive(s.view == view);
                cam.transform.localPosition = new Vector3(0f, Below + 0.4f, 0f) - cam.transform.localRotation * Vector3.forward * 11f;
                // Once on black and once on white: what differs is how clear each pixel is
                var dark = Shot(cam, rt, Color.black);
                var light = Shot(cam, rt, Color.white);
                for (int i = 0; i < dark.Length; i++)
                {
                    int clear = Mathf.Max(light[i].r - dark[i].r, light[i].g - dark[i].g, light[i].b - dark[i].b);
                    float solid = 1f - Mathf.Clamp(clear, 0, 255) / 255f;
                    dark[i] = solid <= 0f ? new Color32(0, 0, 0, 0)
                        : new Color32(Whole(dark[i].r / solid), Whole(dark[i].g / solid), Whole(dark[i].b / solid), Whole(solid * 255f));
                }
                var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                tex.SetPixels32(dark);
                File.WriteAllBytes(Path.Combine(dir, $"robot_{name}.png"), tex.EncodeToPNG());
                Destroy(tex);
            }
            cam.targetTexture = null;
            rt.Release();
            Destroy(rt);
            Debug.Log($"[AutoPlay] Robot pictures: {_shots.Count}");

            static byte Whole(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
        }

        static Color32[] Shot(Camera cam, RenderTexture rt, Color ground)
        {
            cam.backgroundColor = ground;
            cam.Render();
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = was;
            var pixels = tex.GetPixels32();
            Destroy(tex);
            return pixels;
        }
    }
}
