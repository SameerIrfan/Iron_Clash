using System.Collections.Generic;
using IronClash.Core.Combat;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// The Championship Cage (README.md, Appendix A 5 and C): from the owner's picture, white truss towers on red bases with
    /// blue spotlights, flame jets along the far wall, the red and blue corners painted on the floor; the two hammers hang
    /// from gantries off the side walls, and the pit in the middle opens through hatch doors.
    /// </summary>
    public sealed partial class ArenaView
    {
        static readonly Color SpotBlue = new Color(0.35f, 0.55f, 1f), PyroColor = new Color(1f, 0.55f, 0.15f);

        static Style CageStyle => new Style
        {
            Ambient = new Color(0.46f, 0.48f, 0.64f), Equator = new Color(0.30f, 0.28f, 0.40f), Ground = new Color(0.10f, 0.09f, 0.12f),
            KeyColor = new Color(1f, 0.96f, 0.92f), KeyIntensity = 1.5f, KeyAngles = new Vector3(62f, 15f, 0f),
            Background = new Color(0.04f, 0.03f, 0.08f), PointColor = SpotBlue, Cage = true,
        };

        /// <summary>The flame jets on the far wall: where they sit, and when each fires next.</summary>
        readonly List<Vector3> _jets = new List<Vector3>();
        float _nextPyro = 6f, _pyroUntil = -1f;
        int _pyroSweep = -1;
        float _pyroSweepNext;

        CameraRig _rig;
        Material _hammerWarn, _hammerLive, _cagePitWarn, _cagePitLive;

        // ---------------------------------------------------------------- building

        static Material TwoSided(Material m)
        {
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            return m;
        }

        /// <summary>A flat square frame round the middle, facing up: from <paramref name="inner"/> to <paramref name="outer"/> metres out.</summary>
        Mesh SquareFrame(string name, float inner, float outer, float y)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                float x = i == 0 || i == 3 ? -1f : 1f, z = i < 2 ? -1f : 1f; // the corners, anticlockwise from the south-west
                verts.Add(new Vector3(x * inner, y, z * inner));
                verts.Add(new Vector3(x * outer, y, z * outer));
                int k = i * 2, n = (k + 2) % 8;
                tris.AddRange(new[] { k, n, k + 1, k + 1, n, n + 1 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, new Vector2[8]);
            mesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white, Color.white, Color.white, Color.white, Color.white });
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Keep(mesh);
            return mesh;
        }

        GameObject MeshObject(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ---------------------------------------------------------------- the hammers and the pit

        static Texture2D _cageDiscTex;

        /// <summary>A plain white disc: the hammer plate's warning glow.</summary>
        static Texture2D CageDiscTexture => _cageDiscTex != null ? _cageDiscTex : _cageDiscTex = Drawn("CageDisc", 64, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
            return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * 20f));
        });

        /// <summary>How far a hammer's arm leans back in the warning, in degrees.</summary>
        const float ArmWindUp = 14f;

        // ---------------------------------------------------------------- per frame

        void TickHammer(HazardVisual v, float fightTime, bool fighting)
        {
            var hz = v.Def;
            var phase = fighting ? hz.PhaseAt(fightTime) : HazardPhase.Idle;
            float t = fighting ? (Mathf.Max(0f, fightTime) + hz.OffsetSeconds) % hz.Period : 99f;
            float side = v.Half.x;
            // Degrees from upright toward the plate: leaning back through the warning, down on the plate while live
            float target = 0f, shake = 0f;
            if (phase == HazardPhase.Active) target = 90f;
            else if (phase == HazardPhase.Warning)
            {
                float u = Mathf.Clamp01((t - hz.IdleSeconds) / hz.WarningSeconds);
                target = -ArmWindUp * Mathf.SmoothStep(0f, 1f, u);
                shake = 0.6f * u;
            }
            float now = Mathf.MoveTowards(v.ArmAngle, target, Time.deltaTime * (phase == HazardPhase.Active ? 1500f : 70f));
            v.ArmAngle = now;
            if (v.Ram != null)
                v.Ram.rotation = Quaternion.AngleAxis(side * (now + (shake > 0f ? Random.Range(-shake, shake) : 0f)), Vector3.forward) * v.RamRest;

            bool show = phase == HazardPhase.Active || (phase == HazardPhase.Warning && Mathf.Repeat(Time.time * 6f, 1f) < 0.5f);
            foreach (var r in v.Overlays)
            {
                r.enabled = show;
                r.sharedMaterial = phase == HazardPhase.Active ? _hammerLive : _hammerWarn;
            }

            if (phase == HazardPhase.Active && v.Last != HazardPhase.Active)
            {
                // The slam: dust and sparks thrown out, a shockwave, the floor shakes
                var at = v.Centre + Vector3.up * 0.1f;
                _fx.Shockwave(at, 4.6f);
                _fx.Crack(at, 2.6f);
                _fx.Dust(at, 22);
                _fx.Sparks(at + Vector3.up * 0.2f, 22);
                _fx.LightFlash(at + Vector3.up * 0.8f, new Color(1f, 0.82f, 0.55f), 3f, 8f, 0.12f);
                _rig?.Shake(0.2f);
                float pan = _cam != null ? GameAudio.PanOf(at, _cam) : 0f;
                GameAudio.Play("hammer_hit", 0.9f, 0.62f, pan);
                GameAudio.Play("wall_hit", 0.6f, 0.7f, pan);
            }
            v.Last = phase;
        }

        void TickPit(HazardVisual v, float fightTime, bool fighting)
        {
            var hz = v.Def;
            var phase = hz.PhaseAt(fightTime);
            if (fighting)
            {
                // The doors: shut, sliding apart through the warning, open (and left as they are once the fight stops)
                float open = phase == HazardPhase.Active ? 1f
                    : phase == HazardPhase.Warning ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((fightTime - hz.IdleSeconds) / hz.WarningSeconds)) : 0f;
                float shake = phase == HazardPhase.Warning ? 0.015f : 0f;
                foreach (var (door, rest, side) in v.Doors)
                    door.position = rest + Vector3.right * (side * open * v.DoorTravel) + Vector3.forward * Random.Range(-shake, shake);
            }
            bool warn = fighting && phase == HazardPhase.Warning;
            bool live = phase == HazardPhase.Active && (fighting || v.Last == HazardPhase.Active);
            foreach (var r in v.Overlays)
            {
                r.enabled = (warn && Mathf.Repeat(Time.time * 4f, 1f) < 0.55f) || live;
                r.sharedMaterial = live ? _cagePitLive : _cagePitWarn;
            }
            if (warn && v.Last != HazardPhase.Warning) Pyro(hz.WarningSeconds); // the flame jets roar as the doors part
            if (fighting && phase == HazardPhase.Active && v.Last != HazardPhase.Active)
            {
                _fx.Dust(v.Centre + Vector3.up * 0.1f, 18);
                _rig?.Shake(0.15f);
                GameAudio.Play("wall_hit", 0.7f, 0.5f);
            }
            if (fighting) v.Last = phase;
        }

        /// <summary>All the flame jets fire for <paramref name="seconds"/> (the pit opening, a robot falling in).</summary>
        public void Pyro(float seconds)
        {
            if (_jets.Count == 0) return;
            _pyroUntil = Time.time + seconds;
            GameAudio.Play("flame_hit", 0.5f, 0.8f);
        }

        /// <summary>The flame jets: a burst now and then running along the wall, and all of them at once for <see cref="Pyro"/>.</summary>
        void TickPyro(bool fighting)
        {
            if (_jets.Count == 0) return;
            bool all = Time.time < _pyroUntil;
            if (fighting && !all)
            {
                _nextPyro -= Time.deltaTime;
                if (_nextPyro <= 0f)
                {
                    _nextPyro = Random.Range(9f, 15f);
                    _pyroSweep = 0;
                    _pyroSweepNext = 0f;
                }
            }
            if (_pyroSweep >= 0)
            {
                _pyroSweepNext -= Time.deltaTime;
                if (_pyroSweepNext <= 0f)
                {
                    Jet(_jets[_pyroSweep], 6);
                    _pyroSweep++;
                    _pyroSweepNext = 0.16f;
                    if (_pyroSweep >= _jets.Count) _pyroSweep = -1;
                }
            }
            if (all && Time.frameCount % 2 == 0)
                foreach (var p in _jets) Jet(p, 1);
        }

        void Jet(Vector3 p, int puffs)
        {
            for (int i = 0; i < puffs; i++) _fx.Fire(p + Random.insideUnitSphere * 0.1f, Vector3.up * Random.Range(4f, 6.5f) + Random.insideUnitSphere * 0.4f, 1);
            if (Random.value < 0.5f) _fx.FlameJet(p, Vector3.up, 2.6f);
            if (puffs > 1) _fx.LightFlash(p + Vector3.up * 1.2f, PyroColor, 2.5f, 9f, 0.25f);
        }
    }
}
