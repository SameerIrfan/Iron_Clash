using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Autoplay check sheets for the battle's effects (-fxsheet): each effect goes off beside a robot, seen from the fight
    /// camera's angle, and is photographed at five moments, a row each, six rows to a picture (fx_0.png and on). Quits when
    /// they are all done.
    /// </summary>
    public sealed class FxPreview : MonoBehaviour
    {
        const int W = 440, H = 300, Rows = 6;
        static readonly float[] Moments = { 0.034f, 0.1f, 0.22f, 0.45f, 0.9f };

        string _dir;
        Fx _fx;
        Camera _cam;
        RobotView _robot;
        RenderTexture _rt;


        public static GameObject Build(string dir)
        {
            var go = new GameObject("Fx Preview");
            var p = go.AddComponent<FxPreview>();
            p._dir = dir;
            p.StartCoroutine(p.Run());
            return go;
        }

        void Stage()
        {
            var at = new Vector3(0f, 0f, 400f); // clear of any arena, at its floor's height: sparks bounce on y = 0
            transform.position = at;
            Greybox.Box(transform, new Vector3(0f, -0.05f, 0f), new Vector3(40f, 0.1f, 40f), new Color(0.17f, 0.175f, 0.185f), "Floor");
            _fx = Fx.Create(transform);
            var loadout = RobotLoadout.For(GameData.Robot("jugg_anvil"));
            var sim = Simulation.CreateMatch(Arenas.Substation, loadout, loadout, 1).Robots[0];
            var holder = new GameObject("Robot").transform;
            holder.SetParent(transform, false);
            _robot = RobotView.Create(sim, PracticeSession.OpponentPaint, _fx, holder);
            _robot.Parked = true;
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _cam = new GameObject("Fx Camera").AddComponent<Camera>();
            _cam.transform.SetParent(transform, false);
            _cam.transform.localRotation = Quaternion.Euler(50f, 0f, 0f);
            _cam.transform.localPosition = new Vector3(0f, 0.6f, 0f) - _cam.transform.localRotation * Vector3.forward * 11f;
            _cam.fieldOfView = 20f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.05f, 0.055f, 0.07f);
            _cam.targetTexture = _rt;
            _fx.View = _cam;
        }

        void LateUpdate()
        {
            if (_robot == null) return;
            _robot.Render(Vec2.Zero, Mathf.PI, 1f);
            _robot.transform.localPosition = new Vector3(0f, 0f, 1.3f);
            _robot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        IEnumerator Run()
        {
            Stage();
            var hit = transform.position + new Vector3(0f, 0.6f, 0.1f);
            var floor = new Vector3(hit.x, 0f, hit.z - 0.6f);
            var into = Vector3.forward;
            // Name; what sets it off; how long it is kept up (0: once)
            var all = new List<(string name, Action go, float keep, float every)>
            {
                ("damaged", () => _fx.Sputter(hit + Vector3.up * 0.2f, new Vector3(0.7f, 0f, -1f), false), 0f, 0f),
                ("failing", () => { _fx.Sputter(hit + Vector3.up * 0.2f, new Vector3(-0.7f, 0f, -1f), true); _fx.Smoke(hit + Vector3.up * 0.3f); }, 0f, 0f),
                ("collision", () => _fx.Sparks(hit, 18), 0f, 0f),
            };
            foreach (WeaponType w in Enum.GetValues(typeof(WeaponType)))
            {
                var type = w;
                all.Add((w.ToString(), () => _fx.WeaponHit(type, hit, into, 0.8f, false), 0f, 0f));
            }
            all.Add(("rear hit", () => _fx.WeaponHit(WeaponType.SpikeLance, hit, into, 1f, true), 0f, 0f));
            all.Add(("saw grind", () => _fx.WeaponGrind(WeaponType.SawDisc, hit, into), 0.5f, 0.05f));
            all.Add(("chainsaw grind", () => _fx.WeaponGrind(WeaponType.Chainsaw, hit, into), 0.5f, 0.05f));
            all.Add(("blade grind", () => _fx.WeaponGrind(WeaponType.SpinningBlade, hit, into), 0.5f, 0.05f));
            all.Add(("flamethrower", () => { _fx.Fire(hit + Vector3.left * 1.6f, Vector3.right * 5f, 2); _fx.FlameJet(hit + Vector3.left * 1.6f, Vector3.right, 1.4f); }, 0.6f, 0.04f));
            all.Add(("flame vent", () => { _fx.Flame(floor + Vector3.Scale(UnityEngine.Random.insideUnitSphere, new Vector3(0.6f, 0f, 0.6f))); }, 0.9f, 0.05f));
            all.Add(("shield", () => _fx.ShieldHit(hit, into), 0f, 0f));
            all.Add(("electric", () => _fx.Electric(hit, 40), 0f, 0f));
            all.Add(("live floor", () => _fx.Crackle(floor, 1.8f), 0.6f, 0.06f));
            all.Add(("smoke", () => _fx.Smoke(hit + Vector3.up * 0.4f), 0.6f, 0.1f));
            all.Add(("steam", () => _fx.Steam(hit, Vector3.back, 4), 0f, 0f));
            all.Add(("dust", () => _fx.Dust(floor + Vector3.up * 0.1f, 14), 0f, 0f));
            all.Add(("slam", () => { _fx.Shockwave(floor, 4.6f); _fx.Crack(floor, 2.4f); }, 0f, 0f));
            all.Add(("scrap", () => _fx.Shards(hit, Vector3.back, 8), 0f, 0f));
            all.Add(("explosion", () => _fx.Explosion(hit), 0f, 0f));
            all.Add(("big explosion", () => _fx.BigExplosion(hit, 8), 0f, 0f));

            Time.captureDeltaTime = 1f / 60f; // the same moments every time, however fast the computer
            Texture2D sheet = null;
            var names = new List<string>();
            for (int k = 0; k < all.Count; k++)
            {
                int row = k % Rows;
                if (row == 0) { sheet = new Texture2D(W * Moments.Length, H * Rows, TextureFormat.RGB24, false); names.Clear(); }
                names.Add(all[k].name);
                foreach (var ps in _fx.GetComponentsInChildren<ParticleSystem>()) ps.Clear();
                yield return null;
                float t = 0f, next = 0f;
                int shot = 0;
                all[k].go();
                next = all[k].every;
                while (shot < Moments.Length)
                {
                    yield return new WaitForEndOfFrame();
                    t += Time.captureDeltaTime;
                    if (t >= Moments[shot])
                    {
                        var was = RenderTexture.active;
                        RenderTexture.active = _rt;
                        sheet.ReadPixels(new Rect(0, 0, W, H), shot * W, (Rows - 1 - row) * H, false);
                        RenderTexture.active = was;
                        shot++;
                    }
                    if (all[k].keep > 0f && t < all[k].keep && t >= next) { all[k].go(); next += all[k].every; }
                }
                if (row == Rows - 1 || k == all.Count - 1)
                {
                    sheet.Apply();
                    int page = k / Rows;
                    File.WriteAllBytes(Path.Combine(_dir, $"fx_{page}.png"), sheet.EncodeToPNG());
                    Debug.Log($"[AutoPlay] Effects {page}: {string.Join(", ", names)}");
                    Destroy(sheet);
                }
            }
            Time.captureDeltaTime = 0f;
            Debug.Log("[AutoPlay] Done");
            Application.Quit(0);
        }
    }
}
