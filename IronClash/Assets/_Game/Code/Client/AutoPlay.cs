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
    ///   IronClash.exe -autoplay -shotdir C:\path\to\shots [-matches 3] [-screensshot] [-uikitshot] [-wearshot robot_id] [-touchui]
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
        string _kitShot;
        GameObject _kit;
        bool _shotFight, _shotLate, _shotFinal, _shotResult, _shotCount, _shotGo, _shotRating, _shotVersus;
        float _matchTime, _versusTime;
        bool _matchStarted, _begun;

        // Menu tour: (screen to open, file name)
        readonly Queue<(Action open, string name)> _tour = new Queue<(Action, string)>();
        float _tourWait;
        bool _touring;

        public static bool Requested => Environment.GetCommandLineArgs().Contains("-autoplay");

        static bool Has(string flag) => Environment.GetCommandLineArgs().Contains(flag);

        static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        public void Init(GameFlow flow)
        {
            _flow = flow;
            // Unattended runs must not pause when the window loses focus (a desktop player pauses by default).
            Application.runInBackground = true;
            PlayerInput.ForceTouchUi = Has("-touchui");
            _dir = Arg("-shotdir", Path.Combine(Application.persistentDataPath, "autoplay"));
            Directory.CreateDirectory(_dir);
            _matchesLeft = int.TryParse(Arg("-matches", "1"), out var n) ? n : 1;
            _flow.Autopilot = () => new BotBrain(0, BotDifficulty.Hard, (uint)(_matchIndex + 99));

            // -tutorial: play the First Fight and the name screen like a new player; otherwise skip straight to Home
            _tutorial = Has("-tutorial");
            if (!_tutorial)
            {
                LocalPlayer.Data.TutorialDone = true;
                LocalPlayer.Data.Name = "Autoplay";
                LocalPlayer.Save();
            }

            if (Has("-uikitshot")) { _kit = UI.UiKitPreview.Build(); _kitWait = 1.2f; _kitShot = "uikit.png"; }
            else if (Has("-wearshot")) { _kit = WearPreview.Build(Arg("-wearshot", "brawler_bolt")); _kitWait = 1.5f; _kitShot = "wear.png"; }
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
                LocalPlayer.Grant(IronClash.Core.Economy.Currency.WeaponCores, 2);
                var bolt = d.Robots.Find(x => x.DefId == "brawler_bolt"); // a paint job to see in the garage and in battle
                bolt.Paint.SecondaryColor = 0xC9A227FF;
                bolt.Paint.FinishId = "metallic";
                LocalPlayer.Save();

                var r = _flow.Router;
                _tour.Enqueue((() => { }, "screen_home"));
                _tour.Enqueue((() => r.Push(new ModeSelectScreen()), "screen_mode"));
                _tour.Enqueue((() => r.Push(new PracticeSetupScreen()), "screen_practice"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new GarageScreen()); }, "screen_garage"));
                _tour.Enqueue((() => r.Push(new SettingsScreen()), "screen_settings"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new WorkshopScreen()); }, "screen_workshop"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new InventoryScreen()); }, "screen_inventory"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new CraftingScreen()); }, "screen_crafting"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ShopScreen()); }, "screen_shop"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new DailyRewardsScreen()); }, "screen_daily"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new FriendsScreen()); }, "screen_friends"));
                _tour.Enqueue((() => { r.Reset(new HomeScreen()); r.Push(new ProfileScreen()); }, "screen_profile"));
                _tour.Enqueue((() => r.Reset(new HomeScreen()), null));
                _touring = true;
                _tourWait = 1.5f;
            }
        }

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
                if (_tutShots < at.Length && _tutTime > at[_tutShots]) ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"tutorial_{++_tutShots}.png"));
                return true;
            }
            if (current is SplashScreen) return true;
            if (current is NameScreen)
            {
                _tutTime += Time.deltaTime;
                if (_tutShots < 5) { _tutTime = 0f; _tutShots = 5; return true; }
                if (_tutTime > 1.2f && _tutShots == 5) { ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "tutorial_name.png")); _tutShots = 6; }
                if (_tutTime > 1.8f) { LocalPlayer.Data.Name = "Autoplay"; LocalPlayer.Save(); _flow.Router.Reset(new HomeScreen()); }
                return true;
            }
            return false;
        }

        void NextMatch()
        {
            var rnd = new System.Random(_matchIndex * 7919 + 17);
            var robots = GameData.Robots;
            var a = robots[_matchIndex % robots.Count];
            var b = robots[(_matchIndex + 2) % robots.Count];
            // The player's robot goes through the real profile: select it and fit two random add-ons
            var mine = LocalPlayer.Data.Robots.Find(r => r.DefId == a.Id);
            LocalPlayer.Select(mine);
            var ids = MatchSetup.RandomAddOns(a, rnd.Next);
            LocalPlayer.Fit(mine, ids.ConvertAll(id => LocalPlayer.Data.AddOns.Find(x => x.DefId == id)));
            var setup = _flow.SetupFor(b.Id, MatchSetup.RandomAddOns(b, rnd.Next), Arenas.All[_matchIndex % Arenas.All.Count], BotDifficulty.Hard);
            _flow.ToHome();
            _flow.Versus(setup, MatchMode.Practice);
            _shotFight = _shotLate = _shotFinal = _shotResult = _shotCount = _shotGo = _shotRating = _shotVersus = false;
            _overTimer = 0f;
            _matchTime = 0f;
            _versusTime = 0f;
            _matchStarted = false;
            Debug.Log($"[AutoPlay] Match {_matchIndex + 1}: {a.Name}+[{string.Join(",", setup.PlayerAddOns)}] vs {b.Name}+[{string.Join(",", setup.OpponentAddOns)}] in {setup.Arena.Name}");
        }

        void Shot(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"m{_matchIndex + 1}_{name}.png"));

        void Update()
        {
            if (_kit != null)
            {
                _kitWait -= Time.deltaTime;
                if (_kitWait <= 0f && _kitWait > -1f) { ScreenCapture.CaptureScreenshot(Path.Combine(_dir, _kitShot)); _kitWait = -1f; return; }
                if (_kitWait <= -1f) { Destroy(_kit); _kit = null; }
                return;
            }
            if (!_begun && Onboarding()) return;
            if (_touring)
            {
                _tourWait -= Time.deltaTime;
                if (_tourWait > 0f) return;
                if (_tour.Count == 0) { _touring = false; return; }
                var step = _tour.Peek();
                if (_tourWait > -0.5f)
                {
                    // Photograph the current screen, then open the next one
                    if (step.name != null) ScreenCapture.CaptureScreenshot(Path.Combine(_dir, step.name + ".png"));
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
                NextMatch();
                return;
            }

            var s = _flow.Session.State;
            if (s == null)
            {
                // Versus intro
                _versusTime += Time.deltaTime;
                if (!_shotVersus && _versusTime > 1.2f) { Shot("0_versus"); _shotVersus = true; }
                return;
            }
            _matchStarted = true;
            _matchTime += Time.deltaTime;

            if (!_shotCount && s.Phase == MatchPhase.Countdown && s.PhaseTimer < 1.6f) { Shot("0a_countdown"); _shotCount = true; }
            if (!_shotGo && s.Phase == MatchPhase.Fighting && s.FightTime > 0.35f) { Shot("0b_fight"); _shotGo = true; }
            if (!_shotFight && s.Phase == MatchPhase.Fighting && s.FightTime > 6f) { Shot("1_fight"); _shotFight = true; }
            if (!_shotLate && s.Phase == MatchPhase.Fighting && s.FightTime > 25f) { Shot("2_later"); _shotLate = true; }
            if (!_shotFinal && s.Phase == MatchPhase.FinalBlow && s.FinalBlowElapsed > 0.15f) { Shot("3_finalblow"); _shotFinal = true; }

            if (s.IsOver)
            {
                _overTimer += Time.deltaTime;
                if (!_shotRating && _overTimer > 0.6f) { Shot("3b_end"); _shotRating = true; }
                if (!_shotResult && _overTimer > 2.4f) // the results screen is up after the banner moment
                {
                    Shot("4_results");
                    _shotResult = true;
                    Debug.Log($"[AutoPlay] Result: winner={s.Winner} reason={s.Reason} finalBlow={s.FinalBlow} " +
                              $"hp0={s.Robots[0].HealthFraction:0.00} hp1={s.Robots[1].HealthFraction:0.00} fight={s.FightTime:0.0}s " +
                              $"fps~{1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0}");
                }
                if (_overTimer > 3.2f)
                {
                    _matchIndex++;
                    if (--_matchesLeft > 0) NextMatch();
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
