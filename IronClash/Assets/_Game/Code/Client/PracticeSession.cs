using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Net;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    public sealed class MatchSetup
    {
        public string PlayerRobot = "brawler_bolt";
        public int PlayerLevel, OpponentLevel;
        /// <summary>Starting condition 0..1 (competitive matches start at the robot's lasting condition).</summary>
        public float PlayerCondition = 1f;
        public float OpponentCondition = 1f;
        /// <summary>The paint jobs. Null = the factory look.</summary>
        public IronClash.Core.Progression.Customisation PlayerPaintJob, OpponentPaintJob;
        /// <summary>Add-on ids (weapons or shields), up to 2. The base weapon comes with the robot.</summary>
        public List<string> PlayerAddOns = new List<string> { "chainsaw_t0", "shield_front_t0" };
        public string OpponentRobot = "jugg_anvil";
        public List<string> OpponentAddOns = new List<string>();
        /// <summary>The parts in the player's robot (PartSlot order) with their wear; null: stock parts, unworn.</summary>
        public PartFit[] PlayerParts;
        public ArenaDef Arena = Arenas.ScrapYard;
        public BotDifficulty Difficulty = BotDifficulty.Normal;
        /// <summary>The opponent is a training dummy: it stands still, and the match has no timer and no knockouts.</summary>
        public bool Training;
        /// <summary>The named rival driving the opponent (Quick Match against a bot), or null; and whether it came back for a rematch.</summary>
        public string RivalId;
        public bool Rematch;
        public IronClash.Core.Matchmaking.RivalDef Rival => RivalId == null ? null : IronClash.Core.Matchmaking.Rivals.Get(RivalId);
        /// <summary>Today's daily challenge, when this match is one: its rule is applied to the fight.</summary>
        public IronClash.Core.Matchmaking.Challenge Challenge;
        /// <summary>A test drive of a robot from the shop: played as Practice, and nothing is recorded or paid.</summary>
        public bool TestDrive;
        /// <summary>Scrap Rumble: everyone else in the fight, in the order they come in (the first starts with the player, the
        /// rest drop in). Null for a duel. The Opponent fields then describe the first of them.</summary>
        public List<RumbleEntrant> Rumblers;
        public bool Rumble => Rumblers != null;

        /// <summary>A bot in a rumble: its robot, add-ons, level, paint, skill and the named rival driving it.</summary>
        public sealed class RumbleEntrant
        {
            public string Robot;
            public List<string> AddOns = new List<string>();
            public int Level;
            public float Condition = 1f;
            public IronClash.Core.Progression.Customisation Paint;
            public string RivalId;
            public BotDifficulty Difficulty = BotDifficulty.Normal;
            public IronClash.Core.Matchmaking.RivalDef Rival => RivalId == null ? null : IronClash.Core.Matchmaking.Rivals.Get(RivalId);
        }

        /// <summary>The paint job of the robot in a slot (0 the player), or null for the factory look.</summary>
        public IronClash.Core.Progression.Customisation PaintOf(int slot) =>
            slot == 0 ? PlayerPaintJob : Rumblers != null ? (slot - 1 < Rumblers.Count ? Rumblers[slot - 1].Paint : null) : OpponentPaintJob;

        /// <summary>The named rival driving a slot (null for the player, an unnamed bot or the dummy).</summary>
        public IronClash.Core.Matchmaking.RivalDef RivalOf(int slot) =>
            slot == 0 ? null : Rumblers != null ? (slot - 1 < Rumblers.Count ? Rumblers[slot - 1].Rival : null) : Rival;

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
    /// Runs a match at a fixed 50 Hz and renders it interpolated at the screen's frame rate: against the AI with the shared
    /// simulation, or online, where State is the network client's view (this player is always robot 0).
    /// </summary>
    public sealed class PracticeSession : MonoBehaviour
    {
        public MatchState State { get; private set; }
        public MatchSetup Setup { get; private set; }
        public PlayerInput Input { get; } = new PlayerInput();
        public float MatchDuration { get; private set; }
        /// <summary>When set, an AI drives the player's robot (autoplay checks and soak tests).</summary>
        public BotBrain Autopilot;
        /// <summary>The network client while this is an online match.</summary>
        public NetMatchClient Online { get; private set; }
        IPacketLink _link;
        float _reopenIn;
        /// <summary>No word from the server for over a second.</summary>
        public bool Dropped => Online != null && State != null && !State.IsOver && Online.Silence > SimConstants.TickRate;
        /// <summary>For trying a dropout: cuts the connection (only with -netcut).</summary>
        public bool CutLink { set { if (_link is ConditionedLink c) c.Cut = value; } }

        /// <summary>The pause menu is open: a match against the AI stops; online it runs on and the robot stands still.</summary>
        public bool Paused;
        /// <summary>Every simulation event, for the HUD's call-outs (rear hits, shield breaks).</summary>
        public event Action<SimEvent> OnEvent;

        // Corner colours from the owner's concept art: player = red corner (left of the HUD), opponent = blue corner.
        public static readonly Color PlayerPaint = new Color(0.9f, 0.12f, 0.08f);
        public static readonly Color OpponentPaint = new Color(0.12f, 0.43f, 1.0f);
        /// <summary>A rumble's other robots: blue first, then colours that stay apart from the player's red.</summary>
        public static readonly Color[] RumblePaints =
        {
            OpponentPaint, new Color(1f, 0.78f, 0.1f), new Color(0.2f, 0.85f, 0.45f), new Color(0.72f, 0.35f, 1f),
            new Color(0.15f, 0.9f, 0.95f), new Color(1f, 0.5f, 0.85f), new Color(0.85f, 0.85f, 0.85f),
        };

        /// <summary>The corner colour of a slot: red for the player, then blue, then the rumble's colours.</summary>
        public static Color CornerOf(int slot) => slot == 0 ? PlayerPaint : RumblePaints[(slot - 1) % RumblePaints.Length];

        Fx _fx;
        CameraRig _cam;
        ArenaView _arena;
        RobotView[] _views;
        /// <summary>A bot for every seat but the player's (index = slot; [0] is unused).</summary>
        BotBrain[] _bots;
        InputCmd[] _inputs;
        Vec2[] _prevPos = new Vec2[2];
        float[] _prevHeading = new float[2];
        /// <summary>Rumble: seconds into each robot's drop-in, and since its knockout (a wreck sinks away, a robot in a pit
        /// falls); below zero when none is under way.</summary>
        float[] _drop = new float[2], _gone = new float[2];
        /// <summary>Rumble: how long since the player was knocked out (the rest is then fought to the end at once).</summary>
        float _playerOut = -1f;
        /// <summary>The robot the camera and the HUD's right-hand frame follow: the player's nearest opponent.</summary>
        public int Focus { get; private set; } = 1;
        float _accumulator;
        float _hitStop;
        Transform _matchRoot;
        bool _endSound;
        /// <summary>The Final Blow finishing move, from the moment it is rated.</summary>
        public Finisher Finisher { get; private set; }
        /// <summary>The slow-motion standoff behind the Final Blow timing bar.</summary>
        Showdown _showdown;
        /// <summary>How far the cinematic look (letterbox, darker arena) has come in, 0..1.</summary>
        public float Cinema { get; private set; }
        /// <summary>A full-screen flash of colour that fades out (the finishing hit, the knockout).</summary>
        public Color ScreenFlash { get; private set; }
        /// <summary>The last weapon each robot landed a hit with: the knockout's weapon does the finishing move.</summary>
        WeaponType?[] _lastWeapon = new WeaponType?[2];
        float[] _lastGrind = new float[2];
        UI.DamageNumbers _numbers;
        UI.NameTags _tags;

        public void Init(Fx fx, CameraRig cam)
        {
            _fx = fx;
            _cam = cam;
            _numbers = UI.DamageNumbers.Create(transform, cam.Cam);
            _tags = UI.NameTags.Create(transform, cam.Cam);
        }

        /// <summary>
        /// Hit-stop: the picture holds for a few hundredths of a second on heavy hits so they land with weight.
        /// The simulation catches up straight after (presentation only; the server's clock never stops).
        /// </summary>
        void HitStop(float seconds) => _hitStop = Mathf.Max(_hitStop, seconds);

        /// <summary>The weapon that scored the knockout, and its add-on slot (-1 = the base weapon).</summary>
        (WeaponType weapon, int addOn) KnockoutWeapon(int robot)
        {
            var r = State.Robots[robot];
            var w = _lastWeapon[robot] ?? r.Def.BaseWeapon;
            if (AutoPlay.FinishWeapon != null && System.Enum.TryParse(AutoPlay.FinishWeapon, true, out WeaponType forced)) w = forced;
            if (r.Primary != null && r.Primary.Def.Type == w) return (w, -1);
            for (int i = 0; i < r.AddOnWeapons.Length; i++)
                if (r.AddOnWeapons[i].Def.Type == w) return (w, i);
            return AutoPlay.FinishWeapon != null ? (w, -1) : (r.Def.BaseWeapon, -1);
        }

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
            a.Parts = setup.PlayerParts;
            uint seed = (uint)UnityEngine.Random.Range(1, int.MaxValue);
            if (setup.Rumble)
            {
                // Scrap Rumble: the player first, then the bots in the order they come in, each driven by its rival
                var all = new List<RobotLoadout> { a };
                foreach (var e in setup.Rumblers)
                {
                    var l = MatchSetup.Loadout(e.Robot, e.AddOns);
                    l.RobotLevel = l.PrimaryLevel = e.Level;
                    l.Condition = e.Condition;
                    all.Add(l);
                }
                State = IronClash.Core.Combat.Rumble.Create(setup.Arena, all, seed);
                _bots = new BotBrain[all.Count];
                for (int i = 1; i < all.Count; i++)
                    _bots[i] = new BotBrain(i, setup.Rumblers[i - 1].Difficulty, seed + (uint)i * 977u) { Style = setup.Rumblers[i - 1].Rival?.Style ?? BotStyle.Balanced };
            }
            else
            {
                var b = MatchSetup.Loadout(setup.OpponentRobot, setup.OpponentAddOns);
                b.RobotLevel = b.PrimaryLevel = setup.OpponentLevel;
                b.Condition = setup.OpponentCondition;
                State = Simulation.CreateMatch(setup.Arena, a, b, seed);
                State.Training = setup.Training;
                if (setup.Challenge != null) IronClash.Core.Matchmaking.DailyChallenge.Apply(State, setup.Challenge.Rule);
                _bots = new[] { null, new BotBrain(1, setup.Difficulty, seed) { Style = setup.Rival?.Style ?? BotStyle.Balanced } };
            }
            Show(setup);
        }

        /// <summary>Plays on a server: the client has been welcomed and has its first snapshot.</summary>
        public void BeginOnline(MatchSetup setup, NetMatchClient client, IPacketLink link)
        {
            End();
            Autopilot = null;
            Setup = setup;
            Online = client;
            _link = link;
            _matchRoot = new GameObject("Match").transform;
            State = client.View;
            Show(setup);
        }

        void Show(MatchSetup setup)
        {
            GameSettings.InFight = true;
            _arena = ArenaView.Create(setup.Arena, _fx, _matchRoot);
            int n = State.Robots.Length;
            _views = new RobotView[n];
            _prevPos = new Vec2[n];
            _prevHeading = new float[n];
            _repairs = new int[n];
            _lastWeapon = new WeaponType?[n];
            _lastGrind = new float[n];
            _onWall = new bool[n];
            _lastSpeed = new float[n];
            _drop = new float[n];
            _gone = new float[n];
            _inputs = new InputCmd[n];
            for (int i = 0; i < n; i++)
            {
                var r = State.Robots[i];
                _views[i] = RobotView.Create(r, CornerOf(i), _fx, _matchRoot, setup.PaintOf(i));
                _views[i].ArenaHalf = setup.Arena.HalfSize;
                GroundShadow.Add(_views[i]);
                _views[i].gameObject.SetActive(r.Entered); // a rumble robot waiting to drop in is not there yet
                _prevPos[i] = r.Pos;
                _prevHeading[i] = r.Heading;
                _lastGrind[i] = _drop[i] = _gone[i] = -1f;
            }
            _views[0].Opponent = _views[1];
            _views[1].Opponent = _views[0];
            Focus = 1;
            _playerOut = -1f;
            Finisher = null;
            Victory = null;
            _showdown = null;
            Normal();
            _endSound = false;
            _cam.Closeup = false;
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
            _tags.Tick(null, null, null, 0);
            GameSettings.InFight = false;
            Finisher = null;
            Victory = null;
            _showdown = null;
            Normal();
            _cam.Closeup = false;
            if (Online != null)
            {
                for (int i = 0; i < 3; i++) _link.Send(Online.Goodbye()); // it may get lost: the server also notices silence
                (_link as IDisposable)?.Dispose();
                Online = null;
                _link = null;
            }
        }

        /// <summary>Back to normal speed, sound and look (slow motion and the cinematic look are only for the Final Blow).</summary>
        void Normal()
        {
            Time.timeScale = 1f;
            GameAudio.SlowMo = 1f;
            Cinema = 0f;
            ScreenFlash = Color.clear;
        }

        void OnDisable() => Normal();

        /// <summary>
        /// The Final Blow's film: slow motion (the simulation itself runs on real time, so the timing bar and an online
        /// match keep the true clock), slowed and deepened sound, the letterbox and the darker arena, the flash on impact.
        /// </summary>
        void UpdateCinema(float realDt)
        {
            float scale = Finisher != null ? Finisher.TimeScale : _showdown != null ? Showdown.Slow : 1f;
            Time.timeScale = scale;
            GameAudio.SlowMo = Mathf.Lerp(0.6f, 1f, scale);
            bool film = _showdown != null || (Finisher != null && Finisher.NameKey != null && !Finisher.Settled);
            Cinema = Mathf.MoveTowards(Cinema, film ? 1f : 0f, realDt * (film ? 2.5f : 1.2f));
            _arena.Dim(Cinema);
            var f = ScreenFlash;
            f.a = Mathf.MoveTowards(f.a, 0f, realDt * 2.2f);
            ScreenFlash = f;
        }

        /// <summary>Back from another app: the old connection may be dead, do not wait to find out.</summary>
        void OnApplicationPause(bool away)
        {
            if (!away && Online != null && State != null && !State.IsOver) _link.Reopen();
        }

        void Update()
        {
            if (State == null) return;
            if (Paused && Online == null) return;
            if (Online != null)
            {
                byte[] packet;
                while ((packet = _link.Receive()) != null) Online.Receive(packet);
                // A phone that changed networks must ask from its new address; the server keeps the seat for the token
                _reopenIn -= Time.unscaledDeltaTime;
                if (Dropped && _reopenIn <= 0f)
                {
                    _reopenIn = 1f;
                    _link.Reopen();
                }
            }
            Input.Update();

            // The simulation keeps real time: slow motion (Time.timeScale) is for the picture only
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float realDt = dt;
            bool hold = false;
            if (_hitStop > 0f)
            {
                _hitStop -= dt;
                if (Online == null) dt = 0f; // hold the frame
                else hold = true;            // online only the picture holds: the clock must keep time with the server
            }
            _accumulator += dt;
            while (_accumulator >= SimConstants.Dt)
            {
                _accumulator -= SimConstants.Dt;
                for (int i = 0; i < _prevPos.Length; i++) { _prevPos[i] = State.Robots[i].Pos; _prevHeading[i] = State.Robots[i].Heading; }
                if (Online != null)
                {
                    // Ticks on after the end too, so the last events arrive
                    var cmd = Paused || State.IsOver ? InputCmd.Idle
                        : Autopilot != null ? Autopilot.Think(State) : PlayerCommand();
                    Online.Tick(cmd);
                    _link.Send(Online.Outgoing());
                    if (State.Phase == MatchPhase.Fighting) MatchDuration += SimConstants.Dt;
                    HandleEvents();
                    continue;
                }
                if (State.IsOver) break;
                _inputs[0] = Autopilot != null ? Autopilot.Think(State) : PlayerCommand();
                for (int i = 1; i < _inputs.Length; i++) _inputs[i] = State.Training ? InputCmd.Idle : _bots[i].Think(State);
                Simulation.Step(State, _inputs);
                if (State.Phase == MatchPhase.Fighting && !State.Robots[0].Out) MatchDuration += SimConstants.Dt;
                HandleEvents();
                if (State.Training) ShowRepairs();
            }
            if (Online == null) RumbleAftermath(realDt);

            LoopSounds();
            UpdateCinema(realDt);
            if (hold) return;
            float alpha = _accumulator / SimConstants.Dt;
            float gameDt = Mathf.Min(Time.deltaTime, 0.1f);
            if (Finisher != null)
            {
                Finisher.Tick(gameDt, realDt);
                if (_endSound && Finisher.Landed) { _endSound = false; EndSound(); }
            }
            else _showdown?.Tick(gameDt, realDt);
            if (Victory != null)
            {
                // After the finishing move, so the pose has the robot and the camera; a tap skips it
                var tap = UnityEngine.InputSystem.Pointer.current;
                var keys = UnityEngine.InputSystem.Keyboard.current;
                if (!Victory.Done && ((tap != null && tap.press.wasPressedThisFrame) || (keys != null && (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame))))
                    Victory.Skip();
                Victory.Tick(realDt);
            }
            for (int i = 0; i < _views.Length; i++)
            {
                if (!_views[i].gameObject.activeSelf) continue;
                _views[i].Render(_prevPos[i], _prevHeading[i], alpha);
                if (State.Rumble != null) RumbleMotion(i, realDt);
            }
            _arena.Tick(State.FightTime, State.Phase == MatchPhase.Fighting);
            if (State.Rumble == null)
            {
                _cam.Frame(_views[0].transform.position, _views[1].transform.position);
                return;
            }
            RumbleScene();
            // The player and the nearest opponent; the Final Blow's pair; with the player out, the robot doing best
            int a = State.Robots[0].Out ? Leader() : 0;
            int b = (Finisher != null || _showdown != null) && State.Loser >= 0 ? State.Loser : FocusOf(a);
            if (a == 0 && b != 0) Focus = b;
            else if (a != 0) Focus = a; // the player is out: the HUD's frame follows the robot doing best
            if (State.Winner >= 0 && (Finisher != null || _showdown != null)) a = State.Winner;
            for (int i = 0; i < _views.Length; i++) _views[i].Opponent = _views[i == a ? b : FocusOf(i)];
            _cam.Frame(_views[a].transform.position, _views[b].transform.position);
            _tags.Tick(Paused ? null : State, _views, Setup, Focus);
        }

        // ---------------------------------------------------------------- Scrap Rumble

        /// <summary>The nearest robot still fighting to a slot (the slot itself when none is left).</summary>
        int FocusOf(int slot)
        {
            var foe = Simulation.NearestFoe(State, State.Robots[slot]);
            return foe != null ? foe.Slot : slot;
        }

        /// <summary>With the player out: the winner, or the robot still fighting with the most health, for the camera.</summary>
        int Leader()
        {
            if (State.Winner >= 0) return State.Winner;
            int best = 0;
            float hp = -1f;
            foreach (var r in State.Robots)
                if (r.InPlay && !r.Disabled && r.HealthFraction > hp) { hp = r.HealthFraction; best = r.Slot; }
            return best;
        }

        /// <summary>The arena's rumble pieces: the pits, their warning, and where the next robot will land.</summary>
        void RumbleScene()
        {
            var next = IronClash.Core.Combat.Rumble.NextIn(State);
            Vector3? spot = next != null && next.Spotted && State.Phase == MatchPhase.Fighting ? Greybox.World(next.Home) : (Vector3?)null;
            float soon = next != null ? Mathf.Clamp01(1f - (next.EnterAt - State.FightTime) / State.Rumble.SpawnNotice) : 0f;
            float warn = IronClash.Core.Combat.Rumble.PitWarning(State) ? IronClash.Core.Combat.Rumble.PitWidthAt(State.Rumble, State.FightTime + 4f) : 0f;
            _arena.Rumble(IronClash.Core.Combat.Rumble.PitWidth(State), warn, spot, soon);
        }

        /// <summary>A robot dropping in falls from above; a knocked-out one smokes and sinks away; one in a pit falls out of sight.</summary>
        void RumbleMotion(int i, float dt)
        {
            var t = _views[i].transform;
            if (_drop[i] >= 0f)
            {
                _drop[i] += dt;
                float u = Mathf.Clamp01(_drop[i] / DropSeconds);
                t.position += Vector3.up * (DropHeight * (1f - u * u));
                if (u >= 1f)
                {
                    _drop[i] = -1f;
                    var at = Greybox.World(State.Robots[i].Pos, 0.1f);
                    float pan = GameAudio.PanOf(at, _cam.Cam);
                    _fx.Dust(at, 26);
                    _fx.Shockwave(at, 3.2f, new Color(1f, 0.85f, 0.6f));
                    _fx.Sparks(at + Vector3.up * 0.3f, 14);
                    _cam.Shake(0.25f);
                    _cam.Kick(0.5f);
                    GameAudio.Play("wall_hit", 0.9f, 0.7f, pan);
                    GameAudio.Play("hit_heavy", 0.6f, 0.75f, pan);
                    Haptics.Pulse(0.3f);
                }
            }
            if (_gone[i] < 0f || i == State.Loser) return; // the Final Blow's loser stays for the finishing move
            _gone[i] += dt;
            var r = State.Robots[i];
            if (r.Fell)
            {
                // Over the edge: tip outward and drop into the dark
                float f = _gone[i];
                t.position += Vector3.down * (4.5f * f * f);
                var outward = Greybox.World(r.Pos).normalized;
                t.rotation = Quaternion.AngleAxis(Mathf.Min(70f, f * 120f), Vector3.Cross(Vector3.up, outward)) * t.rotation;
                if (f > 1.4f) _views[i].gameObject.SetActive(false);
            }
            else
            {
                // A wreck: smoke for a moment, then hauled down through the floor
                if (_gone[i] < 1.5f) { if (Time.frameCount % 6 == 0) _fx.Smoke(t.position + Vector3.up * 0.6f, 1); }
                else t.position += Vector3.down * ((_gone[i] - 1.5f) * 1.6f);
                if (_gone[i] > 2.6f) _views[i].gameObject.SetActive(false);
            }
        }

        const float DropSeconds = 0.55f, DropHeight = 9f;

        /// <summary>
        /// Rumble: once the player is out, the fight is watched for a moment, then played to its end at once (no effects), so
        /// the results come straight up with every place decided. The bots still strike their Final Blow.
        /// </summary>
        void RumbleAftermath(float dt)
        {
            if (State == null || State.Rumble == null || State.IsOver || !State.Robots[0].Out) return;
            if (_playerOut < 0f) _playerOut = 0f;
            _playerOut += dt;
            if (_playerOut < WatchAfterOut) return;
            for (int t = 0; t < SimConstants.TickRate * 600 && !State.IsOver; t++)
            {
                _inputs[0] = InputCmd.Idle;
                for (int i = 1; i < _inputs.Length; i++) _inputs[i] = _bots[i].Think(State);
                Simulation.Step(State, _inputs);
                foreach (var e in State.Events) OnEvent?.Invoke(e); // the HUD and the stats still hear about it
            }
            for (int i = 0; i < _views.Length; i++)
            {
                var r = State.Robots[i];
                _prevPos[i] = r.Pos;
                _prevHeading[i] = r.Heading;
                _views[i].gameObject.SetActive(r.Entered && !r.Out);
                _drop[i] = -1f;
            }
            Finisher = null;
            _showdown = null;
            _endSound = false;
            EndSound();
        }

        /// <summary>Seconds the fight is watched after the player is knocked out of a rumble.</summary>
        public const float WatchAfterOut = 3f;

        /// <summary>True while the player is out of a rumble that is still being fought.</summary>
        public bool PlayerOut => State != null && State.Rumble != null && State.Robots[0].Out && !State.IsOver;

        /// <summary>The winner's victory pose, once it has begun (it goes on behind the results).</summary>
        public VictoryPose Victory { get; private set; }

        /// <summary>
        /// The winner strikes its pose before the results (Ideas.md, victory poses): called when the results would come up.
        /// Starts the pose the first time, and is true while it plays. No pose for a draw, a match left early or training.
        /// </summary>
        public bool Celebrating()
        {
            var s = State;
            if (s == null || !s.IsOver || s.Training) return false;
            if (Victory == null)
            {
                if (s.Winner < 0 || s.Reason == WinReason.Forfeit || _views == null || _views[s.Winner] == null) return false;
                if (!_views[s.Winner].gameObject.activeSelf) return false;
                var paint = Setup?.PaintOf(s.Winner);
                Victory = new VictoryPose(_views[s.Winner], paint?.PoseId, s.Robots[s.Winner].Primary?.Def, _fx, _cam, s.Arena.HalfSize);
            }
            return !Victory.Done;
        }

        /// <summary>The robot's model on screen (0: the player's), or null between matches.</summary>
        public Transform View(int robot) => _views != null && _matchRoot != null && robot < _views.Length && _views[robot] != null ? _views[robot].transform : null;

        /// <summary>The player's command from the controls, with the aim help when it is switched on.</summary>
        InputCmd PlayerCommand()
        {
            var cmd = Input.ToCmd(State.Phase == MatchPhase.FinalBlow);
            return GameSettings.AimHelp ? AimHelp.Apply(cmd, State, 0) : cmd;
        }

        int[] _repairs = new int[2];

        /// <summary>Training: a repaired robot is drawn new again (lost side plates and broken shields are back).</summary>
        void ShowRepairs()
        {
            for (int i = 0; i < 2; i++)
            {
                var r = State.Robots[i];
                if (r.Repairs == _repairs[i]) continue;
                _repairs[i] = r.Repairs;
                Destroy(_views[i].gameObject);
                _views[i] = RobotView.Create(r, CornerOf(i), _fx, _matchRoot, Setup.PaintOf(i));
                GroundShadow.Add(_views[i]);
                _views[i].Opponent = _views[1 - i];
                _views[1 - i].Opponent = _views[i];
                _prevPos[i] = r.Pos;
                _prevHeading[i] = r.Heading;
                _fx.Dust(Greybox.World(r.Pos, 0.1f), 14);
            }
        }

        void HandleEvents()
        {
            foreach (var e in State.Events)
            {
                OnEvent?.Invoke(e);
                Sound(e);
                if (e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit)
                {
                    // In a rumble only the numbers the player deals or takes: the rest would bury the screen
                    if (State.Rumble == null || e.Robot == 0 || e.Other == 0) _numbers.OnEvent(e, Greybox.World(State.Robots[e.Other].Pos, 0.6f));
                    if (e.Amount > 0f) _lastWeapon[e.Robot] = e.Weapon;
                }
                var pos = Greybox.World(e.Position, 0.6f);
                switch (e.Type)
                {
                    case SimEventType.WeaponHit:
                    {
                        // Every weapon hits in its own way: its own sparks, flare, shockwave, steam or arcs (Fx.WeaponHit),
                        // its own weight in the camera shake, lens kick, hold on the hit and phone buzz (WeaponFeel)
                        var feel = WeaponFeel.Of(e.Weapon);
                        var dir = Greybox.World(State.Robots[e.Other].Pos) - Greybox.World(State.Robots[e.Robot].Pos);
                        float power = Mathf.Clamp01((e.Amount + e.Absorbed) / 140f);
                        bool rear = e.Zone == HitZone.Rear;
                        if (e.Absorbed > e.Amount) _fx.ShieldHit(pos, dir);
                        else
                        {
                            _fx.WeaponHit(e.Weapon, pos, dir, power, rear);
                            if (e.Absorbed > 0f) _fx.ShieldHit(pos, dir);
                        }
                        float k = 0.6f + 0.6f * power;
                        _cam.Shake(feel.Shake * k + (rear ? 0.1f : 0f));
                        _cam.Kick(feel.Kick * k + (rear ? 0.25f : 0f));
                        _views[e.Other].Flash(e.Absorbed > e.Amount ? 0.5f : 1f);
                        float stop = Mathf.Max(feel.HitStop * k, e.Amount >= 80f ? 0.06f : 0f) + (rear ? 0.03f : 0f);
                        if (stop > 0f) HitStop(stop);
                        if (e.Robot == 0 || e.Other == 0) Haptics.Pulse(feel.Buzz * (e.Amount + e.Absorbed) / (e.Other == 0 ? 100f : 150f));
                        break;
                    }
                    case SimEventType.ShieldBroken:
                        _fx.Explosion(pos);
                        _fx.Shards(pos, Vector3.up, 8);
                        _cam.Shake(0.2f);
                        _cam.Kick(0.6f);
                        HitStop(0.08f);
                        break;
                    case SimEventType.ContinuousHit:
                        // Saws, blades and flames bite many times a second: their effect is spaced out a little
                        if (State.FightTime - _lastGrind[e.Robot] < 0.05f) break;
                        _lastGrind[e.Robot] = State.FightTime;
                        if (e.Absorbed > e.Amount) _fx.Sparks(pos, 4);
                        else _fx.WeaponGrind(e.Weapon, pos, Greybox.World(State.Robots[e.Other].Pos) - Greybox.World(State.Robots[e.Robot].Pos), e.Zone == HitZone.Rear);
                        _cam.Shake(WeaponFeel.Of(e.Weapon).Shake);
                        break;
                    case SimEventType.Collision:
                        _fx.Sparks(pos, Mathf.Clamp((int)(e.Amount * 4), 4, 30));
                        if (e.Amount > 4f) { _cam.Shake(0.15f); _cam.Kick(0.3f); _fx.Flare(pos, 1.3f); _fx.Dust(new Vector3(pos.x, 0.1f, pos.z), 4); }
                        break;
                    case SimEventType.HazardHit:
                        if (e.Hazard == HazardType.FlameVent) { _fx.Fire(pos, Vector3.up * 3f, 4); _fx.Embers(pos, 2); }
                        else if (e.Hazard == HazardType.ElectricZone) _fx.Electric(pos, 24);
                        else { _fx.Sparks(pos, 14); _fx.Shards(pos, Vector3.up, 2); _fx.Dust(new Vector3(pos.x, 0.1f, pos.z), 4); }
                        break;
                    case SimEventType.Stunned:
                        _fx.Electric(pos, 40);
                        break;
                    case SimEventType.Malfunction:
                        MalfunctionFx(e);
                        break;
                    case SimEventType.Trait:
                        TraitFx(e, pos);
                        break;
                    case SimEventType.Combo:
                    {
                        // A gold flare and ring that grow with the chain; a counter in white
                        int links = (int)e.Amount;
                        var colour = e.Zone == HitZone.Rear ? new Color(0.9f, 0.95f, 1f) : new Color(1f, 0.8f, 0.25f);
                        _fx.Flare(pos, 1.6f + 0.3f * (links - 2), colour);
                        _fx.Shockwave(new Vector3(pos.x, 0.1f, pos.z), 2.2f + 0.4f * (links - 2), colour);
                        _cam.Kick(0.25f + 0.1f * (links - 2));
                        if (e.Robot == 0) Haptics.Pulse(0.35f);
                        break;
                    }
                    case SimEventType.Boost:
                        _fx.Dust(Greybox.World(e.Position, 0.1f), 10);
                        break;
                    case SimEventType.Entered:
                        // Dropped in: it falls the last few metres onto its spot
                        _views[e.Robot].gameObject.SetActive(true);
                        _prevPos[e.Robot] = State.Robots[e.Robot].Pos;
                        _prevHeading[e.Robot] = State.Robots[e.Robot].Heading;
                        _drop[e.Robot] = 0f;
                        GameAudio.Play("boost", 0.6f, 0.7f, GameAudio.PanOf(Greybox.World(e.Position), _cam.Cam));
                        break;
                    case SimEventType.Eliminated:
                        _gone[e.Robot] = 0f;
                        if (e.Zone == HitZone.Rear) { _fx.Dust(pos, 18); _fx.Sparks(pos, 20); GameAudio.Play("wall_hit", 0.8f, 0.55f); }
                        if (e.Other == 0 || e.Robot == 0) { _cam.Kick(0.7f); Haptics.Pulse(0.8f); }
                        break;
                    case SimEventType.Disabled:
                        _fx.Explosion(pos);
                        Haptics.Pulse(1f);
                        _cam.Shake(0.35f);
                        _cam.Kick(1f);
                        HitStop(0.14f);
                        break;
                    case SimEventType.FinalBlowStart:
                        // The knockout: a dark red flash, then slow motion behind the timing bar
                        ScreenFlash = new Color(0.55f, 0.02f, 0f, 0.55f);
                        _showdown = new Showdown(_views[e.Robot], _views[e.Other], _fx, _cam, State.Arena.HalfSize);
                        break;
                    case SimEventType.FinalBlowResult:
                    {
                        var rating = (IronClash.Core.Economy.FinalBlowRating)(int)e.Amount;
                        if (AutoPlay.FinishRating > 0) rating = (IronClash.Core.Economy.FinalBlowRating)AutoPlay.FinishRating;
                        var (weapon, addOn) = KnockoutWeapon(e.Robot);
                        _showdown = null;
                        Finisher = new Finisher(_views[e.Robot], _views[State.Loser >= 0 ? State.Loser : 1 - e.Robot], weapon, addOn, rating, _fx, _cam, State.Arena.HalfSize)
                        {
                            OnLanded = () =>
                            {
                                bool big = rating != IronClash.Core.Economy.FinalBlowRating.Missed;
                                GameAudio.Play("finisher_slam", 1f);
                                if (big) GameAudio.Play("fb_impact", 1f, 0.9f / GameAudio.SlowMo);
                                Haptics.Pulse(1f);
                                GameAudio.Play("explosion", 0.7f, 0.8f);
                                GameAudio.Play("crowd_cheer", 0.8f);
                                if (big) ScreenFlash = new Color(1f, 0.95f, 0.85f, 0.85f);
                                _excitement = 1f;
                            },
                        };
                        _cam.Closeup = true;
                        break;
                    }
                }
            }
        }

        float _sparkSound;
        // The crowd: excitement rises with the action and settles back; gasps are spaced out so they stay special
        float _excitement, _gaspCooldown;
        bool[] _onWall = new bool[2];
        float[] _lastSpeed = new float[2];

        /// <summary>Each weapon trait shows when it goes off, on top of the weapon's own hit.</summary>
        /// <summary>Where on a robot an area sits, in the world: the weapon at the front, the drive low on the pulling side, the power pack at the back.</summary>
        Vector3 AreaPoint(RobotSim r, PartSlot area)
        {
            var fwd = Vec2.FromHeading(r.Heading);
            var right = new Vec2(fwd.Y, -fwd.X);
            return area switch
            {
                PartSlot.Weapon => Greybox.World(r.Pos + fwd * (r.Def.Body.Front * 0.8f), 0.6f),
                PartSlot.Drive => Greybox.World(r.Pos + right * (r.Def.Body.HalfWidth * 0.9f * r.DriveSide), 0.15f),
                PartSlot.Power => Greybox.World(r.Pos - fwd * (r.Def.Body.Back * 0.7f), 0.75f),
                _ => Greybox.World(r.Pos, 0.85f),
            };
        }

        /// <summary>A breakdown seen where it happens: sparks and a puff of smoke from the area that gave out.</summary>
        void MalfunctionFx(SimEvent e)
        {
            var r = State.Robots[e.Robot];
            var m = (Malfunction)(int)e.Amount;
            switch (m)
            {
                case Malfunction.Jam:
                case Malfunction.WeaponCut:
                {
                    var p = AreaPoint(r, PartSlot.Weapon);
                    _fx.Sparks(p, 10);
                    _fx.Smoke(p, 2);
                    break;
                }
                case Malfunction.Stall:
                {
                    var p = AreaPoint(r, PartSlot.Drive);
                    _fx.Sparks(p, 8);
                    _fx.Dust(new Vector3(p.x, 0.1f, p.z), 6);
                    break;
                }
                case Malfunction.PowerCut:
                {
                    var p = AreaPoint(r, PartSlot.Power);
                    _fx.Electric(p, 30);
                    _fx.Smoke(p, 2);
                    _views[e.Robot].Flash(0.4f);
                    break;
                }
                default:
                {
                    // An area got worse: a burst from it, bigger when it starts failing
                    int i = ((int)m) % PartDef.Count;
                    bool failing = m >= Malfunction.WeaponFailing;
                    var p = AreaPoint(r, (PartSlot)i);
                    _fx.Sparks(p, failing ? 24 : 12);
                    _fx.Shards(p, Vector3.up, failing ? 4 : 2);
                    _fx.Smoke(p, failing ? 4 : 2);
                    if (failing) { _fx.Flare(p, 1.2f); _cam.Shake(0.12f); }
                    break;
                }
            }
        }

        void TraitFx(SimEvent e, Vector3 pos)
        {
            var floor = new Vector3(pos.x, 0.1f, pos.z);
            var attacker = Greybox.World(State.Robots[e.Robot].Pos, 0.6f);
            switch (GameData.Weapon(e.Weapon).Effect)
            {
                case WeaponEffect.Interrupt: // knocked out of its swing: a hard ring and a jolt
                    _fx.Shockwave(floor, 3f, new Color(1f, 0.85f, 0.55f));
                    _fx.Sparks(pos, 12);
                    _views[e.Other].Flash(0.6f);
                    break;
                case WeaponEffect.WallSlam: // pinned against the wall: dust, debris and a heavy hold
                    _fx.Dust(floor, 18);
                    _fx.Shards(pos, Vector3.up, 6);
                    _fx.Sparks(pos, 26);
                    _fx.Flare(pos, 2.2f);
                    _fx.Shockwave(floor, 3.5f);
                    _views[e.Other].Flash(1f);
                    _cam.Shake(0.3f);
                    _cam.Kick(0.8f);
                    HitStop(0.08f);
                    if (e.Robot == 0 || e.Other == 0) Haptics.Pulse(0.8f);
                    break;
                case WeaponEffect.Expose: // flipped and open: a gold glint on the weak side
                    _fx.Flare(pos + Vector3.up * 0.3f, 1.6f, new Color(1f, 0.8f, 0.25f));
                    _fx.Dust(floor, 6);
                    break;
                case WeaponEffect.Charge: // a lance driven home at speed
                    _fx.Flare(pos, 2.2f);
                    _fx.Shockwave(floor, 2.5f, new Color(1f, 0.9f, 0.7f));
                    _cam.Kick(0.4f);
                    break;
                case WeaponEffect.Unbalance: // lifted off its wheels
                    _fx.Dust(floor, 12);
                    _fx.Sparks(floor, 8);
                    break;
                case WeaponEffect.Drain: // the claws pull the target's charge across in a blue arc
                    _fx.Electric(pos, 22);
                    _fx.Bolt(pos, attacker, 0.18f);
                    _fx.Flare(attacker, 1.2f, new Color(0.5f, 0.8f, 1f));
                    break;
                case WeaponEffect.Bite: // the saw has dug in
                    _fx.Sparks(pos, 30);
                    _fx.Flare(pos, 1.4f, new Color(1f, 0.6f, 0.2f));
                    _fx.Embers(pos, 3);
                    break;
            }
        }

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
                {
                    var feel = WeaponFeel.Of(e.Weapon);
                    if (!feel.Loops) GameAudio.Play(feel.Fire, 0.55f, 1f, pan);
                    break;
                }
                case SimEventType.WeaponHit:
                    // Each weapon's own hit; a rear hit adds the crunch of thin armour giving way
                    if (e.Absorbed > e.Amount) GameAudio.Play("shield_clang", 0.9f, 1f, pan);
                    else
                    {
                        GameAudio.Play(WeaponFeel.Of(e.Weapon).Hit, 0.95f, 1f, pan);
                        if (e.Zone == HitZone.Rear) GameAudio.Play("rear_hit", 0.6f, 1f, pan);
                        else if (e.Amount >= 100f) GameAudio.Play("hit_heavy", 0.4f, 0.9f, pan);
                    }
                    _excitement = Mathf.Min(1f, _excitement + Mathf.Clamp01(e.Amount / 300f));
                    if (e.Amount >= 150f) Gasp();
                    break;
                case SimEventType.ContinuousHit:
                    _sparkSound -= 0.1f;
                    if (_sparkSound <= 0f)
                    {
                        bool flame = e.Weapon == WeaponType.Flamethrower;
                        _sparkSound = flame ? 1.2f : 0.25f;
                        GameAudio.Play(e.Absorbed > e.Amount ? "shield_clang" : WeaponFeel.Of(e.Weapon).Hit, flame ? 0.3f : 0.45f, 1f, pan);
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
                case SimEventType.Malfunction:
                    switch ((Malfunction)(int)e.Amount)
                    {
                        case Malfunction.Jam: GameAudio.Play("hit_light", 0.75f, 1.6f, pan); GameAudio.Play("sparks", 0.3f, 1.3f, pan); break;
                        case Malfunction.Stall: GameAudio.Play("wall_hit", 0.45f, 0.6f, pan); break;
                        case Malfunction.PowerCut: GameAudio.Play("zap", 0.65f, 0.55f, pan); break;
                        case Malfunction.WeaponCut: GameAudio.Play("sparks", 0.5f, 0.8f, pan); break;
                        case var m when m >= Malfunction.WeaponFailing:
                            GameAudio.Play("shield_break", 0.55f, 0.7f, pan); GameAudio.Play("sparks", 0.5f, 0.9f, pan); Gasp(); break;
                        default: GameAudio.Play("hit_heavy", 0.4f, 0.7f, pan); GameAudio.Play("sparks", 0.45f, 1f, pan); break;
                    }
                    break;
                case SimEventType.Trait:
                    switch (GameData.Weapon(e.Weapon).Effect)
                    {
                        case WeaponEffect.Interrupt: GameAudio.Play("hit_heavy", 0.6f, 0.8f, pan); break;
                        case WeaponEffect.WallSlam: GameAudio.Play("wall_hit", 1f, 0.85f, pan); Gasp(); break;
                        case WeaponEffect.Expose: GameAudio.Play("rear_hit", 0.45f, 1.2f, pan); break;
                        case WeaponEffect.Charge: GameAudio.Play("hit_heavy", 0.5f, 1.1f, pan); break;
                        case WeaponEffect.Unbalance: GameAudio.Play("wall_hit", 0.4f, 1.3f, pan); break;
                        case WeaponEffect.Drain: GameAudio.Play("zap", 0.6f, 1.35f, pan); break;
                        case WeaponEffect.Bite: GameAudio.Play("sparks", 0.6f, 0.75f, pan); break;
                    }
                    break;
                case SimEventType.Combo:
                    // A bright chime that climbs with each link, over a heavy knock
                    GameAudio.Play("countdown", 0.55f, Mathf.Min(1.9f, 1.3f + 0.12f * (e.Amount - 2f)), pan);
                    GameAudio.Play("hit_heavy", 0.35f, e.Zone == HitZone.Rear ? 0.85f : 1.15f, pan);
                    _excitement = Mathf.Min(1f, _excitement + 0.2f);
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
                    GameAudio.Play("fb_impact", 0.5f, 1.3f);
                    GameAudio.Duck(6f, 0.15f);
                    break;
                case SimEventType.MatchEnd:
                    if (State.Reason == WinReason.Destroyed) _endSound = true; // after the finishing move
                    else EndSound();
                    break;
            }
        }

        void EndSound()
        {
            GameAudio.Play(State.Reason == WinReason.Draw ? "defeat" : (State.Winner == 0 ? "victory" : "defeat"), 0.8f);
            GameAudio.Duck(2.5f, 0.35f);
        }

        /// <summary>Saws and flames run while firing; each robot's engine rises in pitch with its speed.</summary>
        void LoopSounds()
        {
            // The crowd murmurs all match long and swells with the action
            _excitement = Mathf.MoveTowards(_excitement, 0f, Time.deltaTime * 0.12f);
            _gaspCooldown -= Time.deltaTime;
            GameAudio.Loop("crowd", "crowd_loop", (0.22f + 0.28f * _excitement) * (1f - 0.6f * Cinema), 1f + 0.04f * _excitement);
            // The Final Blow: a low drone under the slow motion, and the finishing weapon's own running sound
            if (_showdown != null || (Finisher != null && Finisher.NameKey != null && !Finisher.Landed)) GameAudio.Loop("fb_drone", "fb_drone", 0.55f);
            if (Finisher != null && Finisher.LoopSound != null)
                GameAudio.Loop("finisher", Finisher.LoopSound, 0.5f, 1f, GameAudio.PanOf(_views[State.Winner].transform.position, _cam.Cam));
            if (State.IsOver) return;
            float wall = State.Arena.HalfSize;
            for (int i = 0; i < State.Robots.Length; i++)
            {
                var r = State.Robots[i];
                if (!r.InPlay) continue;
                var at = Greybox.World(r.Pos);
                float pan = GameAudio.PanOf(at, _cam.Cam);

                // Slamming into the arena wall: the panel booms and the frame rattles (the simulation just stops the robot)
                float limit = wall - r.Radius - 0.02f;
                bool touching = Mathf.Abs(r.Pos.X) >= limit || Mathf.Abs(r.Pos.Y) >= limit;
                if (touching && !_onWall[i] && _lastSpeed[i] > 2.5f)
                    GameAudio.Play("wall_hit", Mathf.Clamp01(_lastSpeed[i] / 9f), 1f, pan);
                _onWall[i] = touching;
                _lastSpeed[i] = (r.Vel + r.Knock).Length;
                float player = i == 0 ? 1f : State.Rumble != null ? 0.45f : 0.7f; // a crowd of engines kept under the player's
                // Each continuous weapon runs its own loop while it fires: buzz saw, chainsaw, spinning blade, flames
                void Check(WeaponSim w)
                {
                    if (w == null || !w.Firing || Finisher != null || _showdown != null) return;
                    var feel = WeaponFeel.Of(w.Def.Type);
                    if (!feel.Loops) return;
                    bool flame = w.Def.Type == WeaponType.Flamethrower;
                    GameAudio.Loop(feel.Fire + i, feel.Fire, (flame ? 0.45f : 0.35f) * player, i == 0 ? 1f : 0.92f, pan);
                }
                Check(r.Primary);
                foreach (var w in r.AddOnWeapons) Check(w);
                if (!r.Disabled)
                {
                    float speed = (r.Vel + r.Knock).Length / Mathf.Max(1f, r.Stats.Speed);
                    GameAudio.Loop("engine" + i, "engine_loop", (0.12f + 0.12f * speed) * player, 0.7f + 0.7f * Mathf.Clamp01(speed), pan);
                }
            }
        }
    }
}
