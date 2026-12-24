using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IronClash.Client.Flow;
using IronClash.Client.UI.Screens;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Unattended run for checks and soak tests. Launch the player with:
    ///   IronClash.exe -autoplay -shotdir C:\path\to\shots [-matches 3] [-screensshot] [-boss] [-team] [-weak] [-uikitshot] [-wearshot robot_id] [-fitshot robot_id[-rear][-n]] [-paintshot] [-training] [-connect host:port [-joincancel] [-room create:CODE or join:CODE]] [-robot n] [-profile name] [-netlag ms] [-netloss percent] [-touchui] [-pause]
    /// It uses its own throwaway profile, optionally photographs every menu screen, then plays AI against AI through the
    /// real flow (versus intro, battle, results), saves screenshots at key moments, logs each result and quits.
    /// </summary>
    public sealed class AutoPlay : MonoBehaviour
    {
        GameFlow _flow;
        string _dir;
        int _matchesLeft;
        int _matchIndex;
        float _overTimer;
        float _kitWait;
        string _kitShot, _joinStatus;
        int _cancels, _finishShots, _everyShots, _standoffShots, _traitShots;
        /// <summary>Weapon traits that went off this match (logged with the result), and the session they are counted on.</summary>
        readonly System.Collections.Generic.SortedDictionary<string, int> _traits = new System.Collections.Generic.SortedDictionary<string, int>();
        PracticeSession _countingOn;
        float _cutFrom = -1f;
        bool _shotCut, _shotFoeCut;
        float _resultsFor, _statsAt;
        bool _readied;
        float _readyWait;
        GameObject _kit;
        bool _fxShots, _lookShots;
        bool _shotFight, _shotLate, _shotFinal, _shotResult, _shotCount, _shotGo, _shotRating, _shotVersus, _shotStats, _shotPose;
        /// <summary>-replay: 0 not yet, 1 watching, 2 done; the fight's end to compare the replay's with; the next photograph.</summary>
        int _replayStage, _replayShots;
        /// <summary>-spar: the sparring dummy's tell photographed (a few times, apart).</summary>
        int _sparShots;
        float _sparShotAt = -10f;
        float _replayFor;
        string _replayEnd;
        float _matchTime, _versusTime;
        bool _matchStarted, _begun;
        bool _shotLeft;
        // -rumble: pictures at fixed moments of a Scrap Rumble (the landing spot, the drop, the crowd, the pits) and when the player is out
        static readonly (float at, string name)[] RumbleShots = { (10.6f, "r1_spot"), (12.25f, "r2_drop"), (12.7f, "r3_landed"), (40f, "r4_crowd"), (70f, "r5_more"), (100f, "r6_pits"), (125f, "r7_late") };
        int _rumbleShot;
        // -hill: pictures of a King of the Hill fight (the start, the ring held and fought over, the ring moving, late on),
        // when the player is wrecked and once they are back
        static readonly (float at, string name)[] HillShots = { (2f, "h1_start"), (14f, "h2_fight"), (36.5f, "h3_moving"), (60f, "h4_later"), (100f, "h5_more"), (150f, "h6_late") };
        int _hillShot, _hillWreckStep;
        // -bestof: each round's countdown (from round 2) and end, as s2_countdown.png, s1_round_end.png and so on
        int _seriesShot;
        float _roundOver;
        bool _hillLogged;
        // -trials: each skill trial in turn, to its result (README 7j)
        bool _trialMid;
        // -push: pictures of a Push Out fight (the start, the shoving, the platform smaller, late on), when the player is
        // pushed off and once they are back
        static readonly (float at, string name)[] PushShots = { (2f, "p1_start"), (10f, "p2_shove"), (25f, "p3_fight"), (45f, "p4_later"), (70f, "p5_smaller"), (100f, "p6_late") };
        bool _shotOut;
        // -melt: pictures of a Meltdown (the start, the first glow, the first melt, later as it closes in), and the player on the melt
        static readonly (float at, string name)[] MeltShots = { (2f, "x1_start"), (13.2f, "x2_glow"), (17f, "x3_melt"), (45f, "x4_later"), (75f, "x5_smaller"), (100f, "x6_late") };
        bool _meltLogged, _shotBurn;
        // -boss: pictures of a Boss Brawl (the start, the fight later on), a slam winding up, the Titan enraged
        static readonly (float at, string name)[] BossShots = { (2f, "b1_start"), (30f, "b2_fight"), (70f, "b3_later"), (110f, "b4_late") };
        bool _bossLogged, _shotSlam, _shotRage;
        // -team: pictures of a Team Brawl: the start and later on, the first robot down on each side, a rescue under way, the player down and got running
        static readonly (float at, string name)[] TeamShots = { (2f, "t1_start"), (25f, "t2_fight"), (60f, "t3_later"), (100f, "t4_late") };
        readonly HashSet<string> _teamSeen = new HashSet<string>();
        bool _teamLogged;
        float _weakAt;

        /// <summary>A Team Brawl moment, photographed the first time it comes in each match.</summary>
        void TeamMoment(string name, bool now)
        {
            if (now && _teamSeen.Add(name)) Shot(name);
        }
        /// <summary>Spectating after a rumble knock-out: 0 not yet, then screenshot, next robot, screenshot, (-leaveout) leave.</summary>
        int _specStep;
        float _leftFor;

        // Menu tour: (screen to open, file name)
        readonly Queue<(Action open, string name)> _tour = new Queue<(Action, string)>();
        float _tourWait;
        bool _touring;

        /// <summary>-finishrating n plays every Final Blow as that rating (2 Missed ... 5 Perfect are 1..4; 0 = as earned).</summary>
        public static int FinishRating { get; private set; }
        /// <summary>-finishweapon X: the finishing move of weapon X (a WeaponType name), whatever scored the knockout.</summary>
        public static string FinishWeapon { get; private set; }
        /// <summary>-finishvariant n: every finishing move as the weapon's first (0) or second (1) move; -1 (unset) as picked or earned.</summary>
        public static int FinishVariant { get; private set; } = -1;

        /// <summary>-rejoin: keep the last run's profile and go back into its online match.</summary>
        public static bool Rejoin => Has("-rejoin");
        /// <summary>-keepprofile: play on with the autoplay profile as it lies on disk (to try damaged saves).</summary>
        public static bool KeepProfile => Rejoin || Has("-keepprofile");
        /// <summary>-newplayer: start with what a released game gives (Bolt and two add-ons), not the whole roster.</summary>
        public static bool NewPlayer => Has("-newplayer");
        /// <summary>-netcut a:b cuts the connection for b seconds, a seconds into the fight.</summary>
        public static bool CutsLink => Has("-netcut");

        /// <summary>Never on a phone with the store build: there, other apps could pass launch arguments.</summary>
        public static bool Requested => (Debug.isDebugBuild || !Application.isMobilePlatform) && Environment.GetCommandLineArgs().Contains("-autoplay");

        /// <summary>Every goal of a Circuit event met.</summary>
        static IronClash.Core.Matchmaking.CircuitOutcome PerfectCircuit(IronClash.Core.Matchmaking.CircuitEvent e) => new IronClash.Core.Matchmaking.CircuitOutcome
        {
            Won = true, Reason = WinReason.Destroyed, HealthLeft = 1f, FightSeconds = 30f, Place = 1, Knockouts = 3, ReachedTarget = true,
        };

        /// <summary>
        /// -circuit: the Circuit fight to play: -circuitevent (id) when given, opened first by winning every fight before it in
        /// full; otherwise the next one with stars to win.
        /// </summary>
        static IronClash.Core.Matchmaking.CircuitEvent CircuitPick()
        {
            var c = LocalPlayer.Data.Circuit;
            var want = IronClash.Core.Matchmaking.Circuit.Get(Arg("-circuitevent", ""));
            if (want == null) return IronClash.Core.Matchmaking.Circuit.Next(c) ?? IronClash.Core.Matchmaking.Circuit.At(0, 0);
            foreach (var e in IronClash.Core.Matchmaking.Circuit.Events)
            {
                if (e == want || IronClash.Core.Matchmaking.Circuit.Open(c, want)) break;
                IronClash.Core.Matchmaking.Circuit.Record(c, e.Id, PerfectCircuit(e));
            }
            LocalPlayer.Save();
            return want;
        }

        public static bool Has(string flag) => Environment.GetCommandLineArgs().Contains(flag);

        /// <summary>-reflect probe|none|sky: what the robots' metal reflects (ArenaView.CaptureReflections), to compare.
        /// Read at start-up, before the menus' lighting is set.</summary>
        public static ArenaView.Reflections ReflectArg =>
            Requested && Enum.TryParse(Arg("-reflect", ""), true, out ArenaView.Reflections r) ? r : ArenaView.Reflections.Probe;

        /// <summary>Moves the game's clock to the next <paramref name="weekday"/> (0 Monday; today if it is one) at an hour (UTC).</summary>
        static void ShiftTo(int weekday, int hour)
        {
            long real = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long day = IronClash.Core.Economy.DailyRewards.Day(real);
            int ahead = ((weekday - IronClash.Core.Matchmaking.EventCalendar.Weekday(day)) % 7 + 7) % 7;
            LocalPlayer.ClockShift = (day + ahead) * IronClash.Core.Economy.DailyRewards.SecondsPerDay + hour * 3600L - real;
            // Seen today: days skipped on the clock are not days away (no welcome-back gift over the shots)
            var seen = LocalPlayer.Data.Welcome;
            seen.LastSeenDay = Math.Max(seen.LastSeenDay, IronClash.Core.Economy.DailyRewards.Day(LocalPlayer.Now));
        }

        /// <summary>The weekend running now, <paramref name="goals"/> goals in (the points half way to the next; all five win the flag).</summary>
        static void SetWeekend(int goals)
        {
            var e = IronClash.Core.Matchmaking.Weekend.Now(LocalPlayer.Now);
            var w = LocalPlayer.WeekendNow;
            int[] g = e.Goals;
            w.Paid = goals;
            w.Points = goals >= g.Length ? g[g.Length - 1] + g[0] : (g[goals - 1] + g[goals]) / 2;
            if (goals >= g.Length && !w.Flags.Contains(e.FlagId)) { w.Flags.Add(e.FlagId); w.FlagWeek = w.Week; }
        }

        /// <summary>Two runs side by side (an online match) need a profile each.</summary>
        public static string ProfileFile => $"player-autoplay{Arg("-profile", "")}.json";

        public static string EventsFile => $"autoplay-events{Arg("-profile", "")}.jsonl";

        /// <summary>-tuning: try these balance numbers (a run without it uses the built-in ones).</summary>
        public static string TuningPath => Requested ? Arg("-tuning", null) : null;

        /// <summary>-accounts http://127.0.0.1:port: logs in through the test account service (Tools/login_check.py) in place of
        /// Unity's, as -facebook id:Name, whom nobody asks.</summary>
        /// <summary>-ads good (or none, fail, stuck, silent, late): how the stand-in ads behave. No ads without it.</summary>
        public static string AdsLike => Requested ? Arg("-ads", null) : null;
        public static string AccountsHost => Requested ? Arg("-accounts", null) : null;
        public static string FakeFacebook => Arg("-facebook", "test:Sam Rivers");

        internal static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        public void Init(GameFlow flow)
        {
            _flow = flow;
            FinishRating = int.TryParse(Arg("-finishrating", "0"), out int fr) ? fr : 0;
            FinishWeapon = Arg("-finishweapon", null);
            FinishVariant = int.TryParse(Arg("-finishvariant", "-1"), out int fv) ? Mathf.Clamp(fv, -1, 1) : -1;
            // Unattended runs must not pause when the window loses focus (a desktop player pauses by default).
            Application.runInBackground = true;
            PlayerInput.ForceTouchUi = Has("-touchui");
            PracticeSession.PitDive = Has("-pitdive");
            // -quality 0..2: this run's graphics level; -perf: measure each match (with -uncapped, as fast as the machine can draw)
            if (int.TryParse(Arg("-quality", ""), out int quality)) GameSettings.ForceQuality(quality);
            if (Has("-perf")) _perf = PerfMeter.Create(transform);
            if (Has("-uncapped")) GameSettings.Uncap();
            _dir = Arg("-shotdir", Path.Combine(Application.persistentDataPath, "autoplay"));
            Directory.CreateDirectory(_dir);
            _matchesLeft = int.TryParse(Arg("-matches", "1"), out var n) ? n : 1;
            // -days n: the game's clock runs n days ahead (or behind), to play a weekend event on a weekday
            if (int.TryParse(Arg("-days", ""), out int days)) LocalPlayer.ClockShift = days * IronClash.Core.Economy.DailyRewards.SecondsPerDay;
            // -sitout: the player's robot stands still (a sure knock-out, to check spectating and leaving a rumble)
            _flow.Autopilot = Has("-sitout") ? null : () => new BotBrain(0, BotDifficulty.Hard, (uint)(_matchIndex + 99));

            // -tutorial: play the First Fight and the name screen like a new player; otherwise skip straight to Home
            _tutorial = Has("-tutorial");
            if (!_tutorial)
            {
                LocalPlayer.Data.TutorialDone = true;
                LocalPlayer.Data.Name = Arg("-name", "Autoplay");
                LocalPlayer.Save();
            }

            if (Has("-uikitshot")) { _kit = UI.UiKitPreview.Build(); _kitWait = 1.2f; _kitShot = "uikit.png"; }
            else if (Has("-wearshot")) { _kit = WearPreview.Build(Arg("-wearshot", "brawler_bolt")); _kitWait = 1.5f; _kitShot = "wear.png"; }
            else if (Has("-fitshot")) { string who = Arg("-fitshot", "brawler_bolt"); _kit = FitPreview.Build(who); _kitWait = 2f; _kitShot = "fit_" + who + ".png"; }
            else if (Has("-sawshot")) { _kit = SawPreview.Build(Arg("-sawshot", "")); _kitWait = 2f; _kitShot = "saw_0.png"; }
            else if (Has("-coloursheet")) { string place = Arg("-coloursheet", "garage"); _kit = ColourPreview.Build(place); _kitWait = 2f; _kitShot = $"colours_{place}_red.png"; }
            else if (Has("-portraits")) { _kit = PortraitShots.Build(_dir); _kitWait = 1f; _kitShot = "portraits_done.png"; }
            else if (Has("-fxsheet")) { _kit = FxPreview.Build(_dir); _kitWait = float.MaxValue; _kitShot = "fx.png"; }
            else if (Has("-paintshot")) { _kit = PaintPreview.Build(); _kitWait = 1.5f; _kitShot = "paint.png"; }
            else if (Has("-reachshot"))
            {
                string page = Arg("-reachshot", "base");
                if (page.StartsWith("-")) page = "base";
                _kit = ReachPreview.Build(page); _kitWait = 1.5f; _kitShot = "reach_" + page + ".png";
            }
            if (Has("-reducemotion")) UI.UiMotion.ForceReduced = true;
            GameSettings.ForceColourBlind = Has("-colourblind"); // the colour-blind friendly corner colours, this run only
            if (Has("-motionshot")) StartCoroutine(MotionShots());
            if (Has("-padnav")) StartCoroutine(PadShots());
            if (Has("-do")) StartCoroutine(Do(Arg("-do", "")));
            if (Has("-screensshot"))
            {
                // Something to show in every screen: a damaged robot, one in repair, a duplicate add-on, daily rewards waiting
                var d = LocalPlayer.Data;
                d.Robots.Find(x => x.DefId == "striker_dart").Condition = 0.55f;
                var riveter = d.Robots.Find(x => x.DefId == "brawler_riveter");
                riveter.Condition = 0.3f;
                LocalPlayer.StartRepair(riveter);
                LocalPlayer.GiveAddOn("blade_t0"); // two free Spinning Blades to fuse
                LocalPlayer.GiveAddOn("blade_t0");
                LocalPlayer.Grant(IronClash.Core.Economy.Currency.WeaponCores, 2, "test");
                var bolt = d.Robots.Find(x => x.DefId == "brawler_bolt"); // a paint job to see in the garage and in battle
                bolt.Paint.SecondaryColor = 0xC9A227FF;
                if (!Has("-plain")) bolt.Paint.FinishId = "metallic";
                if (!Has("-plain")) bolt.Paint.PatternId = "flames";
                bolt.Paint.AccentColor = 0x121315FF;
                bolt.Paint.NumberPlate = "07";
                bolt.Paint.DecalIds = new[] { "skull", "bolt", "crown" };
                // Worn parts on the Dart (the workshop's area repairs, the parts screen) and some spare parts
                var dart = d.Robots.Find(x => x.DefId == "striker_dart");
                LocalPlayer.PartIn(dart, PartSlot.Weapon).Wear = 0.48f;
                LocalPlayer.PartIn(dart, PartSlot.Drive).Wear = 0.82f;
                LocalPlayer.PartIn(dart, PartSlot.Armour).Wear = 0.21f;
                void Spare(string id, int level, float wear, uint colour) => d.Parts.Add(new IronClash.Core.Progression.PartInstance { InstanceId = $"p_tour_{d.Parts.Count}", DefId = id, Level = level, Wear = wear, Colour = colour, Used = wear > 0f });
                Spare("claw_coils_t1", 1, 0f, 0xC9A227FF);
                Spare("lance_spring_t2", 0, 0.3f, 0x3A6EA5FF);
                Spare("sprint_gearbox_t1", 2, 0.55f, 0xB33A3AFF);
                Spare("capacitor_t2", 0, 0f, 0x8A9099FF);
                Spare("light_plating_t3", 1, 0.8f, 0x2E8B57FF);
                // A few rivals met: some beaten (bounty paid), one who won last time and wants a rematch
                void Met(string id, int w, int l, int dr) => d.Rivals.Add(new IronClash.Core.Matchmaking.RivalRecord { Id = id, Wins = w, Losses = l, Draws = dr, BountyPaid = w > 0 });
                Met("ironjaw", 2, 1, 0);
                Met("sparky", 0, 2, 0);
                Met("brick", 1, 0, 1);
                Met("volta", 3, 2, 0);
                Met("coil", 0, 1, 0);
                d.Nemesis = "sparky";
                LocalPlayer.Save();

                var r = _flow.Router;
                _tour.Enqueue((() => { }, "screen_home"));
                _tour.Enqueue((() => r.Push(new ModeSelectScreen()), "screen_mode"));
                _tour.Enqueue((() => r.Push(new ModeSelectScreen(brawls: true)), "screen_mode_brawls"));
                _tour.Enqueue((() => r.Push(new PracticeSetupScreen(false)), "screen_practice"));
                _tour.Enqueue((() => r.Push(new PracticeSetupScreen(true)), "screen_practice_dummy"));
                _tour.Enqueue((() => r.Push(new PracticeSetupScreen(false)), null));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new GauntletScreen()); }, "screen_gauntlet"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new CircuitScreen()); }, "screen_circuit"));
                _tour.Enqueue((() =>
                {
                    // Some stars won: the first league all but done, the second open, one league prize paid
                    var c = LocalPlayer.Data.Circuit;
                    for (int i = 0; i < 4; i++) IronClash.Core.Matchmaking.Circuit.Record(c, IronClash.Core.Matchmaking.Circuit.At(0, i).Id, PerfectCircuit(IronClash.Core.Matchmaking.Circuit.At(0, i)));
                    IronClash.Core.Matchmaking.Circuit.Record(c, IronClash.Core.Matchmaking.Circuit.At(0, 4).Id, new IronClash.Core.Matchmaking.CircuitOutcome { Place = 2, Knockouts = 1 });
                    LocalPlayer.Save();
                    r.Reset(new HomeScreen());
                    r.Push(new CircuitScreen());
                }, "screen_circuit_stars"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new CircuitScreen(1)); }, "screen_circuit_league2"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new CircuitScreen(3)); }, "screen_circuit_shut"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ModeSelectScreen()); }, "screen_mode_circuit"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new JoinScreen()); }, "screen_join"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new FriendlyScreen()); }, "screen_friendly"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new GarageScreen()); }, "screen_garage"));
                // Bolt with its blade, which goes on the back, and the picker, which leaves out what a robot has no version of
                _tour.Enqueue((() =>
                {
                    var bolt = LocalPlayer.Data.Robots.Find(x => x.DefId == "brawler_bolt");
                    LocalPlayer.Fit(bolt, new List<IronClash.Core.Progression.AddOnInstance> { LocalPlayer.Data.AddOns.Find(a => a.DefId == "blade_t0"), LocalPlayer.Data.AddOns.Find(a => a.DefId == "shield_wrap_t0") });
                    r.Reset(new HomeScreen());
                    r.Push(new GarageScreen());
                }, "screen_garage_rear"));
                _tour.Enqueue((() => Press("Slot0"), "screen_garage_picker"));
                foreach (var id in new[] { "jugg_anvil", "ripper_roborage" })
                {
                    _tour.Enqueue((() =>
                    {
                        LocalPlayer.Select(LocalPlayer.Data.Robots.Find(x => x.DefId == id));
                        r.Reset(new HomeScreen());
                        r.Push(new GarageScreen());
                    }, null));
                    _tour.Enqueue((() => Press("Slot0"), "screen_garage_picker_" + id));
                }
                _tour.Enqueue((() => LocalPlayer.Select(LocalPlayer.Data.Robots.Find(x => x.DefId == "brawler_bolt")), null));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new GarageScreen()); }, null));
                for (int t = 0; t < 5; t++)
                {
                    int tab = t;
                    _tour.Enqueue((() => (r.Current as GarageScreen)?.ShowPaint(tab), "screen_paint" + tab));
                }
                _tour.Enqueue((() => _flow.Showcase.PlayPose("rearup"), "screen_paint_pose_play"));
                _tour.Enqueue((() =>
                {
                    // the robot mastered: both mastery finishes open, chrome on
                    Mastered(LocalPlayer.SelectedRobot.DefId, IronClash.Core.Progression.Mastery.MaxRank);
                    LocalPlayer.SelectedRobot.Paint.FinishId = "chrome";
                    (r.Current as GarageScreen)?.ShowPaint(0);
                }, "screen_paint0_mastered"));
                _tour.Enqueue((() =>
                {
                    // and back to a new robot's paint, with the mastery taken off again
                    LocalPlayer.Data.Mastery.Clear();
                    LocalPlayer.SelectedRobot.Paint.FinishId = "metallic";
                    (r.Current as GarageScreen)?.ShowPaint(0);
                }, "screen_paint0_after"));
                _tour.Enqueue((() =>
                {
                    // the free flair on, so the garage shows the underglow and the trail
                    var paint = LocalPlayer.SelectedRobot.Paint ??= new IronClash.Core.Progression.Customisation();
                    paint.GlowId = "amber";
                    paint.TrailId = "dust";
                    _flow.Showcase.Hide();
                    r.Reset(new HomeScreen());
                    r.Push(new GarageScreen());
                    (r.Current as GarageScreen)?.ShowPaint(5);
                }, "screen_paint5"));
                _tour.Enqueue((() =>
                {
                    // the free chequered flag on
                    LocalPlayer.SelectedRobot.Paint.FlagId = "chequered";
                    (r.Current as GarageScreen)?.ShowPaint(6);
                }, "screen_paint6"));
                _tour.Enqueue((() => r.Push(new SettingsScreen()), "screen_settings"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new SettingsScreen(2)); }, "screen_settings_access"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new SettingsScreen(1)); }, "screen_settings_controls"));
                _tour.Enqueue((() => r.Push(new ControlLayoutScreen()), "screen_controls_layout"));
                // A moved button, then put back at once: these are the device's own settings
                _tour.Enqueue((() => { GameSettings.SetButtonAt(PlayerInput.BoostButton, new Vector2(330f, 620f)); r.Back(); r.Push(new ControlLayoutScreen()); }, "screen_controls_moved"));
                _tour.Enqueue((() => { GameSettings.SetButtonAt(PlayerInput.BoostButton, null); r.Back(); }, "screen_settings_controls_after"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new SettingsScreen(SettingsScreen.AboutTabIndex)); }, "screen_about"));
                // -devcode <code>: unlocks the developer tools with the real code (it is not in the game) and shows them
                if (Has("-devcode"))
                {
                    _tour.Enqueue((() => Debug.Log("[AutoPlay] Developer code " + (Flow.DevMode.TryUnlock(Arg("-devcode", "")) ? "accepted" : "refused")), "screen_dev_unlock"));
                    _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new SettingsScreen(SettingsScreen.DeveloperTabIndex)); }, "screen_dev_tab"));
                    _tour.Enqueue((() => r.Notice(UI.L.T("dev.phone_title"), DeviceCheck.Report(), 28), "screen_dev_phone"));
                    _tour.Enqueue((() => { r.CloseModal(); Flow.DevMode.Overlay = true; r.Reset(new HomeScreen()); }, "screen_dev_overlay"));
                    _tour.Enqueue((() => { Flow.DevMode.Overlay = false; Flow.DevMode.Lock(); r.Reset(new HomeScreen()); }, "screen_dev_locked"));
                }
                if (Has("-lowend"))
                    _tour.Enqueue((() => { if (DeviceCheck.ShouldWarn(out var w)) r.Notice(UI.L.T("device.warning_title"), w, 30); }, "screen_device_warning"));
                if (Has("-lowend")) _tour.Enqueue((() => r.CloseModal(), "screen_device_warning_closed"));
                _tour.Enqueue((() => r.Push(new CreditsScreen()), "screen_credits"));
                _tour.Enqueue((() => { if (r.Current is CreditsScreen c) c.List.verticalNormalizedPosition = 0f; }, "screen_credits_end"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new WorkshopScreen()); }, "screen_workshop"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new InventoryScreen()); }, "screen_inventory"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new CraftingScreen()); }, "screen_crafting"));
                // Crafting, the Shop over it, two of one add-on bought there, and Back: the new pair must be on the bench
                _tour.Enqueue((() =>
                {
                    LocalPlayer.Data.AddOns.RemoveAll(x => !LocalPlayer.Data.Robots.Exists(b => b.AddOnIds != null && b.AddOnIds.Contains(x.InstanceId)));
                    r.Reset(new HomeScreen());
                    r.Push(new CraftingScreen());
                }, "screen_crafting_empty"));
                _tour.Enqueue((() => r.Push(new ShopScreen()), "screen_crafting_shop"));
                _tour.Enqueue((() => { LocalPlayer.GiveAddOn("chainsaw_t0"); LocalPlayer.GiveAddOn("chainsaw_t0"); r.Back(); }, "screen_crafting_back"));
                // The ladder of tiers: one copy short, the last step, and what is finished
                _tour.Enqueue((() => { LocalPlayer.GiveAddOn("flamer_t2"); (r.Current as CraftingScreen)?.ShowItem("flamer_t2"); }, "screen_crafting_need"));
                _tour.Enqueue((() => { LocalPlayer.GiveAddOn("shield_front_t4"); LocalPlayer.GiveAddOn("shield_front_t4"); (r.Current as CraftingScreen)?.ShowItem("shield_front_t4"); }, "screen_crafting_last"));
                _tour.Enqueue((() => { LocalPlayer.GiveAddOn("blade_t5"); (r.Current as CraftingScreen)?.ShowItem("blade_t5"); }, "screen_crafting_max"));
                // The fights after the tour want one of each again
                _tour.Enqueue((() => { foreach (var x in GameData.AllAddOns()) if (!LocalPlayer.Data.AddOns.Exists(o => o.DefId == x.Id)) LocalPlayer.GiveAddOn(x.Id); }, "screen_crafting_all"));
                _tour.Enqueue((() => { InventoryScreen.ShowTab(2); r.Push(new InventoryScreen()); }, "screen_crafting_inventory"));
                // A badly worn robot in the garage, then a blade fitted on its back: it turns to show it
                _tour.Enqueue((() =>
                {
                    var bolt = LocalPlayer.Data.Robots.Find(x => x.DefId == "brawler_bolt");
                    bolt.Condition = 0.17f;
                    LocalPlayer.Select(bolt);
                    LocalPlayer.Fit(bolt, new List<IronClash.Core.Progression.AddOnInstance> { LocalPlayer.GiveAddOn("shield_wrap_t0") });
                    r.Reset(new HomeScreen());
                    r.Push(new GarageScreen());
                }, "screen_worn"));
                _tour.Enqueue((() =>
                {
                    var bolt = LocalPlayer.SelectedRobot;
                    LocalPlayer.Fit(bolt, new List<IronClash.Core.Progression.AddOnInstance> { LocalPlayer.FittedTo(bolt)[0], LocalPlayer.GiveAddOn("blade_t0") });
                    (r.Current as GarageScreen)?.Build();
                }, "screen_worn_rear"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ShopScreen()); }, "screen_shop"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ShopScreen(ShopScreen.RobotsTab)); }, "screen_shop_robots"));
                _tour.Enqueue((() => (r.Current as ShopScreen)?.ShowRobot("jugg_bulwark"), "screen_shop_detail"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new DailyRewardsScreen()); }, "screen_daily"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); DailyRewardsScreen.ShowWeekly(true); r.Push(new DailyRewardsScreen()); DailyRewardsScreen.ShowWeekly(false); }, "screen_daily_week"));
                _tour.Enqueue((() =>
                {
                    // Eight days away with a worn robot: the crew's gift and repair (the throwaway profile pays it)
                    var d = LocalPlayer.Data;
                    d.Matches = System.Math.Max(d.Matches, IronClash.Core.Economy.WelcomeBack.MinMatches);
                    d.Welcome.LastSeenDay = IronClash.Core.Economy.DailyRewards.Day(LocalPlayer.Now) - 8;
                    LocalPlayer.SelectedRobot.Condition = 0.55f;
                    r.Reset(new HomeScreen());
                    Debug.Log($"[AutoPlay] Welcome back: gifts={d.Welcome.Gifts} condition={LocalPlayer.SelectedRobot.Condition:0.00}");
                }, "screen_welcome"));
                _tour.Enqueue((() => { r.CloseModal(); r.Reset(new HomeScreen()); r.Push(new FriendsScreen()); }, "screen_friends"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ProfileScreen()); }, "screen_profile"));
                _tour.Enqueue((() => Click("BattleStats"), "screen_profile_stats"));
                _tour.Enqueue((() => { r.CloseModal(); r.Push(new RivalsScreen()); }, "screen_rivals"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ProfileScreen()); r.Push(new FinishersScreen()); }, "screen_finishers"));
                _tour.Enqueue((() =>
                {
                    // Some Final Blows landed: two second moves earned (one picked), one on its way
                    var f = LocalPlayer.Data.Finishers;
                    IronClash.Core.Progression.Finishers.Of(f, IronClash.Core.Data.WeaponType.SledgeHammer).Landed = 6;
                    var saw = IronClash.Core.Progression.Finishers.Of(f, IronClash.Core.Data.WeaponType.Chainsaw);
                    saw.Landed = 12;
                    saw.Pick = IronClash.Core.Progression.FinisherPick.Second;
                    IronClash.Core.Progression.Finishers.Of(f, IronClash.Core.Data.WeaponType.Wedge).Landed = 3;
                    r.Reset(new HomeScreen());
                    r.Push(new FinishersScreen());
                }, "screen_finishers_some"));
                // The events calendar, and the spotlight brawl on Choose a mode
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ModeSelectScreen()); r.Push(new CalendarScreen()); }, "screen_calendar"));
                // Weekend events (README 7k), the clock moved to the day wanted: a Wednesday (the next one coming), a Saturday
                // three goals in (Home's badge too), a Sunday with every goal and the flag won; then the clock and the flags back
                long clock = LocalPlayer.ClockShift;
                var flagsBefore = new List<string>(LocalPlayer.Data.Weekend.Flags);
                _tour.Enqueue((() => { ShiftTo(2, 12); r.Reset(new HomeScreen()); r.Push(new WeekendScreen()); }, "screen_weekend_soon"));
                _tour.Enqueue((() => { ShiftTo(5, 15); SetWeekend(3); r.Reset(new HomeScreen()); }, "screen_home_weekend"));
                _tour.Enqueue((() => r.Push(new WeekendScreen()), "screen_weekend_live"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ModeSelectScreen()); r.Push(new CalendarScreen()); }, "screen_calendar_weekend"));
                _tour.Enqueue((() => { ShiftTo(6, 20); SetWeekend(5); r.Reset(new HomeScreen()); r.Push(new WeekendScreen()); }, "screen_weekend_done"));
                _tour.Enqueue((() =>
                {
                    LocalPlayer.ClockShift = clock;
                    LocalPlayer.Data.Weekend.Flags = flagsBefore;
                    LocalPlayer.Data.Weekend.Week = -1;
                    LocalPlayer.Data.Weekend.FlagWeek = -1;
                    r.Reset(new HomeScreen());
                }, null));
                // Skill trials: none played, then some medals won; a result with medals paid and one with none
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ModeSelectScreen()); r.Push(new TrialsScreen(0)); }, "screen_trials"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ModeSelectScreen()); r.Push(new TrialsScreen(1)); }, "screen_trials_courses"));
                _tour.Enqueue((() =>
                {
                    var tr = LocalPlayer.Data.Trials;
                    tr.Clear();
                    tr.Add(new IronClash.Core.Progression.TrialRecord { Id = "dodge", Best = 15, Medal = 3 });
                    tr.Add(new IronClash.Core.Progression.TrialRecord { Id = "punish", Best = 3, Medal = 1 });
                    r.Reset(new HomeScreen());
                    r.Push(new ModeSelectScreen());
                    r.Push(new TrialsScreen(0));
                }, "screen_trials_some"));
                _tour.Enqueue((() =>
                {
                    var t = IronClash.Core.Progression.Trials.Get("damage");
                    var res = new IronClash.Core.Progression.TrialResult { Id = "damage", Score = 1834, Targets = new[] { 940, 1410, 1790 },
                        Medal = IronClash.Core.Progression.Medal.Gold, NewBest = true, Best = 1834 };
                    for (int i = 0; i < 3; i++) res.NewMedals.Add(((IronClash.Core.Progression.Medal)(i + 1), IronClash.Core.Progression.Trials.MedalRewards[i]));
                    r.Reset(new HomeScreen());
                    r.Push(new TrialResultScreen(res, t));
                }, "screen_trial_result_gold"));
                _tour.Enqueue((() =>
                {
                    var t = IronClash.Core.Progression.Trials.Get("punish");
                    var res = new IronClash.Core.Progression.TrialResult { Id = "punish", Score = 1, Targets = t.Targets, Medal = IronClash.Core.Progression.Medal.None, Best = 3 };
                    r.Reset(new HomeScreen());
                    r.Push(new TrialResultScreen(res, t));
                }, "screen_trial_result_none"));
                _tour.Enqueue((() => { LocalPlayer.Data.Trials.Clear(); r.Reset(new HomeScreen()); r.Push(new ModeSelectScreen()); r.Push(new PracticeSetupScreen(true)); }, "screen_practice_trials"));
                // The inbox: the crew chief's welcome, what's new and the week's brief, two rivals' letters
                _tour.Enqueue((() =>
                {
                    var d = LocalPlayer.Data;
                    long now = LocalPlayer.Now, week = IronClash.Core.Matchmaking.Gauntlet.Week(now);
                    d.InboxSent.Clear();
                    d.Inbox.Clear();
                    IronClash.Core.Progression.Inbox.Send(d.Inbox, d.InboxSent, IronClash.Core.Progression.Inbox.Welcome(now - 3 * 86400));
                    IronClash.Core.Progression.Inbox.Send(d.Inbox, d.InboxSent, IronClash.Core.Progression.Inbox.News(now - 2 * 86400));
                    IronClash.Core.Progression.Inbox.Send(d.Inbox, d.InboxSent, IronClash.Core.Progression.Inbox.Rival("torque", true, "brawler_bolt", now - 86400));
                    IronClash.Core.Progression.Inbox.Send(d.Inbox, d.InboxSent, IronClash.Core.Progression.Inbox.Week(week, IronClash.Core.Combat.BossBrawl.WeeksTitan(now).Id, now));
                    IronClash.Core.Progression.Inbox.Send(d.Inbox, d.InboxSent, IronClash.Core.Progression.Inbox.Rival("hal", false, "brawler_bolt", now));
                    r.Reset(new HomeScreen());
                }, "screen_home_inbox"));
                _tour.Enqueue((() => r.Push(new InboxScreen()), "screen_inbox"));
                _tour.Enqueue((() => { r.Back(); r.Push(new InboxScreen("week." + IronClash.Core.Matchmaking.Gauntlet.Week(LocalPlayer.Now))); }, "screen_inbox_week"));
                _tour.Enqueue((() => Click("ClaimLetter"), "screen_inbox_claimed"));
                _tour.Enqueue((() => { r.Back(); r.Push(new InboxScreen("news." + IronClash.Core.Progression.Inbox.NewsEdition)); }, "screen_inbox_news"));
                _tour.Enqueue((() => { r.Back(); r.Push(new InboxScreen("welcome")); }, "screen_inbox_welcome"));
                _tour.Enqueue((() => { r.Back(); r.Push(new InboxScreen("rival.torque.won")); }, "screen_inbox_rival_won"));
                // The Collection book (the tour's player owns every robot: that set is whole, both its prizes waiting)
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ProfileScreen()); }, "screen_profile_collection"));
                _tour.Enqueue((() => r.Push(new CollectionScreen(0)), "screen_collection"));
                _tour.Enqueue((() => Click("Claim_robots.half"), "screen_collection_claimed"));
                _tour.Enqueue((() => { r.Back(); r.Push(new CollectionScreen(5)); }, "screen_collection_moves"));
                _tour.Enqueue((() => { r.Back(); r.Push(new CollectionScreen(4)); }, "screen_collection_horns"));
                _tour.Enqueue((() => { r.Back(); r.Push(new CollectionScreen(1)); }, "screen_collection_glows"));
                _tour.Enqueue((() => { r.Back(); r.Push(new CollectionScreen(3)); }, "screen_collection_flags"));
                // The Titan trophies: two won (in colour), the rest still greyed
                _tour.Enqueue((() =>
                {
                    var won = LocalPlayer.Data.Trophies;
                    foreach (var id in new[] { "brawler_bolt", "jugg_anvil" }) if (!won.Contains(id)) won.Add(id);
                    r.Back();
                    r.Push(new CollectionScreen(6));
                }, "screen_collection_trophies"));
                _tour.Enqueue((() => { LocalPlayer.Data.Finishers.Clear(); r.Reset(new HomeScreen()); r.Push(new GarageScreen()); Click("Best"); }, "screen_garage_best"));
                _tour.Enqueue((() => Click("Set1"), "screen_garage_set2"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new PartsScreen(dart)); }, "screen_parts"));
                _tour.Enqueue((() => Click("Swap"), "screen_parts_pick"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new PartsGarageScreen()); }, "screen_parts_garage"));
                _tour.Enqueue((() => Click("Offer"), "screen_parts_garage_detail"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); MarketScreen.ShowTab(0); r.Push(new MarketScreen()); }, "screen_market_new"));
                _tour.Enqueue((() => Click("Tab1"), "screen_market_used"));
                _tour.Enqueue((() => Click("L0"), "screen_market_detail"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); MarketScreen.ShowTab(2); r.Push(new MarketScreen()); }, "screen_market_sell"));
                _tour.Enqueue((() => Click("L0"), "screen_market_price"));
                _tour.Enqueue((() =>
                {
                    var spare = LocalPlayer.LooseParts().Find(p => p.DefId == "sprint_gearbox_t1");
                    var l = LocalPlayer.Draft(IronClash.Core.Economy.ItemKind.Part, spare.InstanceId);
                    LocalPlayer.Sell(l, IronClash.Core.Economy.Market.Value(l));
                    r.Reset(new HomeScreen());
                    MarketScreen.ShowTab(3);
                    r.Push(new MarketScreen());
                }, "screen_market_mine"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); InventoryScreen.ShowTab(1); r.Push(new InventoryScreen()); }, "screen_inventory_parts"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new GarageScreen()); }, "screen_garage_after"));
                // The lists when they are full: every robot damaged, three of every add-on and some of the higher tiers
                void Press(string button) => GameObject.Find(button).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                _tour.Enqueue((() =>
                {
                    foreach (var robot in d.Robots) robot.Condition = Mathf.Min(robot.Condition, 0.6f);
                    for (int t = 0; t < 3; t++)
                        foreach (var a in GameData.AllAddOns((Tier)t)) for (int n = 0; n < 3; n++) d.AddOns.Add(new IronClash.Core.Progression.AddOnInstance { InstanceId = $"a_{a.Id}_{9000 + d.AddOns.Count}", DefId = a.Id });
                    LocalPlayer.Save();
                    r.Reset(new HomeScreen());
                    r.Push(new WorkshopScreen());
                }, "full_workshop"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); InventoryScreen.ShowTab(2); r.Push(new InventoryScreen()); }, "full_inventory"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new CraftingScreen()); }, "full_crafting"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new GarageScreen()); Press("Slot0"); }, "full_picker"));
                _tour.Enqueue((() => { foreach (var robot in d.Robots) robot.Condition = 1f; r.Reset(new HomeScreen()); }, null));
                // -only trials,mode_: just the pictures whose names contain one of these
                if (Has("-only"))
                {
                    var wanted = Arg("-only", "").Split(',');
                    var all = _tour.ToArray();
                    _tour.Clear();
                    _tour.Enqueue((() => { }, null)); // the first step is already open when the tour starts
                    foreach (var step in all)
                        if (step.name != null && Array.Exists(wanted, w => w.Length > 0 && step.name.Contains(w))) _tour.Enqueue(step);
                }
                _touring = true;
                _tourWait = 1.5f;
            }
        }

        PerfMeter _perf;
        int _pauseStep;
        float _pauseTime, _pauseAt;
        bool _perfListed, _perfParts;
        bool _tutorial;
        float _tutTime;
        int _tutShots;

        /// <summary>Waits through the splash; with -tutorial plays the First Fight (photographing the coach) and names the player.</summary>
        bool Onboarding()
        {
            var current = _flow.Router.Current;
            if (_flow.Tutorial)
            {
                _tutTime += Time.deltaTime;
                float[] at = { 2.5f, 9f, 18f, 30f };
                if (_tutShots < at.Length && _tutTime > at[_tutShots]) Capture(Path.Combine(_dir, $"tutorial_{++_tutShots}.png"));
                return true;
            }
            if (current is SplashScreen) return true;
            if (current is NameScreen)
            {
                _tutTime += Time.deltaTime;
                if (_tutShots < 5) { _tutTime = 0f; _tutShots = 5; return true; }
                if (_tutTime > 1.2f && _tutShots == 5) { Capture(Path.Combine(_dir, "tutorial_name.png")); _tutShots = 6; }
                if (_tutTime > 1.8f) { Stats.Track("named"); LocalPlayer.Data.Name = Arg("-name", "Autoplay"); LocalPlayer.Save(); _flow.Router.Reset(new HomeScreen()); GuideTour(); }
                return true;
            }
            return false;
        }

        bool _lastTour;

        /// <summary>After a new player's first match: the robot they are given, then one they buy.</summary>
        void RobotTour()
        {
            void Press(string button) => GameObject.Find(button).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            void Report() => Debug.Log($"[AutoPlay] Robots: {string.Join(",", LocalPlayer.Data.Robots.Select(x => x.DefId))} selected={LocalPlayer.SelectedRobot.DefId} coins={LocalPlayer.Balance(IronClash.Core.Economy.Currency.Coins)}");
            var r = _flow.Router;
            _flow.ToHome();
            _tour.Enqueue((() => { }, null));
            _tour.Enqueue((() => { }, "robot_1_given"));
            _tour.Enqueue((() => { Press("UseRobot"); Report(); }, "robot_2_garage"));
            _tour.Enqueue((() => Press("Locked0"), "robot_3_shop"));
            _tour.Enqueue((() => { LocalPlayer.Grant(IronClash.Core.Economy.Currency.Coins, 400, "test"); Press("Offer2/Buy"); }, "robot_4_confirm"));
            _tour.Enqueue((() => Press("Yes"), "robot_5_bought"));
            _tour.Enqueue((() => { }, "robot_6_shown"));
            _tour.Enqueue((() => { Press("LaterRobot"); Report(); }, "robot_7_shop"));
            _tour.Enqueue((() => { r.Back(); }, "robot_8_garage"));
            // Test builds can begin again as a new player
            _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new SettingsScreen(SettingsScreen.AccountTabIndex)); }, "robot_9_settings"));
            _tour.Enqueue((() => Press("Act3"), "robot_10_confirm")); // (tag, Google, Facebook, start over)
            _tour.Enqueue((() => { Press("Yes"); Report(); }, "robot_11_startover"));
            _tour.Enqueue((() => { }, null));
            _touring = _lastTour = true;
            _tourWait = 2.5f;
        }

        /// <summary>Follows the guided first steps by pressing what they point at, photographing each.</summary>
        void GuideTour()
        {
            void Press(string button) => GameObject.Find(button).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            void Report() => Debug.Log($"[AutoPlay] Guide: next={LocalPlayer.NextStep} condition={LocalPlayer.SelectedRobot.Condition:0.00} level={LocalPlayer.SelectedRobot.Level}");
            _tour.Enqueue((() => { }, "guide_1_home"));
            _tour.Enqueue((() => { Report(); Press("GuideGo"); }, "guide_2_workshop"));
            _tour.Enqueue((() => { Press("Repair"); Report(); }, "guide_3_repairing"));
            _tour.Enqueue((() => Press("GuideGo"), "guide_4_garage"));
            _tour.Enqueue((() => { Press("Upgrade"); Report(); }, "guide_5_upgraded"));
            _tour.Enqueue((() => Press("Paint"), "guide_6_paint"));
            _tour.Enqueue((() => { Press("Colour4"); Report(); }, "guide_7_painted"));
            _tour.Enqueue((() => _flow.Router.Back(), "guide_8_home"));
            // Let the repair run out while standing on Home
            _tour.Enqueue((() => { LocalPlayer.Data.Repairs[0].SkippedSeconds = LocalPlayer.Data.Repairs[0].DurationSeconds; }, null));
            _tour.Enqueue((() => { }, null));
            _tour.Enqueue((Report, "guide_9_repaired"));
            _tour.Enqueue((() => { Press("GuideGo"); Report(); }, "guide_10_modes"));
            _tour.Enqueue((() => _flow.Router.Reset(new HomeScreen()), null));
            _touring = true;
            _tourWait = 1.5f;
        }

        string _driveBefore;

        /// <summary>What a test drive must leave alone: the record, XP, coins, missions and the robot's condition.</summary>
        static string DriveSnapshot()
        {
            var d = LocalPlayer.Data;
            return $"matches={d.Matches} wins={d.Wins} losses={d.Losses} xp={d.Xp} level={d.Level} coins={LocalPlayer.Balance(IronClash.Core.Economy.Currency.Coins)} " +
                   $"missions={string.Join(",", d.Missions.Today.ConvertAll(m => m.Progress))} wonWith={d.WonWith.Count} condition={LocalPlayer.SelectedRobot.Condition:0.00}";
        }

        void NextMatch()
        {
            var rnd = new System.Random(_matchIndex * 7919 + 17);
            var robots = GameData.Robots;
            int first = int.TryParse(Arg("-robot", "0"), out int r0) ? r0 : 0;
            var a = robots[((Has("-samerobot") ? 0 : _matchIndex) + first) % robots.Count]; // -samerobot: the same one every match (its own ghost on a course)
            var b = robots[(_matchIndex + 2) % robots.Count];
            // The player's robot goes through the real profile: select it and fit two random add-ons
            var mine = NewPlayer ? LocalPlayer.SelectedRobot : LocalPlayer.Data.Robots.Find(r => r.DefId == a.Id);
            LocalPlayer.Select(mine);
            if (!NewPlayer)
            {
                var ids = MatchSetup.RandomAddOns(a, rnd.Next);
                if (Arg("-addons", null) is string chosen) ids = new List<string>(chosen.Split(',')); // for example blade_t0,flamer_t0
                LocalPlayer.Fit(mine, ids.ConvertAll(id => LocalPlayer.Data.AddOns.Find(x => x.DefId == id)));
            }
            if (!NewPlayer && !Has("-screensshot")) mine.Paint = IronClash.Core.Progression.Cosmetics.Random(rnd.Next);
            // -pose: the victory poses in turn (or one by name), so a run films each
            if (Has("-pose"))
            {
                var poses = IronClash.Core.Progression.Cosmetics.Poses;
                string pose = Arg("-pose", "");
                mine.Paint ??= new IronClash.Core.Progression.Customisation();
                mine.Paint.PoseId = System.Array.IndexOf(poses, pose) >= 0 ? pose : poses[_matchIndex % poses.Length];
            }
            if (Has("-flair"))
            {
                // -flair [n]: the player's robot wears each underglow, trail and flag in turn, one a match (starting n along)
                int k = _matchIndex + (int.TryParse(Arg("-flair", ""), out int from) ? from : 0);
                var glows = IronClash.Core.Progression.Flair.Glows;
                var trails = IronClash.Core.Progression.Flair.Trails;
                mine.Paint ??= new IronClash.Core.Progression.Customisation();
                mine.Paint.GlowId = glows[1 + k % (glows.Length - 1)].Id;
                mine.Paint.TrailId = trails[1 + k % (trails.Length - 1)].Id;
                var flags = IronClash.Core.Progression.Flair.Flags;
                mine.Paint.FlagId = flags[1 + k % (flags.Length - 1)].Id;
                Debug.Log($"[AutoPlay] Flair: {mine.Paint.GlowId} underglow, {mine.Paint.TrailId} trail, {mine.Paint.FlagId} flag");
            }
            if (Has("-mastery") && int.TryParse(Arg("-mastery", ""), out int mastered))
            {
                // -mastery n: the player's robot mastered to rank n (at least), wearing the best mastery finish it has earned
                Mastered(mine.DefId, mastered);
                mine.Paint ??= new IronClash.Core.Progression.Customisation();
                foreach (var f in IronClash.Core.Progression.Cosmetics.Finishes)
                    if (IronClash.Core.Progression.Cosmetics.FinishRank(f) > 0 && IronClash.Core.Progression.Cosmetics.FinishRank(f) <= mastered) mine.Paint.FinishId = f;
                Debug.Log($"[AutoPlay] Mastery: {mine.DefId} rank {LocalPlayer.MasteryOf(mine.DefId).Rank}, {mine.Paint.FinishId} finish");
            }
            // -gauntlet: rounds of a Gauntlet run, one a match; a new run when the last one ended
            if (Has("-gauntlet") && !IronClash.Core.Matchmaking.Gauntlet.Running(LocalPlayer.Gauntlet)) LocalPlayer.StartGauntlet();
            var trialDef = Has("-trial") ? IronClash.Core.Progression.Trials.Get(Arg("-trial", "dodge")) : Has("-trials") ? IronClash.Core.Progression.Trials.All[_matchIndex % IronClash.Core.Progression.Trials.All.Length] : null;
            var setup = trialDef != null ? _flow.TrialSetup(trialDef) : Has("-circuit") ? _flow.CircuitSetup(CircuitPick()) : Has("-gauntlet") ? _flow.GauntletSetup() : Has("-rumble") ? _flow.RumbleSetup() : Has("-hill") ? _flow.HillSetup() : Has("-push") ? _flow.PushSetup() : Has("-melt") ? _flow.MeltdownSetup() : Has("-team") ? _flow.TeamSetup() : Has("-boss") ? _flow.BossSetup() : Has("-testdrive") ? _flow.TestDriveSetup(robots[(_matchIndex + 3) % robots.Count]) : Has("-challenge") ? _flow.ChallengeSetup() : Has("-quickmatch") ? _flow.QuickMatchSetup() : _flow.SetupFor(b.Id, MatchSetup.RandomAddOns(b, rnd.Next), Arenas.All[_matchIndex % Arenas.All.Count], BotDifficulty.Hard);
            setup.Training |= Has("-training") || Has("-spar");
            setup.Sparring |= Has("-spar"); // the dummy strikes back
            // -arena <id>: duels in that arena (for example substation)
            if (Has("-arena") && !setup.Rumble) setup.Arena = Arenas.ById(Arg("-arena", "scrap_yard"));
            // -bestof n: duels as a best of n (a series of rounds)
            if (int.TryParse(Arg("-bestof", ""), out int bestOf) && !setup.Rumble) setup.BestOf = bestOf;
            if (Has("-worn"))
            {
                // Testing the breakdowns: the player's robot starts with a damaged weapon and armour and a failing drive and power pack
                float[] wear = { 0.5f, 0.82f, 0.8f, 0.45f };
                for (int i = 0; i < wear.Length; i++) { var p = LocalPlayer.PartIn(mine, (PartSlot)i); if (p != null) p.Wear = wear[i]; }
                setup.PlayerParts = LocalPlayer.Fits(mine, true);
            }
            if (Has("-finishrating")) setup.OpponentCondition = 0.02f; // one hit away from the Final Blow
            if (setup.Training) setup.OpponentAddOns.Clear();
            _flow.ToHome();
            _readied = false;
            var room = Arg("-room", "").Split(':');
            if (Has("-connect") && room.Length == 2)
            {
                // The rematch goes back to the same room, the way Play again does
                var mode = _matchIndex > 0 ? IronClash.Core.Net.RoomMode.Return : room[0] == "create" ? IronClash.Core.Net.RoomMode.Create : IronClash.Core.Net.RoomMode.Join;
                _flow.Router.Push(new FriendlyScreen(Arg("-connect", "127.0.0.1:7777"), mode, room[1]));
            }
            else if (Has("-connect")) _flow.Router.Push(new JoinScreen(Arg("-connect", "127.0.0.1:7777")));
            else _flow.Versus(setup, Has("-circuit") ? MatchMode.Circuit : Has("-gauntlet") ? MatchMode.Gauntlet : Has("-rumble") ? MatchMode.Rumble : Has("-hill") ? MatchMode.Hill : Has("-push") ? MatchMode.PushOut : Has("-melt") ? MatchMode.Meltdown : Has("-team") ? MatchMode.TeamBrawl : Has("-boss") ? MatchMode.BossBrawl : Has("-quickmatch") ? MatchMode.BotBackfill : MatchMode.Practice);
            _rumbleShot = _hillShot = _hillWreckStep = _seriesShot = 0;
            _trialMid = false;
            _hillLogged = false;
            _meltLogged = _shotBurn = false;
            _bossLogged = _shotSlam = _shotRage = false;
            _teamLogged = false;
            _teamSeen.Clear();
            _weakAt = 8f;
            _shotOut = false;
            _specStep = 0;
            if (setup.Rumble)
                Debug.Log("[AutoPlay] Rumble line-up: " + string.Join(", ", setup.Rumblers.ConvertAll(e => $"{e.Rival?.Name ?? "?"} in {e.Robot} lv{e.Level + 1} {e.Difficulty}")));
            _shotFight = _shotLate = _shotFinal = _shotResult = _shotCount = _shotGo = _shotRating = _shotVersus = _shotStats = _shotPose = false;
            _replayStage = _replayShots = 0;
            _overTimer = _resultsFor = 0f;
            _pauseStep = 0;
            _finishShots = _everyShots = _standoffShots = _traitShots = 0;
            _traits.Clear();
            _matchTime = 0f;
            _versusTime = 0f;
            _matchStarted = false;
            Debug.Log($"[AutoPlay] Match {_matchIndex + 1}: {GameData.Robot(setup.PlayerRobot).Name}+[{string.Join(",", setup.PlayerAddOns)}] vs {setup.OpponentRobot} level {setup.OpponentLevel + 1} at {setup.OpponentCondition:P0}, {setup.Difficulty}+[{string.Join(",", setup.OpponentAddOns)}] in {setup.Arena.Name}");
        }

        void CountTrait(SimEvent e)
        {
            var st = _flow.Session.State;
            if (e.Type == SimEventType.Eliminated)
                Debug.Log($"[AutoPlay] Rumble: slot {e.Robot} out at {st?.FightTime:0.0}s, place {(int)e.Amount}, {(e.Zone == IronClash.Core.Data.HitZone.Rear ? "fell" : "destroyed")}, credited to {e.Other}");
            if (e.Type == SimEventType.Entered) Debug.Log($"[AutoPlay] Rumble: slot {e.Robot} dropped in at {st?.FightTime:0.0}s");
            if (e.Type == SimEventType.Rescued) Debug.Log($"[AutoPlay] Team: slot {e.Robot} rescued by {e.Other} at {st?.FightTime:0.0}s, {e.Amount:0} rescues left");
            if (e.Type != SimEventType.Trait) return;
            string key = (e.Robot == 0 ? "me." : "foe.") + IronClash.Core.Data.GameData.Weapon(e.Weapon).Effect;
            _traits[key] = _traits.TryGetValue(key, out int n) ? n + 1 : 1;
            // Photographed a moment later, once the call-out has landed
            if (_traitShots < 4 && _traitShotAt < 0f) { _traitShotAt = Time.unscaledTime + 0.3f; _traitShotName = $"trait_{_traitShots++}_{key}"; }
        }

        float _traitShotAt = -1f;
        string _traitShotName;

        /// <summary>
        /// Saves a screenshot. On a phone Unity puts the path under the app's own folder itself, so an absolute path there came
        /// out doubled (files/storage/emulated/0/...) and nothing was saved.
        /// </summary>
        static void Capture(string path)
        {
            string root = Application.persistentDataPath;
            if (Application.isMobilePlatform && path.StartsWith(root)) path = path.Substring(root.Length).TrimStart('/', '\\');
            ScreenCapture.CaptureScreenshot(path);
            _capturedAt = Time.frameCount;
            UI.TextAudit.Run(Path.GetFileNameWithoutExtension(path)); // text cut off, spilling or overlapping on what was photographed
        }

        // A full-screen capture stalls the frame it lands in (about 70 ms at 3120 x 1440 on the phone); the perf meter
        // skips those frames so the numbers are the game's, not the test's
        static int _capturedAt = -100;

        /// <summary>Presses an active button found by name (null-safe: a missing button is logged, not thrown).</summary>
        static void Click(string name)
        {
            var go = GameObject.Find(name);
            var b = go != null ? go.GetComponent<UnityEngine.UI.Button>() : null;
            if (b != null) b.onClick.Invoke();
            else Debug.LogWarning($"[AutoPlay] No button '{name}' on screen");
        }

        void Shot(string name) => Capture(Path.Combine(_dir, $"m{_matchIndex + 1}_{name}.png"));

        /// <summary>
        /// -fxshot: the owner's effect pictures set off one at a time beside the player's robot in a real fight and
        /// photographed, the ones that point a way pointing right, left, away and towards the camera in turn.
        /// </summary>
        System.Collections.IEnumerator FxShots()
        {
            var session = _flow.Session;
            var fx = session.Effects;
            var cam = session.FightCamera;
            if (fx == null || cam == null) yield break;
            float keep = Time.timeScale;
            Time.timeScale = 0.02f; // the fight all but stands still while each picture is taken
            Vector3 right = cam.transform.right, away = cam.transform.forward;
            right.y = away.y = 0f;
            right.Normalize();
            away.Normalize();
            var at = Greybox.World(session.State.Robots[0].Pos) + right * 2.2f;
            var up = Vector3.up * 0.7f;
            var shots = new (string name, System.Action fire)[]
            {
                ("impact", () => fx.Impact(at + up, 2.2f)),
                ("sparks", () => fx.Sparks(at + up, 26)),
                ("short", () => fx.Electric(at + up, 30)),
                ("slam", () => { fx.Shockwave(at, 4.5f); fx.Crack(at, 2.6f); }),
                ("explosion", () => fx.Explosion(at)),
                ("wreck", () => fx.Wreck(at)),
                ("boost_right", () => fx.Boost(at, right)),
                ("boost_left", () => fx.Boost(at, -right)),
                ("boost_away", () => fx.Boost(at, away)),
                ("boost_near", () => fx.Boost(at, -away)),
                ("jet_right", () => fx.FlameJet(at + up, right)),
                ("jet_left", () => fx.FlameJet(at + up, -right)),
                ("jet_up", () => fx.FlameJet(at, Vector3.up, 2.4f)),
            };
            System.Collections.IEnumerator Hold(float seconds)
            {
                // A heavy hit's hit-stop puts the time back: keep the fight all but still while waiting
                for (float until = Time.unscaledTime + seconds; Time.unscaledTime < until; )
                {
                    Time.timeScale = 0.02f;
                    yield return null;
                }
            }
            foreach (var (name, fire) in shots)
            {
                fire();
                yield return Hold(0.06f);
                Capture(Path.Combine(_dir, $"fx_{name}.png"));
                yield return Hold(0.12f);
            }
            Time.timeScale = keep;
            Debug.Log("[AutoPlay] Fx shots done");
        }

        /// <summary>
        /// -lookshot: the first two robots of a real fight photographed close up, at the angle of the owner's own renders
        /// (ArtSource/OwnerArtPacks/Robots/models/*_Red.png), with what each part is drawn with written to the log, to hold the robots' colours to
        /// the owner's art.
        /// </summary>
        System.Collections.IEnumerator LookShots()
        {
            var session = _flow.Session;
            var fight = session.FightCamera;
            float keep = Time.timeScale;
            for (int slot = 0; slot < 2; slot++)
            {
                var view = session.ViewOf(slot);
                if (view == null || fight == null) continue;
                LookReport(view);
                foreach (var (name, yaw, pitch, dist) in new[] { ("front", 35f, 34f, 3.4f), ("side", 100f, 18f, 3.2f), ("top", 0f, 62f, 4.2f) })
                {
                    Time.timeScale = 0.02f;
                    yield return null;
                    var target = view.transform.position + Vector3.up * 0.35f;
                    var go = new GameObject("Look Camera");
                    var cam = go.AddComponent<Camera>();
                    cam.CopyFrom(fight);
                    var turn = Quaternion.Euler(pitch, view.transform.eulerAngles.y + 180f + yaw, 0f);
                    go.transform.position = target - turn * Vector3.forward * dist;
                    go.transform.rotation = turn;
                    cam.fieldOfView = 40f;
                    var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
                    var fightData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(fight);
                    data.renderPostProcessing = fightData.renderPostProcessing;
                    data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    var rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32);
                    cam.targetTexture = rt;
                    cam.Render();
                    var was = RenderTexture.active;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = was;
                    File.WriteAllBytes(Path.Combine(_dir, $"look_{slot}_{name}.png"), tex.EncodeToPNG());
                    cam.targetTexture = null;
                    Destroy(tex);
                    rt.Release();
                    Destroy(rt);
                    Destroy(go);
                }
            }
            Time.timeScale = keep;
            Debug.Log("[AutoPlay] Look shots done");
        }

        /// <summary>What a robot's parts are drawn with: materials, keywords, swatch slices, and the shared robot textures.</summary>
        static void LookReport(RobotView view)
        {
            var sb = new System.Text.StringBuilder($"[Look] {view.name}: swatches {Shader.GetGlobalTexture("_IC_Swatches")?.name ?? "MISSING"}, " +
                $"normal {Shader.GetGlobalTexture("_IC_SwatchNormal")?.name ?? "MISSING"}, wear {Shader.GetGlobalTexture("_IC_WearMap")?.name ?? "MISSING"}\n");
            var block = new MaterialPropertyBlock();
            foreach (var r in view.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var f = r.GetComponent<MeshFilter>();
                sb.Append("  ").Append(r.name).Append(r.enabled && r.gameObject.activeInHierarchy ? "" : " (hidden)")
                  .Append(" mesh ").Append(f != null && f.sharedMesh != null ? f.sharedMesh.name : "-");
                if (r.HasPropertyBlock()) { r.GetPropertyBlock(block); sb.Append(" block"); }
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) { sb.Append(" [null]"); continue; }
                    sb.Append(" [").Append(m.name).Append(' ').Append(m.shader.name);
                    foreach (var k in m.shaderKeywords) sb.Append(' ').Append(k);
                    if (m.HasProperty("_Swatch")) sb.Append(" swatch ").Append(m.GetFloat("_Swatch"));
                    if (m.HasProperty("_BaseColor")) sb.Append(" colour ").Append(ColorUtility.ToHtmlStringRGB(m.GetColor("_BaseColor")));
                    if (m.HasProperty("_Metallic")) sb.Append($" metal {m.GetFloat("_Metallic"):0.00} shine {m.GetFloat("_Smoothness"):0.00}");
                    sb.Append(']');
                }
                sb.Append('\n');
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>-motionshot: the menus' motion photographed frame by frame (a screen opening, a pop-up, going back).</summary>
        bool _motionShooting;

        System.Collections.IEnumerator MotionShots()
        {
            _motionShooting = true;
            yield return new WaitForSecondsRealtime(2.5f);
            var r = _flow.Router;
            System.Collections.IEnumerator Frames(string name, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    yield return null;
                    Capture(Path.Combine(_dir, $"motion_{name}_{i}.png"));
                    yield return new WaitForSecondsRealtime(0.03f);
                }
            }
            r.Push(new UI.Screens.ModeSelectScreen());
            yield return Frames("push", 6);
            yield return new WaitForSecondsRealtime(1f);
            r.Confirm(UI.L.T("settings.reduce_motion"), "common.ok", null);
            yield return Frames("pop", 5);
            yield return new WaitForSecondsRealtime(1f);
            r.Back(); // closes the dialog
            yield return new WaitForSecondsRealtime(0.5f);
            r.Push(new UI.Screens.PracticeSetupScreen(false));
            yield return new WaitForSecondsRealtime(1f);
            r.Back();
            yield return Frames("back", 5);
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log("[AutoPlay] Motion shots done");
            _motionShooting = false;
        }

        // ------------------------------------------------------------------ a controller in the menus (7i)

        bool _padShooting;
        UnityEngine.InputSystem.Gamepad _pad;

        System.Collections.IEnumerator PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton b)
        {
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(_pad, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(b));
            yield return null;
            yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(_pad, new UnityEngine.InputSystem.LowLevel.GamepadState());
            yield return new WaitForSecondsRealtime(0.3f);
        }

        System.Collections.IEnumerator PadShot(string name)
        {
            yield return new WaitForSecondsRealtime(0.45f);
            Capture(Path.Combine(_dir, $"pad_{name}.png"));
            var es = UnityEngine.EventSystems.EventSystem.current;
            var sel = es != null ? es.currentSelectedGameObject : null;
            Debug.Log($"[AutoPlay] Pad {name}: {(sel != null ? sel.name : "nothing")} on {_flow.Router.Current?.GetType().Name}, marked {UI.GamepadNav.Active}");
        }

        /// <summary>A virtual controller drives the menus: Home, a screen and back, Choose a mode, a dialog, a long list.
        /// Then the fights run, and Start pauses one (see PadPause).</summary>
        bool _doing;

        /// <summary>
        /// -do "wait:4;press:Facebook;shot:name": a few steps in the menus, then quits (Tools/login_check.py). press takes a button's
        /// name or path, match plays n matches on paper, state logs who is playing and where.
        /// </summary>
        System.Collections.IEnumerator Do(string steps)
        {
            _doing = true;
            foreach (var step in steps.Split(';'))
            {
                var p = step.Split(':');
                string what = p[0], arg = p.Length > 1 ? p[1] : "";
                var d = LocalPlayer.Data;
                switch (what)
                {
                    case "wait": yield return new WaitForSecondsRealtime(float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture)); break;
                    case "press":
                        var b = GameObject.Find(arg);
                        if (b == null) Debug.LogError($"[AutoPlay] No button {arg}");
                        else if (!b.GetComponent<UnityEngine.UI.Button>().interactable) Debug.LogError($"[AutoPlay] Button {arg} is off");
                        else b.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                        yield return new WaitForSecondsRealtime(0.5f);
                        break;
                    case "account": _flow.Router.Reset(new HomeScreen()); _flow.Router.Push(new SettingsScreen(SettingsScreen.AccountTabIndex)); yield return null; break;
                    case "profile": _flow.Router.Reset(new HomeScreen()); _flow.Router.Push(new ProfileScreen()); yield return null; break;
                    case "home": _flow.Router.Reset(new HomeScreen()); yield return null; break;
                    case "back": _flow.Router.Back(); yield return null; break;
                    case "name": d.Name = arg; LocalPlayer.Save(); break;
                    case "match": d.Matches += int.Parse(arg); d.QuickMatches += int.Parse(arg); d.Wins += int.Parse(arg) / 2; LocalPlayer.Save(); break;
                    case "daily": _flow.Router.Reset(new HomeScreen()); _flow.Router.Push(new DailyRewardsScreen()); yield return null; break;
                    case "shop": _flow.Router.Reset(new HomeScreen()); _flow.Router.Push(new ShopScreen()); yield return null; break;
                    case "workshop": _flow.Router.Reset(new HomeScreen()); _flow.Router.Push(new WorkshopScreen()); yield return null; break;
                    case "later": LocalPlayer.ClockShift += int.Parse(arg); break; // seconds the clock jumps on
                    case "since": d.Ads.MatchesSince = int.Parse(arg); LocalPlayer.Save(); break; // matches since the last ad
                    case "damage": // the robot that is not the starter, worn down and in the workshop
                        if (!d.Robots.Exists(r => !r.IsStarter)) LocalPlayer.GiveRobot("jugg_anvil");
                        var hurt = d.Robots.Find(r => !r.IsStarter);
                        hurt.Condition = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
                        LocalPlayer.StartRepair(hurt);
                        break;
                    case "fight": // a quick match against a robot one hit from the end, up to its results
                        var setup = _flow.QuickMatchSetup();
                        setup.OpponentCondition = 0.02f;
                        _flow.Versus(setup, arg == "practice" ? MatchMode.Practice : MatchMode.QuickMatch);
                        for (float t = 0f; t < 90f && !(_flow.Router.Current is ResultsScreen); t += Time.unscaledDeltaTime) yield return null;
                        yield return new WaitForSecondsRealtime(1.5f);
                        break;
                    case "again": // Play Again, up to the next results
                        _flow.PlayAgain();
                        for (float t = 0f; t < 90f && (_flow.Router.Current is ResultsScreen || Ads.Busy); t += Time.unscaledDeltaTime) yield return null;
                        Debug.Log($"[AutoPlay] Again: ads busy={Ads.Busy}");
                        for (float t = 0f; t < 180f && !(_flow.Router.Current is ResultsScreen); t += Time.unscaledDeltaTime) yield return null;
                        yield return new WaitForSecondsRealtime(1.5f);
                        break;
                    case "adstate":
                        Debug.Log($"[AutoPlay] Ads {arg}: screen={_flow.Router.Current?.GetType().Name} busy={Ads.Busy} muted={AudioListener.pause} watched={string.Join("/", d.Ads.Watched)} breaks={d.Ads.Breaks} since={d.Ads.MatchesSince} " +
                            $"coins={LocalPlayer.Balance(Currency.Coins)} scrap={LocalPlayer.Balance(Currency.MetalScraps)} repair={(d.Repairs.Count > 0 ? d.Repairs[0].RemainingSeconds(LocalPlayer.Now) : -1)} button={GameObject.Find("Ad")?.GetComponentInChildren<UnityEngine.UI.Text>()?.text ?? "-"}");
                        break;
                    case "shot":
                        Capture(Path.Combine(_dir, arg + ".png"));
                        yield return new WaitForSecondsRealtime(0.4f);
                        break;
                    case "state":
                        Debug.Log($"[AutoPlay] State {arg}: screen={_flow.Router.Current?.GetType().Name} tutorial={_flow.Tutorial} loggedIn={Account.LoggedIn} ended={Account.LoginEnded} name={d.Name} matches={d.Matches}");
                        break;
                }
            }
            Quit();
        }

        System.Collections.IEnumerator PadShots()
        {
            _padShooting = true;
            yield return new WaitForSecondsRealtime(3f);
            var r = _flow.Router;
            _pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("AutoPad");
            r.Reset(new HomeScreen());
            yield return new WaitForSecondsRealtime(1f);
            yield return PadShot("0_untouched");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
            yield return PadShot("1_wake");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadLeft);
            yield return PadShot("2_left");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadUp);
            yield return PadShot("3_up");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.South);
            yield return PadShot("4_opened");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight);
            yield return PadShot("5_right");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.East);
            yield return PadShot("6_back_remembered");
            r.Push(new ModeSelectScreen());
            yield return PadShot("7_mode");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight);
            yield return PadShot("8_mode_right");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
            yield return PadShot("9_mode_down");
            r.Confirm(UI.L.T("settings.reduce_motion"), "common.ok", null);
            yield return PadShot("10_dialog");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight);
            yield return PadShot("11_dialog_right");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.East);
            yield return PadShot("12_dialog_closed");
            // A long list: the inbox with a dozen letters, scrolled by the selection
            var d = LocalPlayer.Data;
            foreach (var rival in IronClash.Core.Matchmaking.Rivals.All)
                IronClash.Core.Progression.Inbox.Send(d.Inbox, d.InboxSent, IronClash.Core.Progression.Inbox.Rival(rival.Id, false, "brawler_bolt", LocalPlayer.Now));
            r.Reset(new HomeScreen());
            r.Push(new InboxScreen());
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadUp);
            yield return PadShot("13_inbox");
            for (int i = 0; i < 9; i++) yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
            yield return PadShot("14_inbox_scrolled");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.South);
            yield return PadShot("15_inbox_opened");
            r.Reset(new HomeScreen());
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("[AutoPlay] Pad shots done");
            _padShooting = false;
            StartCoroutine(PadPause());
        }

        /// <summary>In the first fight: Start pauses it, the pause menu is driven by the controller, B resumes.</summary>
        System.Collections.IEnumerator PadPause()
        {
            float fighting = 0f;
            while (fighting < 6f)
            {
                yield return null;
                fighting = _flow.Router.Visible ? 0f : fighting + Time.unscaledDeltaTime;
            }
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.Start);
            yield return PadShot("16_paused");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
            yield return PadShot("17_pause_down");
            yield return PadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.Start);
            yield return PadShot("18_resumed");
            UnityEngine.InputSystem.InputSystem.RemoveDevice(_pad);
            Debug.Log("[AutoPlay] Pad pause done");
        }

        void Update()
        {
            if (_motionShooting || _padShooting || _doing) return;
            if (_kit != null)
            {
                _kitWait -= Time.deltaTime;
                if (_kitWait <= 0f && _kitWait > -1f)
                {
                    if (Has("-lookshot")) foreach (var v in _kit.GetComponentsInChildren<RobotView>()) { LookReport(v); break; }
                    Capture(Path.Combine(_dir, _kitShot)); _kitWait = -1f;
                    if (_kit.TryGetComponent<SawPreview>(out var saws)) _kitWait = saws.Next(ref _kitShot);
                    if (_kit.TryGetComponent<ColourPreview>(out var colours)) _kitWait = colours.Next(ref _kitShot);
                    return;
                }
                if (_kitWait <= -1f) { Destroy(_kit); _kit = null; }
                return;
            }
            if (!_begun && Onboarding()) return;
            if (_touring)
            {
                _tourWait -= Time.deltaTime;
                if (_tourWait > 0f) return;
                if (_tour.Count == 0) { _touring = false; if (_lastTour) Quit(); return; }
                var step = _tour.Peek();
                if (_tourWait > -0.5f)
                {
                    // Photograph the current screen, then open the next one
                    if (step.name != null) Capture(Path.Combine(_dir, step.name + ".png"));
                    _tourWait = -1f;
                    return;
                }
                _tour.Dequeue();
                if (_tour.Count > 0) _tour.Peek().open();
                _tourWait = 1.2f;
                return;
            }
            if (!_begun)
            {
                _begun = true;
                if (!Rejoin) NextMatch();
                return;
            }

            if (_replayStage == 1 && _flow.Replaying)
            {
                // The knockout replay plays: photographed as it goes (the fight's own steps wait for its end)
                _replayFor += Time.unscaledDeltaTime;
                if (_replayFor > _replayShots * 1.2f && _replayShots < 14) Shot($"5_replay_{_replayShots++:00}");
                if (Has("-replayskip") && _replayFor > 2.5f) _flow.Session.SkipReplay();
                return;
            }

            var s = _flow.Session.State;
            if (s == null)
            {
                if (_matchStarted && Has("-connect"))
                {
                    // Dropped for too long (or the server went away): the game went back to Home
                    _leftFor += Time.deltaTime;
                    if (_leftFor > 1f && !_shotLeft) { Shot("7_left"); _shotLeft = true; Debug.Log($"[AutoPlay] Match left at {_matchTime:0.0}s, screen {_flow.Router.Current.GetType().Name}"); }
                    if (_leftFor > 2.5f) Application.Quit();
                    return;
                }
                // Versus intro
                _versusTime += Time.deltaTime;
                if (Has("-connect") && _flow.JoinStatus != _joinStatus) Debug.Log($"[AutoPlay] Join: {_joinStatus = _flow.JoinStatus}");
                if (!_shotVersus && _versusTime > 1.2f)
                {
                    Shot("0_versus");
                    _shotVersus = true;
                    if (Has("-testdrive")) _driveBefore = DriveSnapshot(); // after the home screen's login reward, before the fight
                }
                if (_flow.Room != null && _flow.Room.FoeHere && !_readied)
                {
                    // Once the friend is here: photograph the lobby, then press Ready
                    _readyWait += Time.deltaTime;
                    if (_readyWait > 1.5f)
                    {
                        Shot("0_lobby");
                        Debug.Log($"[AutoPlay] Room {_flow.Room.Code}: friend '{_flow.Room.FoeName}' with {_flow.Room.FoeRobot}, pressing Ready");
                        GameObject.Find("Ready").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                        _readied = true;
                        _readyWait = 0f;
                    }
                }
                if (Has("-joincancel") && _versusTime > 4f && _cancels < 2)
                {
                    // First press stops joining (or leaves the room), second leaves the screen
                    var b = GameObject.Find("Leave") ?? GameObject.Find("Cancel");
                    if (b == null) return; // a room has only one way out
                    b.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    Debug.Log($"[AutoPlay] Cancel {++_cancels}: joining={_flow.Joining} screen={_flow.Router.Current.GetType().Name}");
                }
                return;
            }
            if (!_matchStarted) _perf?.Begin();
            _matchStarted = true;
            _matchTime += Time.deltaTime;
            if (_perf != null && !s.IsOver && s.FightTime > 0.5f && Time.frameCount - _capturedAt > 3) _perf.Sample();
            if (_perf != null && !_perfListed && s.FightTime > 4f) { _perfListed = true; Debug.Log("[AutoPlay] On screen: " + PerfMeter.Breakdown()); }
            if (_perf != null && !_perfParts && Has("-perfparts") && s.FightTime > (s.Rumble != null ? 40f : 8f)) { _perfParts = true; StartCoroutine(_perf.Parts(t => Debug.Log("[AutoPlay] " + t))); }

            if (CutsLink)
            {
                var cutAt = Arg("-netcut", "8:5").Split(':');
                if (_cutFrom < 0f && s.FightTime > float.Parse(cutAt[0])) _cutFrom = Time.time;
                float cutFor = _cutFrom < 0f ? -1f : Time.time - _cutFrom;
                _flow.Session.CutLink = cutFor >= 0f && cutFor < float.Parse(cutAt[1]);
                if (cutFor > 3f && !_shotCut) { Shot("6_cut"); _shotCut = true; }
            }
            if (_flow.Session.Online != null && _flow.Session.Online.FoeSilence > 4f && !_shotFoeCut) { Shot("6_foe_cut"); _shotFoeCut = true; }
            // -crashat n: the app dies without a goodbye, as when the phone closes it
            if (float.TryParse(Arg("-crashat", ""), out float crash) && s.FightTime > crash)
            {
                Debug.Log($"[AutoPlay] Crash at {s.FightTime:0.0}s");
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }

            // -fightseconds n: cut the clock short, to see a match decided on points
            if (s.Phase == MatchPhase.Fighting && float.TryParse(Arg("-fightseconds", ""), out float cut)) s.PhaseTimer = Mathf.Min(s.PhaseTimer, cut);

            // Count each weapon trait as it goes off, and photograph the first few call-outs (trait_*.png)
            if (_countingOn != _flow.Session)
            {
                if (_countingOn != null) _countingOn.OnEvent -= CountTrait;
                _countingOn = _flow.Session;
                _countingOn.OnEvent += CountTrait;
            }

            if (_traitShotAt >= 0f && Time.unscaledTime >= _traitShotAt) { Shot(_traitShotName); _traitShotAt = -1f; }

            // -shotevery n: a picture every n seconds of the fight, to choose store screenshots from
            if (s.Phase == MatchPhase.Fighting && float.TryParse(Arg("-shotevery", ""), out float every) && s.FightTime > _everyShots * every) Shot($"e_{_everyShots++:000}");
            if (!_shotCount && s.Phase == MatchPhase.Countdown && s.PhaseTimer < 1.6f) { Shot("0a_countdown"); _shotCount = true; }
            if (!_shotGo && s.Phase == MatchPhase.Fighting && s.FightTime > 0.35f) { Shot("0b_fight"); _shotGo = true; }
            if (!_shotFight && s.Phase == MatchPhase.Fighting && s.FightTime > 6f) { Shot("1_fight"); _shotFight = true; }
            if (!_lookShots && Has("-lookshot") && s.Phase == MatchPhase.Fighting && s.FightTime > 1.5f) { _lookShots = true; StartCoroutine(LookShots()); }
            if (!_fxShots && Has("-fxshot") && s.Phase == MatchPhase.Fighting && s.FightTime > 8f) { _fxShots = true; StartCoroutine(FxShots()); }
            if (!_shotLate && s.Phase == MatchPhase.Fighting && s.FightTime > 25f) { Shot("2_later"); _shotLate = true; }
            if (!_shotFinal && s.Phase == MatchPhase.FinalBlow && s.FinalBlowElapsed > 0.15f) { Shot("3_finalblow"); _shotFinal = true; }
            if (s.Rumble != null && s.Rumble.Hill == null && s.Rumble.Push == null && s.Rumble.Melt == null && s.Rumble.Boss == null && s.Rumble.Team == null && s.Phase == MatchPhase.Fighting && _rumbleShot < RumbleShots.Length && s.FightTime > RumbleShots[_rumbleShot].at) Shot(RumbleShots[_rumbleShot++].name);
            if (s.Rumble?.Team != null)
            {
                if (Has("-weak") && s.Phase == MatchPhase.Fighting && s.FightTime > _weakAt && !s.Robots[0].Disabled)
                {
                    // One hit from a wreck again and again: down, rescued, down, rescued, out for good
                    s.Robots[0].Health = Mathf.Min(s.Robots[0].Health, 1f);
                    _weakAt = s.FightTime + 6f;
                }
                if (s.Phase == MatchPhase.Fighting && _hillShot < TeamShots.Length && s.FightTime > TeamShots[_hillShot].at) Shot(TeamShots[_hillShot++].name);
                if (s.Phase == MatchPhase.Fighting)
                    foreach (var r in s.Robots)
                    {
                        if (!IronClash.Core.Combat.TeamBrawl.Down(s, r)) continue;
                        TeamMoment(r.Slot == 0 ? "t5_you_down" : r.Team == 0 ? "t6_mate_down" : "t7_foe_down", r.RescueWork > 0.02f || r.SinceHitBy > 1.5f);
                        TeamMoment(r.Slot == 0 ? "t8_you_rescued" : r.Team == 0 ? "t9_mate_rescued" : "t10_foe_rescued", r.RescueWork > 0.6f);
                        TeamMoment("t11_contested", IronClash.Core.Combat.TeamBrawl.Contested(s, r));
                    }
                if (s.IsOver && !_teamLogged)
                {
                    _teamLogged = true;
                    Debug.Log($"[AutoPlay] Team: over at {s.FightTime:0.0}s, reason {s.Reason}, winner {s.Winner}, champion {IronClash.Core.Combat.TeamBrawl.Champion(s)?.Slot ?? -1}, robots [{string.Join(", ", System.Array.ConvertAll(s.Robots, r => $"{r.Slot}:team{r.Team} ko{r.Knockouts} rescues{r.Rescues} rescued{r.Rescued} {(r.Out ? "out" : r.Disabled ? "down" : "running")} hp{r.HealthFraction:0.00}"))}]");
                }
            }
            if (s.Rumble?.Boss != null)
            {
                if (s.Phase == MatchPhase.Fighting && _hillShot < BossShots.Length && s.FightTime > BossShots[_hillShot].at) Shot(BossShots[_hillShot++].name);
                var titan = IronClash.Core.Combat.BossBrawl.Titan(s);
                if (!_shotSlam && IronClash.Core.Combat.BossBrawl.Winding(s) && IronClash.Core.Combat.BossBrawl.SlamIn(s) < s.Rumble.Boss.SlamWindup * 0.4f) { _shotSlam = true; Shot("b5_slam"); }
                if (!_shotRage && IronClash.Core.Combat.BossBrawl.Stage(s) >= 1) { _shotRage = true; _traitShotAt = Time.unscaledTime + 0.4f; _traitShotName = "b6_enraged"; }
                if (s.IsOver && !_bossLogged)
                {
                    _bossLogged = true;
                    Debug.Log($"[AutoPlay] Boss: over at {s.FightTime:0.0}s, reason {s.Reason}, winner {s.Winner}, crew won {IronClash.Core.Combat.BossBrawl.CrewWon(s)}, titan {titan.Def.Name} down {IronClash.Core.Combat.BossBrawl.TitanDown(s):P0} stage {IronClash.Core.Combat.BossBrawl.Stage(s)}, crew [{string.Join(", ", System.Array.ConvertAll(s.Robots, r => $"{r.Slot}:dealt{r.DamageDealt:0} share{IronClash.Core.Combat.BossBrawl.Share(s, r):P0} hp{r.HealthFraction:0.00} out{r.Out}"))}]");
                }
            }
            if (s.Rumble?.Melt != null)
            {
                if (s.Phase == MatchPhase.Fighting && _hillShot < MeltShots.Length && s.FightTime > MeltShots[_hillShot].at) Shot(MeltShots[_hillShot++].name);
                var me = s.Robots[0];
                if (!_shotBurn && me.InPlay && !me.Disabled && IronClash.Core.Combat.Meltdown.Molten(s, me.Pos)) { _shotBurn = true; _traitShotAt = Time.unscaledTime + 0.6f; _traitShotName = "x7_on_the_melt"; }
                if (s.IsOver && !_meltLogged)
                {
                    _meltLogged = true;
                    Debug.Log($"[AutoPlay] Melt: over at {s.FightTime:0.0}s, reason {s.Reason}, winner {s.Winner}, molten {IronClash.Core.Combat.Meltdown.MoltenCount(s)}, robots [{string.Join(", ", System.Array.ConvertAll(s.Robots, r => $"{r.Slot}:p{r.Place} ko{r.Knockouts} melt{r.Tally.Hazards:0} hp{r.HealthFraction:0.00}"))}]");
                }
            }
            if (s.Rumble?.Push != null)
            {
                if (s.Phase == MatchPhase.Fighting && _hillShot < PushShots.Length && s.FightTime > PushShots[_hillShot].at) Shot(PushShots[_hillShot++].name);
                var me = s.Robots[0];
                if (_hillWreckStep == 0 && !me.InPlay && s.Phase == MatchPhase.Fighting) { _hillWreckStep = 1; _traitShotAt = Time.unscaledTime + 0.5f; _traitShotName = "p7_pushed_off"; }
                else if (_hillWreckStep == 1 && me.InPlay && s.FightTime > me.EnterAt + 1f) { _hillWreckStep = 2; Shot("p8_back"); }
                if (s.IsOver && !_hillLogged)
                {
                    _hillLogged = true;
                    Debug.Log($"[AutoPlay] Push: over at {s.FightTime:0.0}s, reason {s.Reason}, winner {s.Winner}, ring-outs [{string.Join(", ", System.Array.ConvertAll(s.Robots, r => $"{r.Slot}:{r.Knockouts} p{r.Place} falls{r.Falls} hp{r.HealthFraction:0.00}"))}]");
                }
            }
            if (s.Rumble?.Hill != null)
            {
                if (s.Phase == MatchPhase.Fighting && _hillShot < HillShots.Length && s.FightTime > HillShots[_hillShot].at) Shot(HillShots[_hillShot++].name);
                var me = s.Robots[0];
                if (_hillWreckStep == 0 && !me.InPlay && s.Phase == MatchPhase.Fighting) { _hillWreckStep = 1; _traitShotAt = Time.unscaledTime + 1.2f; _traitShotName = "h7_wrecked"; }
                else if (_hillWreckStep == 1 && me.InPlay && me.Spotted && s.FightTime > me.EnterAt + 1f) { _hillWreckStep = 2; Shot("h8_back"); }
                if (s.IsOver && !_hillLogged)
                {
                    _hillLogged = true;
                    Debug.Log($"[AutoPlay] Hill: over at {s.FightTime:0.0}s, reason {s.Reason}, winner {s.Winner}, points [{string.Join(", ", System.Array.ConvertAll(s.Robots, r => $"{r.Slot}:{r.HillTime:0.0} p{r.Place} ko{r.Knockouts}"))}]");
                }
            }
            if (s.Rumble != null && !_shotOut && _flow.Session.PlayerOut && s.Robots[0].Out) { _shotOut = true; _traitShotAt = Time.unscaledTime + 0.4f; _traitShotName = "r8_you_out"; }
            // Knocked out of a rumble: watch, switch to another robot, and with -leaveout leave (two taps) to see only the loss
            if (s.Rumble != null && _flow.Session.PlayerOut)
            {
                float w = _flow.Session.SpectatedFor;
                if (_specStep == 0 && w > 2.5f) { Shot("r9_spectating"); _specStep = 1; }
                else if (_specStep == 1 && w > 3f) { int before = _flow.Session.Focus; Click("WatchNext"); Debug.Log($"[AutoPlay] Spectating: watched {before}, next"); _specStep = 2; }
                else if (_specStep == 2 && w > 4.5f) { Shot("r9b_next"); Debug.Log($"[AutoPlay] Spectating: now {_flow.Session.Focus}"); _specStep = 3; }
                else if (_specStep == 3 && w > 5f && Has("-leaveout")) { Click("LeaveOut"); _specStep = 4; }
                else if (_specStep == 4 && w > 5.4f) { Shot("r9c_leave_sure"); Click("LeaveOut"); _specStep = 5; Debug.Log($"[AutoPlay] Spectating: left after {w:0.0}s"); }
            }
            if (s.Rumble != null && _specStep >= 3 && s.IsOver && _specStep < 9)
            {
                _specStep = 9;
                Debug.Log($"[AutoPlay] Spectating: over, leftWhileOut={_flow.Session.LeftWhileOut} winner={s.Winner} place={s.Robots[0].Place}");
            }
            // -finishrating: the slow-motion standoff behind the timing bar, a few times over
            if (Has("-finishrating") && s.Phase == MatchPhase.FinalBlow && _standoffShots < 6 && s.FinalBlowElapsed > 0.3f + 0.3f * _standoffShots) Shot($"3_standoff_{_standoffShots++}");

            // -pause: opens the pause menu in the fight, looks at it, opens Settings from it and closes them again, and goes on with Resume
            if (Has("-pause") && s.FightTime > 4f && _pauseStep < 6)
            {
                _pauseTime += Time.unscaledDeltaTime;
                if (_pauseStep == 0) { _flow.Pause(); _pauseAt = s.FightTime; _pauseTime = 0f; _pauseStep = 1; }
                else if (_pauseStep == 1 && _pauseTime > 1f) { Shot("8_pause"); _pauseStep = 2; }
                else if (_pauseStep == 2 && _pauseTime > 1.5f) { Click("Settings"); _pauseStep = 3; }
                else if (_pauseStep == 3 && _pauseTime > 2.5f) { Shot("8b_pause_settings"); _pauseStep = 4; }
                else if (_pauseStep == 4 && _pauseTime > 3f)
                {
                    Click("CloseSettings");
                    Debug.Log($"[AutoPlay] Pause settings: closed back to {_flow.Router.Current.GetType().Name}");
                    _pauseStep = 5;
                }
                else if (_pauseStep == 5 && _pauseTime > 4f)
                {
                    bool held = Mathf.Abs(s.FightTime - _pauseAt) < 0.1f;
                    GameObject.Find("Resume").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    Debug.Log($"[AutoPlay] Pause: the fight {(held ? "stood still" : "RAN ON")}, menus {(_flow.Router.Visible ? "STILL OPEN" : "closed")}, screen {_flow.Router.Current.GetType().Name}");
                    _pauseStep = 6;
                }
                return;
            }

            var spar = _flow.Session.Spar;
            if (spar != null && spar.Tell > 0.7f && _sparShots < 3 && s.FightTime > _sparShotAt + 4f)
            {
                // The red warning on the floor, just before the strike
                Shot($"spar_tell_{_sparShots++}");
                _sparShotAt = s.FightTime;
            }
            if (s.Training && s.FightTime > 45f && _flow.Session.Trial == null)
            {
                if (spar != null)
                    Debug.Log($"[AutoPlay] Sparring: thrown={spar.Thrown} dodged={spar.Dodged} blocked={spar.Blocked} hit={spar.Hits} punished={spar.Punished} best={LocalPlayer.Data.SparBest} dummyHeading={s.Robots[1].Heading:0.00}");
                // Training never ends by itself: report, photograph and leave through the pause menu's way out
                Debug.Log($"[AutoPlay] Training: fight={s.FightTime:0.0}s dummy repairs={s.Robots[1].Repairs} player repairs={s.Robots[0].Repairs} " +
                          $"dealt={s.Robots[0].DamageDealt:0} dummyTook={s.Robots[1].DamageTaken:0} dummyDealt={s.Robots[1].DamageDealt:0} phase={s.Phase}");
                _flow.Leave();
                _matchIndex++;
                if (--_matchesLeft > 0) NextMatch();
                else Quit();
                return;
            }

            var series = _flow.MatchSeries;
            if (series != null)
            {
                int round = IronClash.Core.Matchmaking.Series.Round(series);
                if (round > 1 && s.Phase == MatchPhase.Countdown && s.PhaseTimer < 1.6f && _seriesShot < round * 2) { _seriesShot = round * 2; Shot($"s{round}_countdown"); }
                _roundOver = _flow.Session.RoundOnly ? _roundOver + Time.deltaTime : 0f;
                if (_flow.Session.RoundOnly && _roundOver > 0.9f && _seriesShot < round * 2 + 1)
                {
                    _seriesShot = round * 2 + 1;
                    Shot($"s{round}_round_end");
                    Debug.Log($"[AutoPlay] Series: round {round} to {s.Winner} ({s.Reason}, final blow phase skipped={s.SkipFinalBlow}) at {s.FightTime:0.0}s, score before {series.Wins[0]}-{series.Wins[1]}");
                }
                if (_flow.Session.RoundOnly) return; // between rounds: no results yet
            }
            var trial = _flow.Session.Trial;
            if (trial != null)
            {
                // A skill trial: a picture mid-way and of its result, then the next trial
                string id = trial.Def.Id;
                if (!trial.Done && !_trialMid && s.FightTime > 12f) { Shot($"trial_{id}_fight"); _trialMid = true; }
                if (!trial.Done) return;
                if (_flow.Router.Current is TrialResultScreen) _resultsFor += Time.deltaTime;
                if (!_shotResult && _resultsFor > 1.0f)
                {
                    Shot($"trial_{id}_result");
                    _shotResult = true;
                    var res = _flow.LastTrial;
                    Debug.Log($"[AutoPlay] Trial: {id} score={trial.Score} targets={string.Join("/", trial.Targets)} medal={res.Medal} newBest={res.NewBest} best={res.Best} " +
                              $"paid={string.Join("+", res.NewMedals.ConvertAll(m => $"{m.medal}:{m.reward.Amount} {m.reward.Currency}"))} coins={LocalPlayer.Balance(Currency.Coins)} cells={LocalPlayer.Balance(Currency.PowerCells)} " +
                              $"fight={s.FightTime:0.0}s dodged={_flow.Session.Spar?.Dodged} blocked={_flow.Session.Spar?.Blocked} hits={_flow.Session.Spar?.Hits} punished={_flow.Session.Spar?.Punished}");
                }
                if (_shotResult && _resultsFor > 1.6f)
                {
                    _matchIndex++;
                    if (--_matchesLeft > 0) NextMatch();
                    else Quit();
                }
                return;
            }
            if (s.IsOver)
            {
                _overTimer += Time.deltaTime;
                if (Has("-finishrating") && _finishShots < 14 && _overTimer > _finishShots * 0.2f) Shot($"finish_{_finishShots++:00}");
                if (!_shotRating && _overTimer > 0.6f) { Shot("3b_end"); _shotRating = true; }
                var pose = _flow.Session.Victory;
                if (!_shotPose && pose != null && pose.Age > 1.0f)
                {
                    Shot("3c_pose");
                    _shotPose = true;
                    Debug.Log($"[AutoPlay] Pose: winner={s.Winner} pose={pose.Id}");
                    var podium = _flow.Session.Podium;
                    if (podium != null) Debug.Log($"[AutoPlay] Podium: first={podium.Slots[0]} second={podium.Slots[1]} third={podium.Slots[2]} player place={s.Robots[0].Place}");
                }
                if (_flow.Battle.ResultsReady) _resultsFor += Time.deltaTime;
                if (!_shotResult && _resultsFor > 1.3f) // the results screen is up and its coins and XP have counted up
                {
                    Shot("4_results");
                    _shotResult = true;
                    if (_perf != null) Debug.Log($"[AutoPlay] Perf: quality={GameSettings.GraphicsQuality} {_perf.Report()}");
                    Debug.Log($"[AutoPlay] Result: winner={s.Winner} reason={s.Reason} finalBlow={s.FinalBlow} " +
                              $"hp0={s.Robots[0].HealthFraction:0.00} hp1={s.Robots[1].HealthFraction:0.00} fight={s.FightTime:0.0}s " +
                              $"fps~{1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0} traits={string.Join(",", System.Linq.Enumerable.Select(_traits, t => t.Key + ":" + t.Value))} trailPuffs={Fx.TrailPuffs}");
                    Fx.TrailPuffs = 0;
                    var pay = _flow.LastPay;
                    if (pay != null)
                        Debug.Log($"[AutoPlay] Pay: match={pay.Match} firstWin={pay.FirstWin} streak={pay.Streak} level={LocalPlayer.Data.Level} " +
                                  $"levelRewards={string.Join("+", pay.LevelRewards.ConvertAll(r => $"{r.Amount} {r.Currency}"))} " +
                                  $"missions={string.Join("+", pay.Missions.ConvertAll(m => m.Kind.ToString()))}{(pay.AllMissions ? " (all)" : "")} " +
                                  $"today={string.Join(",", LocalPlayer.Data.Missions.Today.ConvertAll(m => $"{m.Kind}{(m.RobotId == "" ? "" : ":" + m.RobotId)} {m.Progress}/{m.Goal}"))} " +
                                  $"mastery={pay.MasteryRobot}+{pay.MasteryPoints}{(pay.MasteryRanks.Count > 0 ? " ranks=" + string.Join("/", pay.MasteryRanks) : "")}" +
                                  (pay.GauntletRun != null ? $" gauntlet={pay.GauntletRun.Outcome} round={pay.GauntletRun.Round} coins={pay.Gauntlet} score={pay.GauntletRun.Score} health={pay.GauntletRun.HealthNext:0.00} milestones={pay.GauntletRun.Milestones.Count}" : "") +
                                  (series != null ? $" series={series.Wins[0]}-{series.Wins[1]} rounds={series.Rounds.Count} winner={IronClash.Core.Matchmaking.Series.Winner(series)} bonus={pay.SeriesBonus} lastSkip={s.SkipFinalBlow}" : "") +
                                  (pay.CircuitRun != null ? $" circuit={pay.CircuitRun.EventId} met={System.Convert.ToString(pay.CircuitRun.Met, 2)} new={pay.CircuitRun.NewStars} coins={pay.Circuit} prizes={pay.CircuitRun.Prizes.Count} opened={pay.CircuitRun.Opened} total={IronClash.Core.Matchmaking.Circuit.TotalStars(LocalPlayer.Data.Circuit)} place={s.Robots[0].Place}" : ""));
                    if (Has("-testdrive"))
                    {
                        string after = DriveSnapshot();
                        Debug.Log($"[AutoPlay] TestDrive: robot={_flow.LastSetup.PlayerRobot} addOns={string.Join("+", _flow.LastSetup.PlayerAddOns)} foe={_flow.LastSetup.OpponentRobot} " +
                                  $"{(after == _driveBefore ? "unchanged" : "CHANGED " + _driveBefore + " -> " + after)}");
                    }
                    var t = s.Robots[0].Tally;
                    Debug.Log($"[AutoPlay] Stats: dealt={t.Dealt:0} (sim {s.Robots[0].DamageDealt:0}) taken={t.Taken:0} (sim {s.Robots[0].DamageTaken:0}) " +
                              $"weapons={string.Join(",", System.Linq.Enumerable.Where(System.Linq.Enumerable.Range(0, t.ByWeapon.Length), i => t.ByWeapon[i] > 0f).Select(i => (IronClash.Core.Data.WeaponType)i + ":" + t.ByWeapon[i].ToString("0")))} " +
                              $"ram={t.Ramming:0} burn={t.Burning:0} landed={string.Join("/", System.Array.ConvertAll(t.DealtTo, v => v.ToString("0")))} soaked={t.Soaked:0} " +
                              $"combos={t.Combos} best={t.BestCombo} foe_combos={s.Robots[1].Tally.Combos}");
                    var net = _flow.Session.Online;
                    if (net != null)
                        Debug.Log($"[AutoPlay] Net: slot={net.Slot} snapshots={net.Snapshots} mean correction={100.0 * net.TotalCorrection / Mathf.Max(1, net.Snapshots):0.00}cm worst={net.WorstCorrection:0.00}m");
                }
                // The fight's statistics, opened from the results
                if (_shotResult && !_shotStats && _resultsFor > 1.6f && GameObject.Find("Stats") != null)
                {
                    GameObject.Find("Stats").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    _shotStats = true;
                    _statsAt = _resultsFor;
                }
                if (_shotStats && _statsAt > 0f && _resultsFor > _statsAt + 0.5f)
                {
                    Shot("4b_stats"); // taken at the end of this frame: the panel closes a moment later
                    _statsAt = -_resultsFor;
                }
                bool statsDone = _shotStats && _statsAt < 0f && _resultsFor > -_statsAt + 0.3f;
                if (statsDone) _flow.Router.CloseModal();
                // -replay: "Replay KO" pressed, the replay photographed, and its end compared with the fight's own
                if (Has("-replay") && _replayStage < 2 && _resultsFor > 1.7f && (!_shotStats || statsDone))
                {
                    if (_replayStage == 0)
                    {
                        var button = GameObject.Find("Replay");
                        if (button == null) { _replayStage = 2; Debug.Log("[AutoPlay] Replay: none (no knockout)"); }
                        else
                        {
                            _replayEnd = EndOf(s);
                            button.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                            _replayStage = 1;
                            _replayFor = 0f;
                        }
                    }
                    else
                    {
                        var after = EndOf(_flow.Session.State);
                        Debug.Log($"[AutoPlay] Replay: {(after == _replayEnd ? "same end" : "DIFFERENT " + _replayEnd + " -> " + after)} shots={_replayShots} seconds={_replayFor:0.0}");
                        Shot("5z_after_replay");
                        _replayStage = 2;
                        _resultsFor = 1.7f;
                    }
                    return;
                }
                if (_resultsFor > 1.7f && (!_shotStats || statsDone))
                {
                    _matchIndex++;
                    if (--_matchesLeft > 0) NextMatch();
                    else if (NewPlayer) RobotTour();
                    else Quit();
                }
            }
            else if (_matchTime > 400f)
            {
                Debug.LogError("[AutoPlay] Match did not finish in time");
                Quit();
            }
        }

        static void Quit()
        {
            Debug.Log("[AutoPlay] Done");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(0);
#endif
        }

        /// <summary>Gives a robot at least the points of a mastery rank (autoplay only: nothing is paid for it).</summary>
        static void Mastered(string robotId, int rank)
        {
            int need = IronClash.Core.Progression.Mastery.PointsFor(rank) - LocalPlayer.MasteryOf(robotId).Points;
            if (need > 0) IronClash.Core.Progression.Mastery.Add(LocalPlayer.Data.Mastery, robotId, need);
        }

        /// <summary>How a fight ended, to tell a replay's end from the fight's own.</summary>
        static string EndOf(IronClash.Core.Combat.MatchState s) => s == null ? "none" :
            $"tick={s.Tick} winner={s.Winner} reason={s.Reason} blow={s.FinalBlow} hp={s.Robots[0].Health:0.000}/{s.Robots[1].Health:0.000} pos={s.Robots[0].Pos.X:0.000},{s.Robots[0].Pos.Y:0.000}";
    }
}
