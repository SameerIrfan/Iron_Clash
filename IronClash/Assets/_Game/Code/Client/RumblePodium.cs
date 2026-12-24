using System.Collections.Generic;
using IronClash.Core.Combat;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Scrap Rumble's podium: when the last robot is standing, three steel steps rise out of the arena floor, the third
    /// and second placed robots drop onto theirs (patched up enough to stand, their lost plates still missing), the winner
    /// lands on the top step and strikes its victory pose. The steps carry their place in gold, silver and bronze trim and
    /// one, two or three lamps on the front, so no text is needed over the results. Everything is built under the match's
    /// root and goes with it; the fight's state is untouched. A tap skips to the end.
    /// </summary>
    public sealed class RumblePodium
    {
        /// <summary>Steps rising, then the three drop-ins.</summary>
        const float RiseEnd = 0.5f, DropFall = 0.4f;
        static readonly float[] DropAt = { 1.15f, 0.85f, 0.55f }; // winner last
        static readonly float[] Height = { 1.1f, 0.72f, 0.45f };
        static readonly Color[] Trim = { new Color(1f, 0.76f, 0.22f), new Color(0.78f, 0.8f, 0.84f), new Color(0.78f, 0.47f, 0.24f) };
        const float DropHeight = 6f;

        public const float PoseFrom = 1.45f;
        public static float Seconds => PoseFrom + VictoryPose.Seconds;

        readonly GameObject _root;
        readonly Transform[] _steps = new Transform[3];
        readonly RobotView[] _views = new RobotView[3];
        readonly RobotView[] _own = new RobotView[3]; // views made for the podium (null for the winner's own)
        readonly Vector3[] _spot = new Vector3[3];
        readonly float[] _heading = new float[3];
        readonly bool[] _landed = new bool[3];
        readonly List<RobotView> _hidden = new List<RobotView>();
        readonly Fx _fx;
        readonly CameraRig _cam;
        readonly string _poseId, _horn;
        readonly IronClash.Core.Data.WeaponDef _weapon;
        readonly float _width;
        float _t, _after;

        /// <summary>The winner's pose once it has begun (null before).</summary>
        public VictoryPose Pose { get; private set; }
        public float Age => _t;
        public bool Done => _t >= Seconds;
        /// <summary>Slots of the robots on the steps, first to third (-1 where a rumble had fewer).</summary>
        public readonly int[] Slots = { -1, -1, -1 };

        public void Skip()
        {
            _t = Mathf.Max(_t, Seconds);
            for (int i = 0; i < 3; i++) if (_views[i] != null) Land(i, quiet: true);
            Pose?.Skip();
        }

        /// <param name="views">The match's robot views, by slot; the winner's own is used, the others are hidden.</param>
        /// <param name="paintOf">Each slot's paint and decals.</param>
        public RumblePodium(MatchState s, RobotView[] views, Transform matchRoot, Fx fx, CameraRig cam, string winnerPose,
                            System.Func<int, IronClash.Core.Progression.Customisation> paintOf)
        {
            _fx = fx;
            _cam = cam;
            _root = new GameObject("RumblePodium");
            _root.transform.SetParent(matchRoot, false);

            for (int i = 0; i < s.Robots.Length; i++)
            {
                int place = s.Robots[i].Place;
                if (place >= 1 && place <= 3 && Slots[place - 1] < 0) Slots[place - 1] = i;
            }
            if (Slots[0] < 0) Slots[0] = s.Winner;
            var top = paintOf?.Invoke(Slots[0]);
            _poseId = top?.PoseId;
            _horn = top?.HornId;
            _weapon = s.Robots[Slots[0]].Primary?.Def;

            float widest = 0f;
            foreach (int slot in Slots) if (slot >= 0) widest = Mathf.Max(widest, s.Robots[slot].Def.Radius);
            _width = Mathf.Max(2f, widest * 2f + 0.5f);
            // The owner's steps (Venues/Props/PR_Podium) are 2.52 m across: never narrower than that, wider for a big robot
            _owners = Resources.Load<GameObject>("Venues/Props/PR_Podium");
            if (_owners != null) _width = Mathf.Max(_width, OwnerStep);

            // Every robot in the arena leaves the floor to the three
            foreach (var v in views)
                if (v != null && v.gameObject.activeSelf) { v.gameObject.SetActive(false); _hidden.Add(v); }

            for (int p = 0; p < 3; p++)
            {
                // Viewed from the front: second on the left, the winner in the middle, third on the right
                float x = p == 0 ? 0f : p == 1 ? _width + 0.1f : -(_width + 0.1f);
                _spot[p] = new Vector3(x, Height[p], 0f);
                _heading[p] = p == 0 ? 0f : p == 1 ? -12f : 12f; // the two below turned a little towards the winner's camera
                _steps[p] = BuildStep(p, x);
                int slot = Slots[p];
                if (slot < 0) continue;
                if (p == 0 && s.Robots[slot].InPlay && !s.Robots[slot].Disabled)
                {
                    _views[p] = views[slot];
                }
                else
                {
                    // A knocked-out robot was wrecked and hauled away (a hill's winner too, wrecked as time ran out): it
                    // comes back patched up enough to stand
                    var sim = s.Robots[slot].Clone();
                    sim.Health = Mathf.Max(sim.Health, sim.MaxHealth * 0.36f);
                    sim.Disabled = false;
                    sim.Out = false;
                    sim.StunTimer = sim.BurnTimer = sim.SlowTimer = 0f;
                    sim.Vel = default;
                    sim.Knock = default;
                    var v = RobotView.Create(sim, PracticeSession.CornerOf(slot), fx, _root.transform, paintOf?.Invoke(slot));
                    GroundShadow.Add(v);
                    _own[p] = v;
                    _views[p] = v;
                }
                _views[p].gameObject.SetActive(false);
            }
            GameAudio.Play("crowd_cheer", 0.5f);
        }

        const float OwnerStep = 2.52f;
        readonly GameObject _owners;

        Transform BuildStep(int place, float x)
        {
            var step = new GameObject("Step" + (place + 1)).transform;
            step.SetParent(_root.transform, false);
            step.localPosition = new Vector3(x, -Height[place], 0f); // below the floor until it rises
            if (OwnerSteps(step, place)) return step;
            float h = Height[place], w = _width;
            Greybox.Box(step, new Vector3(0f, h / 2f, 0f), new Vector3(w, h, w), new Color(0.17f, 0.18f, 0.2f), "Body");
            Greybox.Box(step, new Vector3(0f, h + 0.03f, 0f), new Vector3(w + 0.12f, 0.06f, w + 0.12f), Trim[place], "Top");
            Greybox.Box(step, new Vector3(0f, 0.04f, 0f), new Vector3(w + 0.16f, 0.08f, w + 0.16f), new Color(0.1f, 0.1f, 0.11f), "Foot");
            // The place in lamps along the front (the camera looks from +z)
            int lamps = place + 1;
            for (int i = 0; i < lamps; i++)
            {
                float lx = (i - (lamps - 1) / 2f) * 0.34f;
                Greybox.Box(step, new Vector3(lx, h * 0.55f, w / 2f + 0.02f), new Vector3(0.2f, 0.2f, 0.05f), Trim[place], "Lamp", unlit: true);
            }
            Greybox.Box(step, new Vector3(0f, h - 0.1f, w / 2f + 0.015f), new Vector3(w, 0.05f, 0.03f), Trim[place] * 0.7f, "Band", unlit: true);
            return step;
        }

        /// <summary>The owner's step for this place (STEP_1 to STEP_3, the same heights), its front to the camera, widened for a
        /// big robot. False when the podium is missing: then the greybox step is built.</summary>
        bool OwnerSteps(Transform step, int place)
        {
            if (_owners == null) return false;
            // The whole podium as imported, the other two steps left out, slid so this one stands on the step's spot; a holder
            // in the step's own axes widens it
            var holder = new GameObject("Owner").transform;
            holder.SetParent(step, false);
            var inst = Object.Instantiate(_owners, holder, false);
            Transform mine = null;
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("STEP_")) continue;
                if (t.name == "STEP_" + (place + 1)) mine = t;
                else t.gameObject.SetActive(false);
            }
            if (mine == null) { Object.Destroy(holder.gameObject); return false; }
            var off = holder.InverseTransformPoint(mine.position);
            inst.transform.localPosition -= new Vector3(off.x, 0f, off.z);
            float s = _width / OwnerStep;
            holder.localScale = new Vector3(s, 1f, s);
            ArenaView.Dress(inst.transform, null);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            return true;
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        public void Tick(float dt)
        {
            _t += dt;
            if (Done) _after += dt;
            float rise = Smooth(Mathf.Clamp01(_t / RiseEnd));
            for (int p = 0; p < 3; p++)
            {
                var pos = _steps[p].localPosition;
                _steps[p].localPosition = new Vector3(pos.x, -Height[p] * (1f - rise), pos.z);
                if (_t < RiseEnd && Time.frameCount % 4 == p) _fx.Dust(new Vector3(pos.x, 0.05f, 0f) + Random.insideUnitSphere * _width * 0.4f, 1);
            }
            for (int p = 0; p < 3; p++)
            {
                var v = _views[p];
                if (v == null) continue;
                float since = _t - DropAt[p];
                if (since < 0f) continue;
                if (!v.gameObject.activeSelf) v.gameObject.SetActive(true);
                float fall = Mathf.Clamp01(since / DropFall);
                if (p == 0 && Pose != null) { Pose.Tick(dt); Render(v); continue; }
                v.Stage(_spot[p], _heading[p], DropHeight * (1f - fall * fall), Vector3.zero);
                v.Pose(0f, 0f, 0f);
                if (fall >= 1f && !_landed[p]) Land(p, quiet: false);
                Render(v);
            }
            if (Pose == null && _t >= PoseFrom && _views[0] != null)
            {
                Land(0, quiet: true);
                Pose = new VictoryPose(_views[0], _poseId, _weapon, _fx, null, 99f, _spot[0], _heading[0]) { Horn = _horn };
            }
            Film();
        }

        void Land(int p, bool quiet)
        {
            var v = _views[p];
            if (v == null) return;
            v.gameObject.SetActive(true);
            v.Stage(_spot[p], _heading[p], 0f, Vector3.zero);
            if (_landed[p]) return;
            _landed[p] = true;
            if (quiet) return;
            _fx.Dust(_spot[p] + Vector3.up * 0.05f, 14);
            _fx.Sparks(_spot[p] + Vector3.up * 0.1f, 8);
            _cam?.Shake(p == 0 ? 0.22f : 0.12f);
            GameAudio.Play("wall_hit", 0.55f, p == 0 ? 0.8f : 1.05f);
            Haptics.Pulse(p == 0 ? 0.35f : 0.2f);
        }

        /// <summary>The podium's own robots are drawn here (the session draws only the match's views).</summary>
        void Render(RobotView v)
        {
            if (v == _views[0] && _own[0] == null) return; // the winner's own view: the session draws it
            v.Render(default, 0f, 1f);
        }

        /// <summary>
        /// All three from the front, close and a little low; once the results are up, high on the right of the screen,
        /// clear of the standings on the left and the panel below. The camera looks from +z, so +x is the screen's left.
        /// </summary>
        void Film()
        {
            if (_cam == null) return;
            float aside = Smooth(Mathf.Clamp01(_after / 0.8f));
            float yaw = 180f + 6f * Mathf.Sin(_t * 0.35f);
            var focus = new Vector3(0f, Height[0] * 0.7f + 0.4f, 0f) + (Vector3.right * (_width * 1.9f) + Vector3.down * 2.3f) * aside;
            float distance = _width * 2f + 3.6f + 6.5f * aside;
            _cam.Cinematic(focus, yaw, 9f + 7f * aside, distance);
        }
    }
}
