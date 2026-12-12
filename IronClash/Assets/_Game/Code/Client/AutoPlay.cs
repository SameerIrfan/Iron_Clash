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
    ///   IronClash.exe -autoplay -shotdir C:\path\to\shots [-matches 3] [-screensshot] [-uikitshot] [-wearshot robot_id] [-tiershot] [-paintshot] [-training] [-connect host:port [-joincancel] [-room create:CODE or join:CODE]] [-robot n] [-profile name] [-netlag ms] [-netloss percent] [-touchui] [-pause]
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
        bool _shotFight, _shotLate, _shotFinal, _shotResult, _shotCount, _shotGo, _shotRating, _shotVersus, _shotStats, _shotPose;
        float _matchTime, _versusTime;
        bool _matchStarted, _begun;
        bool _shotLeft;
        // -rumble: pictures at fixed moments of a Scrap Rumble (the landing spot, the drop, the crowd, the pits) and when the player is out
        static readonly (float at, string name)[] RumbleShots = { (10.6f, "r1_spot"), (12.25f, "r2_drop"), (12.7f, "r3_landed"), (40f, "r4_crowd"), (70f, "r5_more"), (100f, "r6_pits"), (125f, "r7_late") };
        int _rumbleShot;
        bool _shotOut;
        float _leftFor;

        // Menu tour: (screen to open, file name)
        readonly Queue<(Action open, string name)> _tour = new Queue<(Action, string)>();
        float _tourWait;
        bool _touring;

        /// <summary>-finishrating n plays every Final Blow as that rating (2 Missed ... 5 Perfect are 1..4; 0 = as earned).</summary>
        public static int FinishRating { get; private set; }
        /// <summary>-finishweapon X: the finishing move of weapon X (a WeaponType name), whatever scored the knockout.</summary>
        public static string FinishWeapon { get; private set; }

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

        static bool Has(string flag) => Environment.GetCommandLineArgs().Contains(flag);

        /// <summary>Two runs side by side (an online match) need a profile each.</summary>
        public static string ProfileFile => $"player-autoplay{Arg("-profile", "")}.json";

        public static string EventsFile => $"autoplay-events{Arg("-profile", "")}.jsonl";

        /// <summary>-tuning: try these balance numbers (a run without it uses the built-in ones).</summary>
        public static string TuningPath => Requested ? Arg("-tuning", null) : null;

        static string Arg(string name, string fallback)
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
            // Unattended runs must not pause when the window loses focus (a desktop player pauses by default).
            Application.runInBackground = true;
            PlayerInput.ForceTouchUi = Has("-touchui");
            // -quality 0..2: this run's graphics level; -perf: measure each match (with -uncapped, as fast as the machine can draw)
            if (int.TryParse(Arg("-quality", ""), out int quality)) GameSettings.ForceQuality(quality);
            if (Has("-perf")) _perf = PerfMeter.Create(transform);
            if (Has("-uncapped")) GameSettings.Uncap();
            _dir = Arg("-shotdir", Path.Combine(Application.persistentDataPath, "autoplay"));
            Directory.CreateDirectory(_dir);
            _matchesLeft = int.TryParse(Arg("-matches", "1"), out var n) ? n : 1;
            _flow.Autopilot = () => new BotBrain(0, BotDifficulty.Hard, (uint)(_matchIndex + 99));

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
            else if (Has("-tiershot")) { _kit = TierPreview.Build(); _kitWait = 1.5f; _kitShot = "tiers.png"; }
            else if (Has("-paintshot")) { _kit = PaintPreview.Build(); _kitWait = 1.5f; _kitShot = "paint.png"; }
            else if (Has("-reachshot"))
            {
                string page = Arg("-reachshot", "base");
                if (page.StartsWith("-")) page = "base";
                _kit = ReachPreview.Build(page); _kitWait = 1.5f; _kitShot = "reach_" + page + ".png";
            }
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
                bolt.Paint.FinishId = "metallic";
                bolt.Paint.PatternId = "flames";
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
                _tour.Enqueue((() => r.Push(new PracticeSetupScreen()), "screen_practice"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new JoinScreen()); }, "screen_join"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new FriendlyScreen()); }, "screen_friendly"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new GarageScreen()); }, "screen_garage"));
                for (int t = 0; t < 5; t++)
                {
                    int tab = t;
                    _tour.Enqueue((() => (r.Current as GarageScreen)?.ShowPaint(tab), "screen_paint" + tab));
                }
                _tour.Enqueue((() => _flow.Showcase.PlayPose("rearup"), "screen_paint_pose_play"));
                _tour.Enqueue((() => r.Push(new SettingsScreen()), "screen_settings"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new SettingsScreen(1)); }, "screen_settings_controls"));
                _tour.Enqueue((() => r.Push(new ControlLayoutScreen()), "screen_controls_layout"));
                // A moved button, then put back at once: these are the device's own settings
                _tour.Enqueue((() => { GameSettings.SetButtonAt(PlayerInput.BoostButton, new Vector2(330f, 620f)); r.Back(); r.Push(new ControlLayoutScreen()); }, "screen_controls_moved"));
                _tour.Enqueue((() => { GameSettings.SetButtonAt(PlayerInput.BoostButton, null); r.Back(); }, "screen_settings_controls_after"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new SettingsScreen(SettingsScreen.AboutTabIndex)); }, "screen_about"));
                _tour.Enqueue((() => r.Push(new CreditsScreen()), "screen_credits"));
                _tour.Enqueue((() => { if (r.Current is CreditsScreen c) c.List.verticalNormalizedPosition = 0f; }, "screen_credits_end"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new WorkshopScreen()); }, "screen_workshop"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new InventoryScreen()); }, "screen_inventory"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new CraftingScreen()); }, "screen_crafting"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ShopScreen()); }, "screen_shop"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ShopScreen(ShopScreen.RobotsTab)); }, "screen_shop_robots"));
                _tour.Enqueue((() => (r.Current as ShopScreen)?.ShowRobot("jugg_bulwark"), "screen_shop_detail"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new DailyRewardsScreen()); }, "screen_daily"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new FriendsScreen()); }, "screen_friends"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ProfileScreen()); }, "screen_profile"));
                void Click(string name) => GameObject.Find(name).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                _tour.Enqueue((() => Click("BattleStats"), "screen_profile_stats"));
                _tour.Enqueue((() => { r.CloseModal(); r.Push(new RivalsScreen()); }, "screen_rivals"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new GarageScreen()); Click("Best"); }, "screen_garage_best"));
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
                _touring = true;
                _tourWait = 1.5f;
            }
        }

        PerfMeter _perf;
        int _pauseStep;
        float _pauseTime, _pauseAt;
        bool _perfListed;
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
            _tour.Enqueue((() => Press("Act4"), "robot_10_confirm"));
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
            var a = robots[(_matchIndex + first) % robots.Count];
            var b = robots[(_matchIndex + 2) % robots.Count];
            // The player's robot goes through the real profile: select it and fit two random add-ons
            var mine = NewPlayer ? LocalPlayer.SelectedRobot : LocalPlayer.Data.Robots.Find(r => r.DefId == a.Id);
            LocalPlayer.Select(mine);
            if (!NewPlayer)
            {
                var ids = MatchSetup.RandomAddOns(a, rnd.Next);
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
            var setup = Has("-rumble") ? _flow.RumbleSetup() : Has("-testdrive") ? _flow.TestDriveSetup(robots[(_matchIndex + 3) % robots.Count]) : Has("-challenge") ? _flow.ChallengeSetup() : Has("-quickmatch") ? _flow.QuickMatchSetup() : _flow.SetupFor(b.Id, MatchSetup.RandomAddOns(b, rnd.Next), Arenas.All[_matchIndex % Arenas.All.Count], BotDifficulty.Hard);
            setup.Training = Has("-training");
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
            else _flow.Versus(setup, Has("-rumble") ? MatchMode.Rumble : Has("-quickmatch") ? MatchMode.BotBackfill : MatchMode.Practice);
            _rumbleShot = 0;
            _shotOut = false;
            if (setup.Rumble)
                Debug.Log("[AutoPlay] Rumble line-up: " + string.Join(", ", setup.Rumblers.ConvertAll(e => $"{e.Rival?.Name ?? "?"} in {e.Robot} lv{e.Level + 1} {e.Difficulty}")));
            _shotFight = _shotLate = _shotFinal = _shotResult = _shotCount = _shotGo = _shotRating = _shotVersus = _shotStats = _shotPose = false;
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
        }

        // A full-screen capture stalls the frame it lands in (about 70 ms at 3120 x 1440 on the phone); the perf meter
        // skips those frames so the numbers are the game's, not the test's
        static int _capturedAt = -100;

        void Shot(string name) => Capture(Path.Combine(_dir, $"m{_matchIndex + 1}_{name}.png"));

        void Update()
        {
            if (_kit != null)
            {
                _kitWait -= Time.deltaTime;
                if (_kitWait <= 0f && _kitWait > -1f) { Capture(Path.Combine(_dir, _kitShot)); _kitWait = -1f; return; }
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
            if (!_shotLate && s.Phase == MatchPhase.Fighting && s.FightTime > 25f) { Shot("2_later"); _shotLate = true; }
            if (!_shotFinal && s.Phase == MatchPhase.FinalBlow && s.FinalBlowElapsed > 0.15f) { Shot("3_finalblow"); _shotFinal = true; }
            if (s.Rumble != null && s.Phase == MatchPhase.Fighting && _rumbleShot < RumbleShots.Length && s.FightTime > RumbleShots[_rumbleShot].at) Shot(RumbleShots[_rumbleShot++].name);
            if (s.Rumble != null && !_shotOut && _flow.Session.PlayerOut && s.Robots[0].Out) { _shotOut = true; _traitShotAt = Time.unscaledTime + 0.4f; _traitShotName = "r8_you_out"; }
            // -finishrating: the slow-motion standoff behind the timing bar, a few times over
            if (Has("-finishrating") && s.Phase == MatchPhase.FinalBlow && _standoffShots < 6 && s.FinalBlowElapsed > 0.3f + 0.3f * _standoffShots) Shot($"3_standoff_{_standoffShots++}");

            // -pause: opens the pause menu in the fight, looks at it, and goes on with Resume
            if (Has("-pause") && s.FightTime > 4f && _pauseStep < 3)
            {
                _pauseTime += Time.unscaledDeltaTime;
                if (_pauseStep == 0) { _flow.Pause(); _pauseAt = s.FightTime; _pauseTime = 0f; _pauseStep = 1; }
                else if (_pauseStep == 1 && _pauseTime > 1f) { Shot("8_pause"); _pauseStep = 2; }
                else if (_pauseStep == 2 && _pauseTime > 2f)
                {
                    bool held = Mathf.Abs(s.FightTime - _pauseAt) < 0.1f;
                    GameObject.Find("Resume").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    Debug.Log($"[AutoPlay] Pause: the fight {(held ? "stood still" : "RAN ON")}, menus {(_flow.Router.Visible ? "STILL OPEN" : "closed")}, screen {_flow.Router.Current.GetType().Name}");
                    _pauseStep = 3;
                }
                return;
            }

            if (s.Training && s.FightTime > 45f)
            {
                // Training never ends by itself: report, photograph and leave through the pause menu's way out
                Debug.Log($"[AutoPlay] Training: fight={s.FightTime:0.0}s dummy repairs={s.Robots[1].Repairs} player repairs={s.Robots[0].Repairs} " +
                          $"dealt={s.Robots[0].DamageDealt:0} dummyTook={s.Robots[1].DamageTaken:0} dummyDealt={s.Robots[1].DamageDealt:0} phase={s.Phase}");
                _flow.Leave();
                _matchIndex++;
                if (--_matchesLeft > 0) NextMatch();
                else Quit();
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
                }
                if (_flow.Battle.ResultsReady) _resultsFor += Time.deltaTime;
                if (!_shotResult && _resultsFor > 1.3f) // the results screen is up and its coins and XP have counted up
                {
                    Shot("4_results");
                    _shotResult = true;
                    if (_perf != null) Debug.Log($"[AutoPlay] Perf: quality={GameSettings.GraphicsQuality} {_perf.Report()}");
                    Debug.Log($"[AutoPlay] Result: winner={s.Winner} reason={s.Reason} finalBlow={s.FinalBlow} " +
                              $"hp0={s.Robots[0].HealthFraction:0.00} hp1={s.Robots[1].HealthFraction:0.00} fight={s.FightTime:0.0}s " +
                              $"fps~{1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0} traits={string.Join(",", System.Linq.Enumerable.Select(_traits, t => t.Key + ":" + t.Value))}");
                    var pay = _flow.LastPay;
                    if (pay != null)
                        Debug.Log($"[AutoPlay] Pay: match={pay.Match} firstWin={pay.FirstWin} streak={pay.Streak} level={LocalPlayer.Data.Level} " +
                                  $"levelRewards={string.Join("+", pay.LevelRewards.ConvertAll(r => $"{r.Amount} {r.Currency}"))} " +
                                  $"missions={string.Join("+", pay.Missions.ConvertAll(m => m.Kind.ToString()))}{(pay.AllMissions ? " (all)" : "")} " +
                                  $"today={string.Join(",", LocalPlayer.Data.Missions.Today.ConvertAll(m => $"{m.Kind}{(m.RobotId == "" ? "" : ":" + m.RobotId)} {m.Progress}/{m.Goal}"))}");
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
    }
}
