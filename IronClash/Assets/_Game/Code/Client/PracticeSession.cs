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
        /// <summary>With <see cref="Training"/>: the dummy strikes back (turns to face the player and swings after a tell).</summary>
        public bool Sparring;
        /// <summary>The named rival driving the opponent (Quick Match against a bot), or null; and whether it came back for a rematch.</summary>
        public string RivalId;
        public bool Rematch;
        public IronClash.Core.Matchmaking.RivalDef Rival => RivalId == null ? null : IronClash.Core.Matchmaking.Rivals.Get(RivalId);
        /// <summary>Today's daily challenge, when this match is one: its rule is applied to the fight.</summary>
        public IronClash.Core.Matchmaking.Challenge Challenge;
        /// <summary>A test drive of a robot from the shop: played as Practice, and nothing is recorded or paid.</summary>
        public bool TestDrive;
        /// <summary>A skill trial (README 7j): its id, with <see cref="Training"/>; and its bronze, silver and gold targets.</summary>
        public string Trial;
        public int[] TrialTargets;
        /// <summary>On a dodge course, the drive to race against (the robot's best, or the gold pace until it has one); null: none.</summary>
        public CourseGhost Ghost;
        public bool GhostIsBest;
        /// <summary>The Gauntlet round this match is (1..7), or 0 when it is not a Gauntlet fight.</summary>
        public int GauntletRound;
        /// <summary>The Circuit event this match is (Matchmaking.Circuit), or null; and a daily-challenge rule it is fought under.</summary>
        public string CircuitEvent;
        public IronClash.Core.Matchmaking.ChallengeRule? Rule;
        public IronClash.Core.Matchmaking.CircuitEvent Circuit => CircuitEvent == null ? null : IronClash.Core.Matchmaking.Circuit.Get(CircuitEvent);
        /// <summary>Scrap Rumble: everyone else in the fight, in the order they come in (the first starts with the player, the
        /// rest drop in). Null for a duel. The Opponent fields then describe the first of them.</summary>
        public List<RumbleEntrant> Rumblers;
        public bool Rumble => Rumblers != null;
        /// <summary>King of the Hill: the Rumblers fight over a ring instead (Combat.Hill), all starting together.</summary>
        public bool Hill;
        /// <summary>Push Out: the Rumblers try to shove each other off a platform instead (Combat.PushOut); nothing hurts.</summary>
        public bool Push;
        /// <summary>Meltdown: the Rumblers all start together in the Foundry while its floor melts (Combat.Meltdown).</summary>
        public bool Melt;
        /// <summary>Boss Brawl: the Rumblers but the last are the player's crew; the last is the Titan (Combat.BossBrawl).</summary>
        public bool Boss;
        /// <summary>Team Brawl: the first two Rumblers are the player's team-mates, the other three the other team (Combat.TeamBrawl).</summary>
        public bool Team;
        /// <summary>Rounds: 1 for a single fight, 3 for best of three (Matchmaking.Series; duels against the AI only).</summary>
        public int BestOf = 1;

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
        /// <summary>The player's robot's mastery rank, for its badge (0 on a test drive).</summary>
        public int PlayerMastery;
        /// <summary>The mastery rank of the robot in a slot, for its badge (README Appendix A, 7b).</summary>
        public int MasteryOf(int slot) => slot == 0 ? PlayerMastery : PaintOf(slot)?.MasteryRank ?? 0;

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

        /// <summary>Autoplay's check of the Cage (-pitdive): the fight skips to just before the pit opens, then the player drives straight into it.</summary>
        public static bool PitDive;

        InputCmd IntoPit()
        {
            var to = -State.Robots[0].Pos;
            to = to.Length > 0.01f ? to.Normalized : IronClash.Core.Numerics.Vec2.FromHeading(State.Robots[0].Heading);
            return new InputCmd(to.X, to.Y, InputButtons.None);
        }
        /// <summary>The network client while this is an online match.</summary>
        public NetMatchClient Online { get; private set; }
        IPacketLink _link;
        float _reopenIn;
        /// <summary>No word from the server for over a second.</summary>
        public bool Dropped => Online != null && State != null && !State.IsOver && Online.Silence > SimConstants.TickRate;
        /// <summary>For trying a dropout: cuts the connection (only with -netcut).</summary>
        public bool CutLink { set { if (_link is ConditionedLink c) c.Cut = value; } }

        /// <summary>The series this fight is a round of (best of three), or null; set by GameFlow at each round's start.</summary>
        public IronClash.Core.Matchmaking.SeriesState MatchSeries;

        /// <summary>This round is over and the series goes on: no victory pose, no results, the next round comes.</summary>
        public bool RoundOnly => MatchSeries != null && State != null && State.IsOver && !IronClash.Core.Matchmaking.Series.Over(MatchSeries)
            && !IronClash.Core.Matchmaking.Series.WouldEnd(MatchSeries, State.Reason == WinReason.Draw ? -1 : State.Winner);

        /// <summary>The pause menu is open: a match against the AI stops; online it runs on and the robot stands still.</summary>
        public bool Paused;
        /// <summary>Every simulation event, for the HUD's call-outs (rear hits, shield breaks).</summary>
        public event Action<SimEvent> OnEvent;
        /// <summary>The sparring dummy (training where it strikes back), or null; and how each of its strikes went.</summary>
        public SparringDummy Spar { get; private set; }
        /// <summary>The skill trial being played, if any (README 7j): its clock and score.</summary>
        public TrialRun Trial { get; private set; }
        public event Action<SparOutcome> OnSpar;
        /// <summary>The dodge course (README 7j), in its skill trial only: the gates to drive through and the hits that cost time.</summary>
        public DodgeCourse Course { get; private set; }
        /// <summary>This run round the course as it is driven, to be the next ghost.</summary>
        public CourseGhost CourseRun { get; private set; }
        /// <summary>Seconds ahead of the ghost at the last gate (below 0: behind); null before the first, without a ghost, or past its last.</summary>
        public float? GhostGap { get; private set; }
        /// <summary>A course gate reached (the count so far), and a hit that cost time (true: the dummy's strike).</summary>
        public event Action<int> OnCourseGate;
        public event Action<bool> OnCourseHit;

        // Corner colours from the owner's concept art: player = red corner (left of the HUD), opponent = blue corner.
        public static readonly Color PlayerPaint = new Color(0.9f, 0.12f, 0.08f);
        public static readonly Color OpponentPaint = new Color(0.12f, 0.43f, 1.0f);
        /// <summary>A rumble's other robots: blue first, then colours that stay apart from the player's red.</summary>
        public static readonly Color[] RumblePaints =
        {
            OpponentPaint, new Color(1f, 0.78f, 0.1f), new Color(0.2f, 0.85f, 0.45f), new Color(0.72f, 0.35f, 1f),
            new Color(0.15f, 0.9f, 0.95f), new Color(1f, 0.5f, 0.85f), new Color(0.85f, 0.85f, 0.85f),
        };

        /// <summary>Boss Brawl: the player's allies in warm colours beside the player's red, the Titan in blue.</summary>
        public static readonly Color[] CrewPaints = { new Color(1f, 0.55f, 0.12f), new Color(1f, 0.82f, 0.15f), new Color(1f, 0.45f, 0.6f) };

        /// <summary>The fight on now is a Boss Brawl with this many robots (0 otherwise): the corner colours go by team.</summary>
        static int _bossFight;
        /// <summary>The fight on now is a Team Brawl: warm colours for the player's team, cold ones for the other.</summary>
        static bool _teamFight;

        /// <summary>Team Brawl: the other team's colours, all on the blue side; and the colour-blind friendly ones.</summary>
        public static readonly Color[] FoePaints = { OpponentPaint, new Color(0.15f, 0.9f, 0.95f), new Color(0.62f, 0.4f, 1f) };
        static readonly Color[] SafeFoes = { new Color(0f, 0.45f, 0.8f), new Color(0.34f, 0.71f, 0.91f), new Color(0f, 0.62f, 0.45f) };

        /// <summary>A seat's colour in a Team Brawl (also before the fight has begun, for the line-up).</summary>
        public static Color TeamCorner(int slot)
        {
            bool cb = GameSettings.ColourBlind;
            int side = IronClash.Core.Combat.TeamBrawl.Side;
            if (slot == 0) return BrawlCorner(0);
            if (slot >= side) return (cb ? SafeFoes : FoePaints)[(slot - side) % FoePaints.Length];
            var crew = cb ? SafeCrew : CrewPaints;
            return crew[(slot - 1) % crew.Length];
        }

        /// <summary>The corner colour of a slot: red for the player, then blue, then the rumble's colours. In a Boss Brawl the
        /// crew is red and warm colours, the Titan blue.</summary>
        public static Color CornerOf(int slot)
        {
            if (_teamFight) return TeamCorner(slot);
            if (_bossFight > 0 && slot > 0)
            {
                bool cb = GameSettings.ColourBlind;
                if (slot == _bossFight - 1) return cb ? SafeOpponent : OpponentPaint;
                var crew = cb ? SafeCrew : CrewPaints;
                return crew[(slot - 1) % crew.Length];
            }
            return BrawlCorner(slot);
        }

        /// <summary>A seat's colour in a duel or a brawl (not a Boss Brawl), with the colour-blind setting as it is now.</summary>
        public static Color BrawlCorner(int slot)
        {
            bool cb = GameSettings.ColourBlind;
            if (slot == 0) return cb ? SafePlayer : PlayerPaint;
            var others = cb ? SafeRumble : RumblePaints;
            return others[(slot - 1) % others.Length];
        }

        // Colour-blind friendly corners (Settings ▸ Accessibility): the player keeps the red corner and the others take Okabe
        // and Ito's colours, a set made to stay apart with red-green (protan, deutan) and blue-yellow (tritan) colour blindness.
        // Checked with Machado's simulation (README 7l): the closest two of the eight are 16 apart (CIELAB) with any of the
        // three, where the standard set's blue and purple were 2 apart for a protan; the player's red is 32 or more from all.
        public static readonly Color SafePlayer = PlayerPaint;
        public static readonly Color SafeOpponent = new Color(0f, 0.45f, 0.8f);       // blue
        public static readonly Color[] SafeRumble =
        {
            SafeOpponent,
            new Color(0.94f, 0.89f, 0.26f),  // yellow
            new Color(0.34f, 0.71f, 0.91f),  // sky blue
            new Color(0.8f, 0.47f, 0.65f),   // reddish purple
            new Color(0f, 0.62f, 0.45f),     // bluish green
            new Color(0.88f, 0.88f, 0.88f),  // white
            new Color(0.42f, 0.43f, 0.46f),  // steel grey (orange came too near the player's red for a deutan)
        };
        /// <summary>Boss Brawl, colour-blind friendly: the allies warm or light beside the player, the Titan blue.</summary>
        public static readonly Color[] SafeCrew = { new Color(0.9f, 0.62f, 0f), new Color(0.94f, 0.89f, 0.26f), new Color(0.8f, 0.47f, 0.65f) };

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
        /// <summary>The weapon of the player's own Final Blow this match (counted toward its second move), or null.</summary>
        public WeaponType? PlayerFinisher { get; private set; }
        /// <summary>The slow-motion standoff behind the Final Blow timing bar.</summary>
        Showdown _showdown;

        // ---------------------------------------------------------------- the knockout replay (Appendix A, 6m)
        /// <summary>The fight being played, tick by tick (a duel against a bot); null otherwise.</summary>
        MatchRecording _recording;
        /// <summary>The last fight that ended in a knockout, with its setup, for "Replay KO" on the results.</summary>
        public MatchRecording LastRecording { get; private set; }
        MatchSetup _recordedSetup;
        /// <summary>This is a replay: the robots play their recorded inputs, nothing is paid or counted.</summary>
        public bool Replaying { get; private set; }
        /// <summary>The replay was cut short with a tap: straight back to the results.</summary>
        public bool ReplaySkipped => Replaying && _replaySkipped;
        bool _replaySkipped;
        MatchRecording _replay;
        int _replayTick;
        float _replayYaw;
        /// <summary>How far the cinematic look (letterbox, darker arena) has come in, 0..1.</summary>
        public float Cinema { get; private set; }
        /// <summary>A full-screen flash of colour that fades out (the finishing hit, the knockout).</summary>
        public Color ScreenFlash { get; private set; }
        /// <summary>The last weapon each robot landed a hit with: the knockout's weapon does the finishing move.</summary>
        WeaponType?[] _lastWeapon = new WeaponType?[2];
        float[] _lastGrind = new float[2];
        UI.DamageNumbers _numbers;
        UI.NameTags _tags;

        /// <summary>The battle's effects (autoplay's -fxshot sets them off to photograph them).</summary>
        public Fx Effects => _fx;
        /// <summary>A seat's robot as drawn (autoplay's close-ups).</summary>
        public RobotView ViewOf(int slot) => _views != null && slot >= 0 && slot < _views.Length ? _views[slot] : null;
        public Camera FightCamera => _cam != null ? _cam.Cam : null;

        public void Init(Fx fx, CameraRig cam)
        {
            _fx = fx;
            _cam = cam;
            fx.View = cam.Cam; // the pictures that point a way are turned for the fight camera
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

        public void Begin(MatchSetup setup) => Begin(setup, null);

        void Begin(MatchSetup setup, MatchRecording replay)
        {
            End();
            Autopilot = null;
            Setup = setup;
            Spar = null; // only a sparring session has one (set with the duel below)
            Course = null;
            CourseRun = null;
            GhostGap = null;
            Replaying = replay != null;
            _replay = replay;
            _replayTick = 0;
            _replaySkipped = false;
            if (!Replaying)
            {
                // The robot's mastery rank goes with it: its badge, and a mastery finish only once earned (Appendix A, 7b)
                setup.PlayerMastery = setup.TestDrive ? 0 : Flow.LocalPlayer.MasteryOf(setup.PlayerRobot)?.Rank ?? 0;
                if (setup.PlayerPaintJob != null) setup.PlayerPaintJob = IronClash.Core.Progression.Cosmetics.ForFight(setup.PlayerPaintJob, setup.PlayerMastery);
                LastRecording = null;
                _recordedSetup = null;
            }
            _matchRoot = new GameObject("Match").transform;
            var a = MatchSetup.Loadout(setup.PlayerRobot, setup.PlayerAddOns);
            a.RobotLevel = setup.PlayerLevel;
            a.Condition = setup.PlayerCondition;
            a.PrimaryLevel = setup.PlayerLevel; // the base weapon levels with its robot
            a.Parts = setup.PlayerParts;
            uint seed = replay?.Seed ?? (uint)UnityEngine.Random.Range(1, int.MaxValue);
            // Duels are recorded for the knockout replay (the pit-dive check moves the clock, so it is not)
            _recording = Replaying || setup.Rumble || setup.Training || PitDive ? null : new MatchRecording(seed);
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
                if (setup.Boss)
                {
                    // Boss Brawl: the player and the allies against the last one, made a Titan
                    var titan = all[all.Count - 1];
                    all.RemoveAt(all.Count - 1);
                    State = IronClash.Core.Combat.BossBrawl.Create(setup.Arena, all, titan, seed);
                    all.Add(titan);
                    var t = IronClash.Core.Combat.BossBrawl.Titan(State);
                    t.Def.Name = UI.L.T("boss.titan_name", t.Def.Base.Name); // its own copy of the robot: the name is for this fight only
                }
                else if (setup.Team)
                {
                    int side = IronClash.Core.Combat.TeamBrawl.Side;
                    State = IronClash.Core.Combat.TeamBrawl.Create(setup.Arena, all.GetRange(0, side), all.GetRange(side, side), seed);
                }
                else State = setup.Hill ? IronClash.Core.Combat.Hill.Create(setup.Arena, all, seed)
                    : setup.Push ? IronClash.Core.Combat.PushOut.Create(setup.Arena, all, seed)
                    : setup.Melt ? IronClash.Core.Combat.Meltdown.Create(setup.Arena, all, seed)
                    : IronClash.Core.Combat.Rumble.Create(setup.Arena, all, seed);
                _bots = new BotBrain[all.Count];
                for (int i = 1; i < all.Count; i++)
                    _bots[i] = new BotBrain(i, setup.Rumblers[i - 1].Difficulty, seed + (uint)i * 977u) { Style = setup.Rumblers[i - 1].Rival?.Style ?? BotStyle.Balanced };
            }
            else
            {
                var b = MatchSetup.Loadout(setup.OpponentRobot, setup.OpponentAddOns);
                b.RobotLevel = b.PrimaryLevel = setup.OpponentLevel;
                b.Condition = setup.OpponentCondition;
                State = setup.Training ? Simulation.CreateTraining(setup.Arena, a, b, seed) : Simulation.CreateMatch(setup.Arena, a, b, seed);
                State.Sparring = setup.Training && setup.Sparring;
                Spar = State.Sparring ? new SparringDummy() : null;
                if (Spar != null) Spar.OnOutcome = o => OnSpar?.Invoke(o);
                Trial = setup.Trial != null ? new TrialRun(IronClash.Core.Progression.Trials.Get(setup.Trial), setup.TrialTargets, this) : null;
                if (Trial != null && Trial.Def.Kind == IronClash.Core.Progression.TrialKind.Course)
                {
                    Course = new DodgeCourse(setup.Arena);
                    CourseRun = new CourseGhost();
                    Course.OnGate = n => CourseGate(n);
                    Course.OnHit = dummy => CourseHit(dummy);
                }
                var rule = setup.Challenge?.Rule ?? setup.Rule;
                if (rule != null) IronClash.Core.Matchmaking.DailyChallenge.Apply(State, rule.Value);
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
            _bossFight = State.Rumble?.Boss != null ? n : 0;
            _teamFight = State.Rumble?.Team != null;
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
                _views[i].ArenaOctagon = setup.Arena.Octagon;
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
            _watch = -1;
            LeftWhileOut = false;
            Finisher = null;
            PlayerFinisher = null;
            Victory = null;
            Podium = null;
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

        /// <summary>Plays the last knockout again from a few seconds before it (Appendix A, 6m). False when there is none.</summary>
        public bool BeginReplay()
        {
            var rec = LastRecording;
            var setup = _recordedSetup;
            if (rec == null || setup == null) return false;
            Begin(setup, rec);
            // Up to the start of the replay without a picture: the fight is the same, its sparks and sounds are not needed
            int from = rec.ShowFrom;
            while (_replayTick < from && !State.IsOver)
            {
                System.Array.Copy(rec.At(_replayTick++, _inputs.Length), _inputs, _inputs.Length);
                Simulation.Step(State, _inputs);
            }
            for (int i = 0; i < _views.Length; i++)
            {
                _prevPos[i] = State.Robots[i].Pos;
                _prevHeading[i] = State.Robots[i].Heading;
                _views[i].Render(_prevPos[i], _prevHeading[i], 1f);
            }
            _replayYaw = 20f;
            _cam.Snap();
            if (AutoPlay.Requested) Debug.Log($"[AutoPlay] Replay from tick {from} (fight {rec.FightStart}, knockout {rec.KnockoutTick}, end {rec.Count}) at {State.Phase} {State.FightTime:0.0}s");
            return true;
        }

        /// <summary>Straight to the end of the replay (a tap): the fight is finished without a picture, so it ends the same.</summary>
        public void SkipReplay()
        {
            if (!Replaying || State == null) return;
            while (!State.IsOver && _replayTick < _replay.Count)
            {
                System.Array.Copy(_replay.At(_replayTick++, _inputs.Length), _inputs, _inputs.Length);
                Simulation.Step(State, _inputs);
            }
            _replaySkipped = true;
            Finisher = null;
            Victory = null;
            _showdown = null;
            Normal();
        }

        /// <summary>The replay's own shot: low, close and slowly circling the two robots, as a broadcast replay would.</summary>
        void ReplayCamera(float realDt)
        {
            var a = _views[0].transform.position;
            var b = _views[1].transform.position;
            _replayYaw += realDt * 7f;
            float spread = Vector3.Distance(a, b);
            _cam.Cinematic(Vector3.Lerp(a, b, 0.5f) + Vector3.up * 0.4f, _replayYaw, 26f, Mathf.Clamp(5.5f + spread * 0.75f, 7f, 14f));
        }

        public void End()
        {
            Trial = null;
            if (_matchRoot != null) Destroy(_matchRoot.gameObject);
            _matchRoot = null;
            State = null;
            _tags.Tick(null, null, null, 0);
            GameSettings.InFight = false;
            Finisher = null;
            Victory = null;
            Podium = null;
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
            float scale = Finisher != null ? Finisher.TimeScale : _showdown != null ? Showdown.Slow : Replaying && !State.IsOver ? _replay.SpeedAt(_replayTick) : 1f;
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
            if (Replaying) dt *= _replay.SpeedAt(_replayTick);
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
                if (State.IsOver || Trial != null && Trial.Done) break; // a trial stops when its time is up
                // (the check skips to just before the pit opens, so it never waits on how long a fight lasts)
                if (PitDive && State.Phase == MatchPhase.Fighting && State.FightTime < 1f && State.Arena.Hazards.Exists(h => h.Type == HazardType.Pit))
                {
                    State.FightTime = IronClash.Core.Combat.Arenas.PitOpensAt - 6f;
                    State.PhaseTimer = State.FightSeconds - State.FightTime; // the clock skips with it
                }
                if (Replaying) System.Array.Copy(_replay.At(_replayTick++, _inputs.Length), _inputs, _inputs.Length);
                else
                {
                    _inputs[0] = PitDive && IronClash.Core.Combat.Arenas.OverOpenPit(State.Arena, State.FightTime, IronClash.Core.Numerics.Vec2.Zero) ? IntoPit()
                        : Autopilot != null ? (Course != null ? Course.Drive(State) : Autopilot.Think(State)) : PlayerCommand();
                    for (int i = 1; i < _inputs.Length; i++) _inputs[i] = State.Training ? (Spar != null ? Spar.Think(State) : InputCmd.Idle) : _bots[i].Think(State);
                    _recording?.Add(State, _inputs);
                }
                Simulation.Step(State, _inputs);
                Spar?.Observe(State);
                Course?.Observe(State);
                if (State.Phase == MatchPhase.Fighting) CourseRun?.Record(State.Robots[0].Pos, State.Robots[0].Heading, Course.Passed, Course.Clock(State));
                Trial?.Tick();
                if (State.Phase == MatchPhase.Fighting && !State.Robots[0].Out) MatchDuration += SimConstants.Dt;
                HandleEvents();
                if (State.Training) ShowRepairs();
            }
            if (Online == null) RumbleAftermath(realDt);
            if (_recording != null && State.IsOver)
            {
                // Kept for "Replay KO" when it ended in a knockout
                if (_recording.Worth(State)) { LastRecording = _recording; _recordedSetup = Setup; }
                _recording = null;
            }
            if (Replaying && !State.IsOver && Tapped()) SkipReplay();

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
            if (Podium != null)
            {
                if (!Podium.Done && Tapped()) Podium.Skip();
                Podium.Tick(realDt);
                Victory = Podium.Pose;
            }
            else if (Victory != null)
            {
                // After the finishing move, so the pose has the robot and the camera; a tap skips it
                if (!Victory.Done && Tapped()) Victory.Skip();
                Victory.Tick(realDt);
            }
            for (int i = 0; i < _views.Length; i++)
            {
                if (!_views[i].gameObject.activeSelf) continue;
                _views[i].Render(_prevPos[i], _prevHeading[i], alpha);
                if (State.Rumble != null || _gone[i] >= 0f) RumbleMotion(i, realDt); // a duel too: a robot into the Cage's pit falls
            }
            _arena.Tick(State.FightTime, State.Phase == MatchPhase.Fighting);
            if (State.Rumble == null)
            {
                if (Replaying && Finisher == null && _showdown == null && !State.IsOver) ReplayCamera(realDt);
                _cam.Frame(_views[0].transform.position, _views[1].transform.position);
                return;
            }
            RumbleScene();
            // The player and the nearest opponent; the Final Blow's pair; with the player out, the robot doing best
            int a = State.Robots[0].Out ? Watched() : 0;
            int b = (Finisher != null || _showdown != null) && State.Loser >= 0 ? State.Loser : FocusOf(a);
            if (a == 0 && b != 0) Focus = b;
            else if (a != 0) Focus = a; // the player is out: the HUD's frame follows the robot doing best
            if (State.Winner >= 0 && (Finisher != null || _showdown != null)) a = State.Winner;
            for (int i = 0; i < _views.Length; i++) _views[i].Opponent = _views[i == a ? b : FocusOf(i)];
            var pa = _views[a].transform.position;
            var pb = _views[b].transform.position;
            if (State.Rumble.Hill != null && State.Phase == MatchPhase.Fighting) HillFraming(ref pa, ref pb);
            else if (State.Rumble.Team != null && State.Phase == MatchPhase.Fighting && a == 0 && State.Robots[0].Disabled)
            {
                // Team Brawl: down, the camera keeps the wreck and the team-mate nearest to it in the picture
                var mate = NearestMate(State.Robots[0], running: true);
                if (mate != null) pb = _views[mate.Slot].transform.position;
            }
            else if (State.Rumble.Push != null && State.Phase == MatchPhase.Fighting && !State.Robots[0].InPlay)
            {
                // Push Out: fallen off, the camera watches where the player lands next (or the middle) and the nearest robot
                var me = State.Robots[0];
                pa = Greybox.World(me.Spotted ? me.Home : Vec2.Zero);
            }
            _cam.Frame(pa, pb);
            _tags.Tick(Paused ? null : State, _views, Setup, Focus);
            Pointers();
        }

        // ---------------------------------------------------------------- Scrap Rumble

        /// <summary>The nearest robot still fighting to a slot (the slot itself when none is left).</summary>
        int FocusOf(int slot)
        {
            var foe = Simulation.NearestFoe(State, State.Robots[slot]);
            return foe != null ? foe.Slot : slot;
        }

        /// <summary>Team Brawl: the nearest team-mate that is running, or (<paramref name="running"/> false) that is down; null for none.</summary>
        RobotSim NearestMate(RobotSim to, bool running)
        {
            RobotSim best = null;
            foreach (var r in State.Robots)
                if (r != to && r.Team == to.Team && r.InPlay && r.Disabled != running
                    && (best == null || Vec2.Distance(r.Pos, to.Pos) < Vec2.Distance(best.Pos, to.Pos))) best = r;
            return best;
        }

        /// <summary>With the player out: the winner, or the robot still fighting with the most health, for the camera.</summary>
        /// <summary>The robot being watched once the player is out: the one picked with <see cref="WatchNext"/> while it is still
        /// in, otherwise the robot doing best.</summary>
        int Watched()
        {
            if (_watch > 0 && _watch < State.Robots.Length && State.Robots[_watch].InPlay && !State.Robots[_watch].Out && State.Winner < 0) return _watch;
            _watch = -1;
            return Leader();
        }

        int _watch = -1;

        /// <summary>Spectating: follow the next robot still in the fight.</summary>
        public void WatchNext()
        {
            if (!PlayerOut) return;
            int from = Watched(), n = State.Robots.Length;
            for (int k = 1; k < n; k++)
            {
                int i = (from + k) % n;
                var r = State.Robots[i];
                if (i != 0 && r.InPlay && !r.Out && !r.Disabled) { _watch = i; return; }
            }
        }

        /// <summary>The player left while knocked out of a rumble: the fight was settled out of sight, and they see only that
        /// they lost (no podium, no standings).</summary>
        public bool LeftWhileOut { get; private set; }

        /// <summary>Spectating is over: the rest of the rumble is fought out of sight in a moment and the robots leave the
        /// arena, so neither the winner nor anyone's place is shown. The player's own place was settled when they went out.</summary>
        public void LeaveWhileOut()
        {
            if (!PlayerOut || Online != null) return;
            LeftWhileOut = true;
            if (State.Rumble.Boss != null || State.Rumble.Team != null)
            {
                // Boss Brawl and Team Brawl: walking away from the crew is a loss, however the fight would have ended
                Simulation.Forfeit(State, 0);
                Finisher = null;
                _showdown = null;
                _endSound = false;
                EndSound();
            }
            else SettleRumble();
            foreach (var v in _views) if (v != null) v.gameObject.SetActive(false);
            Flow.Stats.Track("rumble_left_out", ("place", State.Robots[0].Place));
        }

        int Leader()
        {
            if (State.Winner >= 0) return State.Winner;
            int best = 0;
            float hp = -1f;
            foreach (var r in State.Robots)
            {
                float h = r.HealthFraction + (State.Rumble?.Team != null && r.Team == State.Robots[0].Team ? 1f : 0f); // the player's own team first
                if (r.InPlay && !r.Disabled && h > hp) { hp = h; best = r.Slot; }
            }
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
            var boss = State.Rumble.Boss;
            if (boss != null)
            {
                bool winding = IronClash.Core.Combat.BossBrawl.Winding(State) && State.Phase == MatchPhase.Fighting;
                _arena.Slam(winding ? Greybox.World(State.BossSlamCentre) : (Vector3?)null, IronClash.Core.Combat.BossBrawl.SlamRadius(State),
                    winding ? 1f - IronClash.Core.Combat.BossBrawl.SlamIn(State) / boss.SlamWindup : 0f);
            }
            if (State.Rumble.Team != null)
                foreach (var r in State.Robots)
                {
                    // A ring round each robot that is down: its colour, filling as it is got running, flashing while it is fought over
                    bool down = State.Phase == MatchPhase.Fighting && IronClash.Core.Combat.TeamBrawl.Down(State, r);
                    _arena.Rescue(r.Slot, down ? Greybox.World(r.Pos) : (Vector3?)null, State.Rumble.Team.RescueReach, CornerOf(r.Slot), r.RescueWork,
                        down && IronClash.Core.Combat.TeamBrawl.Contested(State, r));
                }
            var melt = State.Rumble.Melt;
            _arena.Melt(melt?.MeltAt, melt?.Grid ?? 0, State.Phase == MatchPhase.Countdown ? 0f : State.FightTime, melt?.Warning ?? 0f);
            var hill = State.Rumble.Hill;
            if (hill == null) return;
            bool live = !State.IsOver;
            int holder = State.HillHolder;
            var colour = holder >= 0 ? CornerOf(holder) : ArenaView.HillFree;
            Vector3? goesTo = live && IronClash.Core.Combat.Hill.Moving(State) ? Greybox.World(State.HillNext) : (Vector3?)null;
            float moveSoon = Mathf.Clamp01(1f - (State.HillMoveAt - State.FightTime) / hill.MoveNotice);
            _arena.Hill(live ? Greybox.World(State.HillAt) : (Vector3?)null, hill.Radius, colour, holder == -2, goesTo, moveSoon);
        }

        /// <summary>
        /// King of the Hill: while the player waits to drop back in, the camera watches where they will land (or their
        /// wreck); off the hill with nobody close, it keeps the hill in the picture with them.
        /// </summary>
        void HillFraming(ref Vector3 pa, ref Vector3 pb)
        {
            var me = State.Robots[0];
            var hill = Greybox.World(State.HillAt);
            if (!me.InPlay)
            {
                pa = Greybox.World(me.Spotted ? me.Home : me.Pos);
                pb = hill;
                return;
            }
            var foe = Simulation.NearestFoe(State, me);
            bool onHill = Vec2.Distance(me.Pos, State.HillAt) <= State.Rumble.Hill.Radius;
            if (!onHill && (foe == null || Vec2.Distance(foe.Pos, me.Pos) > 7f)) pb = hill;
        }

        /// <summary>Arrows at the screen's edge to what is out of the picture: the hill, and where the next robot lands.</summary>
        void Pointers()
        {
            if (Paused || State.IsOver || State.Phase != MatchPhase.Fighting) { _tags.Pointers(null, null); return; }
            var next = IronClash.Core.Combat.Rumble.NextIn(State);
            UI.NameTags.Pointer? drop = null, hill = null;
            if (next != null && next.Spotted)
                drop = new UI.NameTags.Pointer(Greybox.World(next.Home), next.Slot == 0 ? UI.L.T("pointer.you_land") : UI.L.T("pointer.drop_in"),
                    CornerOf(next.Slot));
            if (State.Rumble.Hill != null)
                hill = new UI.NameTags.Pointer(Greybox.World(State.HillAt), UI.L.T("pointer.hill"),
                    State.HillHolder >= 0 ? CornerOf(State.HillHolder) : ArenaView.HillFree);
            if (State.Rumble.Team != null && !State.Robots[0].Disabled)
            {
                // Team Brawl: where the nearest team-mate that is down lies
                var mate = NearestMate(State.Robots[0], running: false);
                if (mate != null) hill = new UI.NameTags.Pointer(Greybox.World(mate.Pos), UI.L.T("pointer.rescue"), CornerOf(mate.Slot));
            }
            _tags.Pointers(hill, drop);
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
                    _fx.DustRing(at, 3.4f);
                    _fx.Sparks(at + Vector3.up * 0.3f, 14);
                    _cam.Shake(0.25f);
                    _cam.Kick(0.5f);
                    GameAudio.Play("wall_hit", 0.9f, 0.7f, pan);
                    GameAudio.Play("hit_heavy", 0.6f, 0.75f, pan);
                    Haptics.Pulse(0.3f);
                }
            }
            if (State.Rumble?.Team != null && _gone[i] < 0f && State.Robots[i].Disabled && _views[i].gameObject.activeSelf && Time.frameCount % 14 == i)
                _fx.Smoke(t.position + Vector3.up * 0.6f, 1); // down, waiting for a team-mate: it smokes where it lies
            if (_gone[i] < 0f || (i == State.Loser && !State.Robots[i].Fell)) return; // the Final Blow's loser stays for the finishing move (one that fell has none)
            _gone[i] += dt;
            var r = State.Robots[i];
            if (r.Fell)
            {
                // Over the edge: tip outward and drop into the dark (in a duel, into the Cage's pit in the middle: tip in)
                float f = _gone[i];
                t.position += Vector3.down * (4.5f * f * f);
                var outward = Greybox.World(r.Pos).normalized;
                if (State.Rumble == null) outward = -outward;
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
        /// Rumble: once the player is out they spectate the rest of the fight as it happens, until the last robot stands
        /// (or they leave). Only counts how long they have watched.
        /// </summary>
        void RumbleAftermath(float dt)
        {
            if (State == null || State.Rumble == null || State.IsOver || !State.Robots[0].Out) return;
            if (_playerOut < 0f) _playerOut = 0f;
            _playerOut += dt;
        }

        /// <summary>Seconds spent spectating since the player was knocked out (0 before).</summary>
        public float SpectatedFor => Mathf.Max(0f, _playerOut);

        /// <summary>Plays the rest of the rumble to its end at once (no effects), every place decided.</summary>
        void SettleRumble()
        {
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

        /// <summary>True while the player is out of a rumble that is still being fought.</summary>
        public bool PlayerOut => State != null && State.Rumble != null && State.Robots[0].Out && !State.IsOver;

        /// <summary>The winner's victory pose, once it has begun (it goes on behind the results).</summary>
        public VictoryPose Victory { get; private set; }

        /// <summary>Scrap Rumble: the top three on their podium steps, once it has begun (the winner's pose is part of it).</summary>
        public RumblePodium Podium { get; private set; }

        /// <summary>
        /// The winner strikes its pose before the results (Ideas.md, victory poses): called when the results would come up.
        /// Starts the pose the first time, and is true while it plays. No pose for a draw, a match left early or training.
        /// </summary>
        public bool Celebrating()
        {
            var s = State;
            if (s == null || !s.IsOver || s.Training || LeftWhileOut || RoundOnly) return false;
            if (s.Rumble != null && s.Rumble.Boss == null && s.Rumble.Team == null && s.Winner >= 0 && s.Reason != WinReason.Forfeit && _views != null && _views[s.Winner] != null)
            {
                Podium ??= new RumblePodium(s, _views, _matchRoot, _fx, _cam, Setup?.PaintOf(s.Winner)?.PoseId, slot => Setup?.PaintOf(slot));
                Victory = Podium.Pose;
                return !Podium.Done;
            }
            if (Victory == null)
            {
                if (s.Winner < 0 || s.Reason == WinReason.Forfeit || _views == null) return false;
                // A team's win is celebrated by the robot that stands for it: the player when running, or their best team-mate
                int champion = s.Rumble?.Team != null ? IronClash.Core.Combat.TeamBrawl.Champion(s).Slot : s.Winner;
                if (_views[champion] == null || !_views[champion].gameObject.activeSelf) return false;
                var paint = Setup?.PaintOf(champion);
                var others = new System.Collections.Generic.List<Vector3>();
                for (int i = 0; i < _views.Length; i++)
                    if (i != champion && _views[i] != null && _views[i].gameObject.activeSelf) others.Add(_views[i].transform.position);
                Victory = new VictoryPose(_views[champion], paint?.PoseId, s.Robots[champion].Primary?.Def, _fx, _cam, s.Arena.HalfSize, others: others, arena: s.Arena) { Horn = paint?.HornId };
            }
            return !Victory.Done;
        }

        static bool Tapped()
        {
            var tap = UnityEngine.InputSystem.Pointer.current;
            var keys = UnityEngine.InputSystem.Keyboard.current;
            return (tap != null && tap.press.wasPressedThisFrame) || (keys != null && (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame));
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
                    // Push Out hurts nobody: no numbers at all
                    if ((State.Rumble == null || e.Robot == 0 || e.Other == 0) && State.Rumble?.Push == null) _numbers.OnEvent(e, Greybox.World(State.Robots[e.Other].Pos, 0.6f));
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
                    {
                        // Out of the robot's back: the exhaust streak and the dust its tyres kick up
                        var r = State.Robots[e.Robot];
                        _fx.Boost(Greybox.World(e.Position), -_views[e.Robot].transform.forward, r.Radius);
                        _fx.Dust(Greybox.World(e.Position, 0.1f), 4);
                        break;
                    }
                    case SimEventType.Entered:
                        // Dropped in: it falls the last few metres onto its spot. A wreck coming back (King of the Hill)
                        // is drawn new again: lost plates, wheels and shields are back
                        if (State.Robots[e.Robot].Repairs != _repairs[e.Robot]) Redraw(e.Robot);
                        _views[e.Robot].gameObject.SetActive(true);
                        _prevPos[e.Robot] = State.Robots[e.Robot].Pos;
                        _prevHeading[e.Robot] = State.Robots[e.Robot].Heading;
                        _drop[e.Robot] = 0f;
                        GameAudio.Play("boost", 0.6f, 0.7f, GameAudio.PanOf(Greybox.World(e.Position), _cam.Cam));
                        break;
                    case SimEventType.Rescued:
                    {
                        // Team Brawl: got running again: drawn new, in a burst of sparks and a ring of its colour
                        Redraw(e.Robot);
                        var at = Greybox.World(State.Robots[e.Robot].Pos, 0.1f);
                        float pan = GameAudio.PanOf(at, _cam.Cam);
                        _fx.Shockwave(at, State.Rumble.Team.RescueReach, CornerOf(e.Robot));
                        _fx.Sparks(at + Vector3.up * 0.7f, 26);
                        _fx.DustRing(at, 2.6f);
                        GameAudio.Play("boost", 0.8f, 0.8f, pan);
                        GameAudio.Play("countdown", 0.55f, 1.5f, pan);
                        if (State.Robots[e.Robot].Team == State.Robots[0].Team) GameAudio.Play("crowd_cheer", 0.5f, 1.05f);
                        if (e.Robot == 0 || e.Other == 0) { _cam.Kick(0.6f); Haptics.Pulse(0.5f); }
                        _excitement = Mathf.Min(1f, _excitement + 0.4f);
                        break;
                    }
                    case SimEventType.BossSlam:
                        BossSlamFx(e);
                        break;
                    case SimEventType.BossStage:
                    {
                        // The Titan gets angrier: a roar, a red flash and the floor shakes
                        var at = _views[e.Robot].transform.position;
                        ScreenFlash = new Color(0.7f, 0.05f, 0f, 0.35f);
                        _fx.Shockwave(at + Vector3.up * 0.1f, 6f, new Color(1f, 0.3f, 0.1f));
                        _fx.Embers(at + Vector3.up * 1.5f, 30);
                        _cam.Shake(0.45f);
                        GameAudio.Play("final_blow_start", 0.7f, 0.7f);
                        GameAudio.Play("crowd_cheer", 0.6f, 0.9f);
                        Haptics.Pulse(0.6f);
                        _excitement = 1f;
                        break;
                    }
                    case SimEventType.Eliminated:
                        // (Team Brawl: a robot that can still be rescued stays where it fell)
                        if (State.Rumble?.Team == null || State.Robots[e.Robot].Out) _gone[e.Robot] = 0f;
                        // In a brawl, the robot that scored the knockout sounds its horn (not two at once)
                        if (State.Rumble != null && e.Other >= 0 && e.Other != e.Robot && !State.IsOver && Time.unscaledTime >= _hornFree)
                        {
                            _hornFree = Time.unscaledTime + 1.2f;
                            GameAudio.Horn(Setup?.PaintOf(e.Other)?.HornId, 0.55f, GameAudio.PanOf(Greybox.World(State.Robots[e.Other].Pos, 0.6f), _cam.Cam));
                        }
                        if (State.Rumble == null)
                        {
                            // Into the Cage's pit: the flame jets roar, the crowd goes up
                            _arena.Pyro(2.5f);
                            GameAudio.Play("crowd_cheer", 0.9f);
                            _cam.Shake(0.3f);
                        }
                        if (e.Zone == HitZone.Rear) { _fx.Dust(pos, 18); _fx.Sparks(pos, 20); GameAudio.Play("wall_hit", 0.8f, 0.55f); }
                        if (e.Other == 0 || e.Robot == 0) { _cam.Kick(0.7f); Haptics.Pulse(0.8f); }
                        break;
                    case SimEventType.Disabled:
                        _fx.Explosion(pos);
                        _fx.Wreck(pos);
                        Haptics.Pulse(1f);
                        _cam.Shake(0.35f);
                        _cam.Kick(1f);
                        HitStop(0.14f);
                        break;
                    case SimEventType.FinalBlowStart:
                        // The knockout: a dark red flash, then slow motion behind the timing bar
                        ScreenFlash = new Color(0.55f, 0.02f, 0f, 0.55f);
                        _showdown = new Showdown(_views[e.Robot], _views[e.Other], _fx, _cam, State.Arena.HalfSize, State.Arena);
                        break;
                    case SimEventType.FinalBlowResult:
                    {
                        var rating = (IronClash.Core.Economy.FinalBlowRating)(int)e.Amount;
                        if (AutoPlay.FinishRating > 0) rating = (IronClash.Core.Economy.FinalBlowRating)AutoPlay.FinishRating;
                        var (weapon, addOn) = KnockoutWeapon(e.Robot);
                        _showdown = null;
                        // The player's own pick of the weapon's two moves; a bot plays either, so the second can be seen before it is earned
                        int variant = e.Robot == 0
                            ? IronClash.Core.Progression.Finishers.Variant(Flow.LocalPlayer.Data.Finishers, weapon)
                            : IronClash.Core.Progression.Finishers.BotVariant(Mathf.RoundToInt(State.FightTime * 100f) + 7919 * e.Robot, weapon);
                        if (AutoPlay.FinishVariant >= 0) variant = AutoPlay.FinishVariant;
                        // A replay plays the move that was played (the player's turn-about may have moved on since)
                        if (Replaying && _replay.FinisherVariant >= 0) variant = _replay.FinisherVariant;
                        else if (_recording != null) _recording.FinisherVariant = variant;
                        if (e.Robot == 0 && rating >= IronClash.Core.Economy.FinalBlowRating.Good && !Replaying) PlayerFinisher = weapon;
                        if (AutoPlay.Requested) Debug.Log($"[AutoPlay] Finisher: robot {e.Robot} {weapon} move {variant + 1} {rating}");
                        Finisher = new Finisher(_views[e.Robot], _views[State.Loser >= 0 ? State.Loser : 1 - e.Robot], weapon, addOn, rating, _fx, _cam, State.Arena.HalfSize, variant, State.Arena)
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
        float _excitement, _gaspCooldown, _hornFree;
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
                    if (e.Hazard != HazardType.FlameVent && e.Hazard != HazardType.Hammer) GameAudio.Play(e.Hazard == HazardType.ElectricZone ? "zap" : "hazard_spikes", 0.6f, 1f, pan);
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
                    if (State.Reason == WinReason.Destroyed && Finisher != null) _endSound = true; // after the finishing move
                    else EndSound();
                    break;
            }
        }

        /// <summary>A wreck back in the fight is drawn new: lost plates, wheels and shields are back.</summary>
        void Redraw(int slot)
        {
            _repairs[slot] = State.Robots[slot].Repairs;
            Destroy(_views[slot].gameObject);
            _views[slot] = RobotView.Create(State.Robots[slot], CornerOf(slot), _fx, _matchRoot, Setup.PaintOf(slot));
            _views[slot].ArenaHalf = State.Arena.HalfSize;
            _views[slot].ArenaOctagon = State.Arena.Octagon;
            GroundShadow.Add(_views[slot]);
            _gone[slot] = -1f;
        }

        /// <summary>The Titan's slam: a low warning as it winds up; then the floor bursts, dust and a shockwave, the camera and
        /// the phone shake, and each robot caught takes the hit.</summary>
        void BossSlamFx(SimEvent e)
        {
            var at = Greybox.World(e.Position, 0.1f);
            float pan = GameAudio.PanOf(at, _cam.Cam);
            if (e.Other == -2)
            {
                GameAudio.Play("hazard_warning", 0.8f, 0.7f, pan);
                GameAudio.Play("fb_impact", 0.35f, 0.6f, pan);
                return;
            }
            if (e.Other == -1)
            {
                _fx.Shockwave(at, e.Amount * 2.2f, new Color(1f, 0.55f, 0.25f));
                _fx.Shockwave(at, e.Amount * 1.3f, new Color(1f, 0.85f, 0.6f));
                _fx.DustRing(at, e.Amount * 1.8f);
                _fx.Crack(at, e.Amount * 1.1f);
                _fx.Dust(at, 60);
                _fx.Sparks(at + Vector3.up * 0.4f, 30);
                _fx.Shards(at, Vector3.up, 10);
                _cam.Shake(0.7f);
                _cam.Kick(1.2f);
                HitStop(0.08f);
                GameAudio.Play("finisher_slam", 0.9f, 0.8f, pan);
                GameAudio.Play("wall_hit", 1f, 0.5f, pan);
                Haptics.Pulse(0.7f);
                _excitement = Mathf.Max(_excitement, 0.8f);
                return;
            }
            // A robot of the crew was caught
            var hit = Greybox.World(State.Robots[e.Other].Pos, 0.6f);
            _views[e.Other].Flash(1f);
            _fx.Sparks(hit, 18);
            if (e.Other == 0)
            {
                _numbers.OnEvent(new SimEvent { Type = SimEventType.WeaponHit, Robot = e.Robot, Other = 0, Amount = e.Amount, Zone = HitZone.Front }, hit);
                Haptics.Pulse(1f);
            }
        }

        /// <summary>A course gate reached: a spark burst where it stood, a bleep rising with each gate of the lap, more at a lap's end.</summary>
        void CourseGate(int passed)
        {
            int ofLap = (passed - 1) % Course.Gates.Length;
            var at = Greybox.World(Course.Gates[ofLap], 0.3f);
            bool lap = ofLap == Course.Gates.Length - 1;
            _fx.Sparks(at, lap ? 30 : 12);
            GameAudio.Play("countdown", lap ? 0.7f : 0.45f, 1.2f + 0.05f * ofLap, GameAudio.PanOf(at, _cam.Cam));
            if (lap) GameAudio.Play("ui_confirm", 0.6f);
            Haptics.Pulse(lap ? 0.3f : 0.12f);
            // How the race with the ghost stands, told where the player is looking
            float? there = Setup.Ghost?.GateAt(passed);
            GhostGap = there - Course.Clock(State);
            if (GhostGap is float gap) _numbers.Say(at, GapText(gap), gap > -0.05f ? UI.Tone.Gold : UI.Tone.Steel, 0.72f);
            OnCourseGate?.Invoke(passed);
        }

        /// <summary>How far ahead of the ghost or behind it, in words.</summary>
        public static string GapText(float gap) => Mathf.Abs(gap) < 0.05f ? UI.L.T("trials.ghost.level")
            : UI.L.T(gap > 0f ? "trials.ghost.ahead" : "trials.ghost.behind", Mathf.Abs(gap).ToString("0.0"));

        /// <summary>A hit on the course: three seconds gone.</summary>
        void CourseHit(bool dummy)
        {
            GameAudio.Play("zap", 0.6f, 0.8f);
            Haptics.Pulse(0.5f);
            OnCourseHit?.Invoke(dummy);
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
                bool touching = State.Arena.EdgeDistance(r.Pos) >= limit; // the octagon's corner walls too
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
