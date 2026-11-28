using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    public sealed class MatchSetup
    {
        public string PlayerRobot = "brawler_bolt";
        public int PlayerLevel;
        /// <summary>Starting condition 0..1 (competitive matches start at the robot's lasting condition).</summary>
        public float PlayerCondition = 1f;
        public float OpponentCondition = 1f;
        /// <summary>The player's paint job (trim and finish) for their robot.</summary>
        public IronClash.Core.Progression.Customisation PlayerPaintJob;
        /// <summary>Add-on ids (weapons or shields), up to 2. The base weapon comes with the robot.</summary>
        public List<string> PlayerAddOns = new List<string> { "chainsaw_t0", "shield_front_t0" };
        public string OpponentRobot = "jugg_anvil";
        public List<string> OpponentAddOns = new List<string>();
        public ArenaDef Arena = Arenas.ScrapYard;
        public BotDifficulty Difficulty = BotDifficulty.Normal;

        public static RobotLoadout Loadout(string robotId, IEnumerable<string> addOnIds) =>
            RobotLoadout.For(GameData.Robot(robotId), addOnIds.Select(GameData.AddOnById).ToArray());

        /// <summary>Two random add-ons the robot can carry (for AI opponents).</summary>
        public static List<string> RandomAddOns(RobotDef robot, Func<int, int> next)
        {
            var options = GameData.AllAddOns().Where(robot.CanMount).Select(a => a.Id).ToList();
            var picked = new List<string>();
            while (picked.Count < RobotDef.AddOnSlots && options.Count > 0)
            {
                int i = next(options.Count);
                picked.Add(options[i]);
                options.RemoveAt(i);
            }
            return picked;
        }
    }

    /// <summary>
    /// Runs a local match against the AI using the shared simulation at a fixed 50 Hz, and renders it
    /// interpolated at the screen's frame rate. Online matches will reuse this with the server's
    /// snapshots replacing the local bot.
    /// </summary>
    public sealed class PracticeSession : MonoBehaviour
    {
        public MatchState State { get; private set; }
        public MatchSetup Setup { get; private set; }
        public PlayerInput Input { get; } = new PlayerInput();
        public float MatchDuration { get; private set; }
        /// <summary>When set, an AI drives the player's robot (autoplay checks and soak tests).</summary>
        public BotBrain Autopilot;
        /// <summary>Practice can pause (the pause menu); online matches never do.</summary>
        public bool Paused;
        /// <summary>Every simulation event, for the HUD's call-outs (rear hits, shield breaks).</summary>
        public event Action<SimEvent> OnEvent;

        // Corner colours from the owner's concept art: player = red corner (left of the HUD), opponent = blue corner.
        public static readonly Color PlayerPaint = new Color(0.9f, 0.12f, 0.08f);
        public static readonly Color OpponentPaint = new Color(0.12f, 0.43f, 1.0f);

        Fx _fx;
        CameraRig _cam;
        ArenaView _arena;
        RobotView[] _views;
        BotBrain _bot;
        readonly Vec2[] _prevPos = new Vec2[2];
        readonly float[] _prevHeading = new float[2];
        float _accumulator;
        float _hitStop;
        Transform _matchRoot;
        UI.DamageNumbers _numbers;

        public void Init(Fx fx, CameraRig cam)
        {
            _fx = fx;
            _cam = cam;
            _numbers = UI.DamageNumbers.Create(transform, cam.Cam);
        }

        /// <summary>
        /// Hit-stop: the picture holds for a few hundredths of a second on heavy hits so they land with weight.
        /// The simulation catches up straight after (presentation only; the server's clock never stops).
        /// </summary>
        void HitStop(float seconds) => _hitStop = Mathf.Max(_hitStop, seconds);

        static bool Heavy(WeaponType w) => w == WeaponType.SledgeHammer || w == WeaponType.Rammer || w == WeaponType.Wedge ||
                                           w == WeaponType.LifterForks || w == WeaponType.SpikeLance;

        public void Begin(MatchSetup setup)
        {
            End();
            Autopilot = null;
            Setup = setup;
            _matchRoot = new GameObject("Match").transform;
            var a = MatchSetup.Loadout(setup.PlayerRobot, setup.PlayerAddOns);
            a.RobotLevel = setup.PlayerLevel;
            a.Condition = setup.PlayerCondition;
            a.PrimaryLevel = setup.PlayerLevel; // the base weapon levels with its robot
            var b = MatchSetup.Loadout(setup.OpponentRobot, setup.OpponentAddOns);
            b.Condition = setup.OpponentCondition;
            uint seed = (uint)UnityEngine.Random.Range(1, int.MaxValue);
            State = Simulation.CreateMatch(setup.Arena, a, b, seed);
            _bot = new BotBrain(1, setup.Difficulty, seed);
            _arena = ArenaView.Create(setup.Arena, _fx, _matchRoot);
            _views = new[]
            {
                RobotView.Create(State.Robots[0], PlayerPaint, _fx, _matchRoot, setup.PlayerPaintJob),
                RobotView.Create(State.Robots[1], OpponentPaint, _fx, _matchRoot),
            };
            for (int i = 0; i < 2; i++) { _prevPos[i] = State.Robots[i].Pos; _prevHeading[i] = State.Robots[i].Heading; }
            _accumulator = 0f;
            _hitStop = 0f;
            _numbers.Clear();
            MatchDuration = 0f;
            _cam.Snap();
        }

        public void End()
        {
            if (_matchRoot != null) Destroy(_matchRoot.gameObject);
            _matchRoot = null;
            State = null;
        }

        void Update()
        {
            if (State == null) return;
            if (Paused) return;
            Input.Update();

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (_hitStop > 0f) { _hitStop -= dt; dt = 0f; } // hold the frame
            _accumulator += dt;
            while (_accumulator >= SimConstants.Dt)
            {
                _accumulator -= SimConstants.Dt;
                for (int i = 0; i < 2; i++) { _prevPos[i] = State.Robots[i].Pos; _prevHeading[i] = State.Robots[i].Heading; }
                if (State.IsOver) break;
                var mine = Autopilot != null ? Autopilot.Think(State) : Input.ToCmd(State.Phase == MatchPhase.FinalBlow);
                var theirs = _bot.Think(State);
                Simulation.Step(State, mine, theirs);
                if (State.Phase == MatchPhase.Fighting) MatchDuration += SimConstants.Dt;
                HandleEvents();
            }

            LoopSounds();
            float alpha = _accumulator / SimConstants.Dt;
            for (int i = 0; i < 2; i++) _views[i].Render(_prevPos[i], _prevHeading[i], alpha);
            _arena.Tick(State.FightTime, State.Phase == MatchPhase.Fighting);
            _cam.Frame(_views[0].transform.position, _views[1].transform.position);
        }

        void HandleEvents()
        {
            foreach (var e in State.Events)
            {
                OnEvent?.Invoke(e);
                Sound(e);
                if (e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit)
                    _numbers.OnEvent(e, Greybox.World(State.Robots[e.Other].Pos, 0.6f));
                var pos = Greybox.World(e.Position, 0.6f);
                switch (e.Type)
                {
                    case SimEventType.WeaponHit:
                        if (e.Weapon == WeaponType.ElectricShocker || e.Weapon == WeaponType.ShockClaws) _fx.Electric(pos, 30);
                        else _fx.Sparks(pos, e.Weapon == WeaponType.SledgeHammer || e.Weapon == WeaponType.Rammer ? 40 : 20);
                        if (e.Absorbed > 0f) _fx.Electric(pos, 10); // blue flash: the shield took it
                        if (e.Zone == HitZone.Rear) { _fx.Sparks(pos, 30); _cam.Shake(0.15f); } // weak spot
                        if (e.Weapon == WeaponType.SledgeHammer) _cam.Shake(0.25f);
                        _views[e.Other].Flash(e.Absorbed > e.Amount ? 0.5f : 1f);
                        if (Heavy(e.Weapon) || e.Amount >= 80f) HitStop(e.Zone == HitZone.Rear ? 0.09f : 0.06f);
                        Haptics(e.Robot == 0 || e.Other == 0);
                        break;
                    case SimEventType.ShieldBroken:
                        _fx.Explosion(pos);
                        _cam.Shake(0.2f);
                        HitStop(0.08f);
                        break;
                    case SimEventType.ContinuousHit:
                        if (e.Weapon == WeaponType.Flamethrower) _fx.Fire(pos, Vector3.up * 2f, 2);
                        else _fx.Sparks(pos, e.Zone == HitZone.Rear ? 12 : 6);
                        break;
                    case SimEventType.Collision:
                        _fx.Sparks(pos, Mathf.Clamp((int)(e.Amount * 4), 4, 30));
                        if (e.Amount > 4f) _cam.Shake(0.15f);
                        break;
                    case SimEventType.HazardHit:
                        if (e.Hazard == HazardType.FlameVent) _fx.Fire(pos, Vector3.up * 3f, 4);
                        else _fx.Sparks(pos, 8);
                        break;
                    case SimEventType.Stunned:
                        _fx.Electric(pos, 40);
                        break;
                    case SimEventType.Boost:
                        _fx.Dust(Greybox.World(e.Position, 0.1f), 10);
                        break;
                    case SimEventType.Disabled:
                        _fx.Explosion(pos);
                        _cam.Shake(0.35f);
                        HitStop(0.14f);
                        break;
                    case SimEventType.FinalBlowResult:
                        _views[e.Robot].PlayFinisher();
                        var loser = State.Robots[1 - e.Robot];
                        var hitPos = Greybox.World(loser.Pos, 0.6f);
                        _fx.Explosion(hitPos);
                        if ((int)e.Amount >= 4) _fx.Electric(hitPos, 60); // Perfect gets the extra flourish
                        _cam.Shake(0.35f);
                        break;
                }
            }
        }

        float _sparkSound;
        // The crowd: excitement rises with the action and settles back; gasps are spaced out so they stay special
        float _excitement, _gaspCooldown;
        readonly bool[] _onWall = new bool[2];
        readonly float[] _lastSpeed = new float[2];

        void Gasp()
        {
            _excitement = Mathf.Min(1f, _excitement + 0.5f);
            if (_gaspCooldown > 0f) return;
            _gaspCooldown = 3f;
            GameAudio.Play("crowd_ooh", 0.55f);
        }

        /// <summary>One-shot sounds for simulation events, panned to where they happen.</summary>
        void Sound(SimEvent e)
        {
            float pan = GameAudio.PanOf(Greybox.World(e.Position), _cam.Cam);
            switch (e.Type)
            {
                case SimEventType.WeaponSwing:
                    GameAudio.Play("swing", 0.5f, Heavy(e.Weapon) ? 0.8f : 1.1f, pan);
                    break;
                case SimEventType.WeaponHit:
                    if (e.Weapon == WeaponType.ElectricShocker || e.Weapon == WeaponType.ShockClaws) GameAudio.Play("zap", 0.8f, 1f, pan);
                    if (e.Absorbed > e.Amount) GameAudio.Play("shield_clang", 0.9f, 1f, pan);
                    else if (e.Zone == HitZone.Rear) GameAudio.Play("rear_hit", 1f, 1f, pan);
                    else GameAudio.Play(Heavy(e.Weapon) || e.Amount >= 80f ? "hit_heavy" : "hit_light", 0.9f, 1f, pan);
                    _excitement = Mathf.Min(1f, _excitement + Mathf.Clamp01(e.Amount / 300f));
                    if (e.Amount >= 150f) Gasp();
                    break;
                case SimEventType.ContinuousHit:
                    _sparkSound -= 0.1f;
                    if (_sparkSound <= 0f && e.Weapon != WeaponType.Flamethrower)
                    {
                        _sparkSound = 0.25f;
                        GameAudio.Play(e.Absorbed > e.Amount ? "shield_clang" : "sparks", 0.45f, 1f, pan);
                    }
                    break;
                case SimEventType.Collision:
                    if (e.Amount > 2.5f) GameAudio.Play("hit_light", Mathf.Clamp01(e.Amount / 8f), 0.8f, pan);
                    break;
                case SimEventType.HazardHit:
                    if (e.Hazard != HazardType.FlameVent) GameAudio.Play(e.Hazard == HazardType.ElectricZone ? "zap" : "hazard_spikes", 0.6f, 1f, pan);
                    break;
                case SimEventType.Stunned:
                    GameAudio.Play("zap", 0.7f, 0.8f, pan);
                    break;
                case SimEventType.Boost:
                    GameAudio.Play("boost", 0.7f, 1f, pan);
                    break;
                case SimEventType.ShieldBroken:
                    GameAudio.Play("shield_break", 1f, 1f, pan);
                    GameAudio.Duck(0.8f, 0.5f);
                    Gasp();
                    break;
                case SimEventType.Disabled:
                    GameAudio.Play("explosion", 1f, 1f, pan);
                    GameAudio.Play("crowd_cheer", 0.75f);
                    _excitement = 1f;
                    break;
                case SimEventType.FinalBlowStart:
                    GameAudio.Play("final_blow_start", 0.9f);
                    GameAudio.Duck(3.5f, 0.25f);
                    break;
                case SimEventType.FinalBlowResult:
                    GameAudio.Play("finisher_slam", 1f);
                    GameAudio.Play("explosion", 0.7f, 0.8f);
                    GameAudio.Play("crowd_cheer", 0.8f);
                    _excitement = 1f;
                    break;
                case SimEventType.MatchEnd:
                    GameAudio.Play(State.Reason == WinReason.Draw ? "defeat" : (State.Winner == 0 ? "victory" : "defeat"), 0.8f);
                    GameAudio.Duck(2.5f, 0.35f);
                    break;
            }
        }

        /// <summary>Saws and flames run while firing; each robot's engine rises in pitch with its speed.</summary>
        void LoopSounds()
        {
            // The crowd murmurs all match long and swells with the action
            _excitement = Mathf.MoveTowards(_excitement, 0f, Time.deltaTime * 0.12f);
            _gaspCooldown -= Time.deltaTime;
            GameAudio.Loop("crowd", "crowd_loop", 0.22f + 0.28f * _excitement, 1f + 0.04f * _excitement);
            if (State.IsOver) return;
            float wall = State.Arena.HalfSize;
            for (int i = 0; i < 2; i++)
            {
                var r = State.Robots[i];
                var at = Greybox.World(r.Pos);
                float pan = GameAudio.PanOf(at, _cam.Cam);

                // Slamming into the arena wall: the panel booms and the frame rattles (the simulation just stops the robot)
                float limit = wall - r.Radius - 0.02f;
                bool touching = Mathf.Abs(r.Pos.X) >= limit || Mathf.Abs(r.Pos.Y) >= limit;
                if (touching && !_onWall[i] && _lastSpeed[i] > 2.5f)
                    GameAudio.Play("wall_hit", Mathf.Clamp01(_lastSpeed[i] / 9f), 1f, pan);
                _onWall[i] = touching;
                _lastSpeed[i] = (r.Vel + r.Knock).Length;
                float player = i == 0 ? 1f : 0.7f;
                bool saw = false, flame = false;
                void Check(WeaponSim w)
                {
                    if (w == null || !w.Firing) return;
                    if (w.Def.Type == WeaponType.Flamethrower) flame = true;
                    else if (w.Def.Mode == DamageMode.Continuous) saw = true;
                }
                Check(r.Primary);
                foreach (var w in r.AddOnWeapons) Check(w);
                if (saw) GameAudio.Loop("saw" + i, "saw_loop", 0.35f * player, i == 0 ? 1f : 0.92f, pan);
                if (flame) GameAudio.Loop("flame" + i, "flame_loop", 0.45f * player, 1f, pan);
                if (!r.Disabled)
                {
                    float speed = (r.Vel + r.Knock).Length / Mathf.Max(1f, r.Stats.Speed);
                    GameAudio.Loop("engine" + i, "engine_loop", (0.12f + 0.12f * speed) * player, 0.7f + 0.7f * Mathf.Clamp01(speed), pan);
                }
            }
        }

        static void Haptics(bool involvesPlayer)
        {
#if UNITY_ANDROID || UNITY_IOS
            if (involvesPlayer && GameSettings.Haptics) Handheld.Vibrate();
#endif
        }
    }
}
