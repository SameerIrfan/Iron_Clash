using IronClash.Core.Data;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Victory poses (Ideas.md): what the winner does before the results come up, picked in the paint shop
    /// (<see cref="IronClash.Core.Progression.Cosmetics.Poses"/>). Salute: three flourishes of the base weapon. Spin: two
    /// turns on the spot. Hop: two hops. Rear up: nose in the air, engine roaring, then a slam back down. It moves the robot's
    /// model with the same staging as the Final Blow, so the fight's state is untouched. With a camera it films the robot
    /// (a tap skips it), then frames it high on the screen, clear of the results panel; without one it plays in the garage.
    /// </summary>
    public sealed class VictoryPose
    {
        public const float Seconds = 2.4f;
        /// <summary>The winner's horn sounds this far into the pose, once the arena's own horn has died away.</summary>
        const float HornAt = 0.45f;

        readonly RobotView _view;
        readonly Fx _fx;
        readonly CameraRig _cam;
        readonly string _id;
        readonly WeaponDef _weapon;
        readonly Vector3 _at;
        readonly float _heading, _side;
        float _t, _fxTick, _after;
        int _beat;
        bool _honked;

        /// <summary>The winner's horn (<see cref="IronClash.Core.Progression.Flair.Horns"/>); null or "none" is silent.</summary>
        public string Horn { get; set; }

        public bool Done => _t >= Seconds;
        /// <summary>Seconds since the pose began, and which pose it is.</summary>
        public float Age => _t;
        public string Id => _id;
        public void Skip() => _t = Mathf.Max(_t, Seconds);

        /// <param name="poseId">One of the paint shop's poses; an unknown one salutes.</param>
        /// <param name="cam">Films the pose in the arena; null in the garage (or on the Rumble podium, which films itself).</param>
        /// <param name="at">Where to pose (the podium's top step); the robot's own spot on the floor when null.</param>
        public VictoryPose(RobotView view, string poseId, WeaponDef baseWeapon, Fx fx, CameraRig cam, float arenaHalf, Vector3? at = null, float? heading = null)
        {
            _view = view;
            _id = System.Array.IndexOf(IronClash.Core.Progression.Cosmetics.Poses, poseId) >= 0 ? poseId : "salute";
            _weapon = baseWeapon;
            _fx = fx;
            _cam = cam;
            var p = view.transform.position;
            _at = at ?? new Vector3(p.x, 0f, p.z);
            _heading = heading ?? view.transform.eulerAngles.y;
            // Film from the front three-quarter that keeps the camera inside the arena
            float Out(float s)
            {
                var c = _at - Quaternion.Euler(0f, _heading + 180f + 35f * s, 0f) * Vector3.forward * 6f;
                return Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.z)) - arenaHalf;
            }
            _side = Out(1f) <= Out(-1f) ? 1f : -1f;
            if (cam != null) GameAudio.Play("crowd_cheer", 0.45f);
            if (_id == "spin" || _id == "rearup") GameAudio.Play("boost", 0.6f, _id == "spin" ? 1.1f : 0.85f);
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);
        static float Window(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));

        /// <param name="dt">Seconds since the last frame.</param>
        public void Tick(float dt)
        {
            _t += dt;
            _fxTick -= dt;
            if (!_honked && _t >= HornAt)
            {
                _honked = true;
                GameAudio.Horn(Horn, _cam != null ? 0.8f : 0.7f);
            }
            if (Done) _after += dt;
            float t = Mathf.Min(_t, Seconds);
            float lift = 0f, yaw = 0f, pitch = 0f, roll = 0f, windup = 0f, strike = 0f, spin = 0f;
            bool running = _weapon != null && _weapon.Mode == DamageMode.Continuous;
            switch (_id)
            {
                case "spin":
                {
                    float s = Window(t, 0.15f, 2.0f);
                    yaw = 720f * Smooth(s) * _side;
                    roll = 7f * Mathf.Sin(Mathf.PI * s) * _side; // leaning out of the turn
                    if (s > 0f && s < 1f && _fxTick <= 0f)
                    {
                        _fxTick = 0.05f;
                        _fx.Dust(_at + Quaternion.Euler(0f, _heading + yaw, 0f) * new Vector3(_side * 0.7f, 0.1f, -0.6f), 2);
                    }
                    spin = running ? 1f : 0f;
                    break;
                }
                case "hop":
                {
                    for (int i = 0; i < 2; i++)
                    {
                        float h = Window(t, 0.3f + i * 0.85f, 0.8f + i * 0.85f);
                        if (h <= 0f || h >= 1f) continue;
                        lift = 0.55f * Mathf.Sin(Mathf.PI * h);
                        pitch = -9f * Mathf.Sin(Mathf.PI * h); // nose up in the air
                    }
                    Beats(t, new[] { 0.8f, 1.65f }, b => { _fx.Dust(_at + Vector3.up * 0.1f, 10); _cam?.Shake(0.12f); GameAudio.Play("wall_hit", 0.5f, 1.2f); });
                    windup = lift > 0f ? 0.6f : 0f;
                    spin = running ? 1f : 0f;
                    break;
                }
                case "rearup":
                {
                    float up = Smooth(Window(t, 0.1f, 0.6f)) * (1f - Smooth(Window(t, 1.5f, 1.62f)));
                    pitch = -28f * up + 4f * Mathf.Sin(Mathf.PI * Window(t, 1.62f, 1.95f));
                    if (up > 0.9f) pitch += Mathf.Sin(t * 55f) * 1.5f; // the engine shaking it
                    lift = 0.18f * up;
                    windup = up;
                    spin = running ? up : 0f;
                    Beats(t, new[] { 1.62f }, b =>
                    {
                        var nose = _at + Quaternion.Euler(0f, _heading, 0f) * Vector3.forward * (_view.Front * 0.8f);
                        _fx.Dust(nose + Vector3.up * 0.1f, 16);
                        _fx.Flare(nose + Vector3.up * 0.3f, 1.4f, new Color(1f, 0.8f, 0.3f));
                        _cam?.Shake(0.2f);
                        _cam?.Kick(0.4f);
                        GameAudio.Play("hit_heavy", 0.6f, 0.8f);
                    });
                    break;
                }
                default: // salute: three flourishes of the base weapon
                {
                    var beats = new[] { 0.55f, 1.25f, 1.95f };
                    if (running) spin = 1f;
                    foreach (float b in beats)
                    {
                        float before = b - t, after = t - b;
                        if (before >= 0f && before < 0.35f) windup = Mathf.Max(windup, Smooth(1f - before / 0.35f));
                        if (after >= 0f && after < 0.3f) strike = Mathf.Max(strike, 1f - after / 0.3f);
                    }
                    lift = 0.06f * strike;
                    Beats(t, beats, b =>
                    {
                        var tip = _view.WeaponTip(-1);
                        _fx.Sparks(tip, 10);
                        _fx.Flare(tip, 1f, new Color(1f, 0.85f, 0.4f));
                        if (_weapon != null) GameAudio.Play(WeaponFeel.Of(_weapon.Type).Hit, 0.4f, 1.1f);
                    });
                    break;
                }
            }
            _view.Stage(_at, _heading + yaw, lift, new Vector3(pitch, 0f, roll));
            _view.Pose(windup, strike, spin);
            if (_cam != null) Film();
        }

        /// <summary>Runs <paramref name="act"/> once as the pose passes each beat.</summary>
        void Beats(float t, float[] beats, System.Action<int> act)
        {
            while (_beat < beats.Length && t >= beats[_beat]) act(_beat++);
        }

        /// <summary>The robot from the front three-quarter, slowly circling; once the results are up, high and to the left
        /// so it shows above the panel and beside the banner.</summary>
        void Film()
        {
            float aside = Smooth(Mathf.Clamp01(_after / 0.8f));
            float yaw = _heading + 180f + 35f * _side + 6f * _t * _side;
            var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            var focus = _at + Vector3.up * 0.55f + (right * 3f + Vector3.down * 1.8f) * aside;
            _cam.Cinematic(focus, yaw, 16f + 4f * aside, 5.5f + _view.Radius + 2.5f * aside);
        }
    }
}
