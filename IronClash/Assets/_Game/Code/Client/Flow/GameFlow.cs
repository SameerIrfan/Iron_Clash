using System;
using System.Collections.Generic;
using IronClash.Client.UI;
using IronClash.Client.UI.Screens;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using UnityEngine;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// Runs the approved screen flow (Docs/ScreenFlow.md): Home and the hub screens, mode select, versus intro,
    /// battle, results, and back. Owns the menus (UiRouter), the menu robot (Showcase) and the battle (PracticeSession + Hud).
    /// </summary>
    public sealed class GameFlow : MonoBehaviour
    {
        public static GameFlow Instance { get; private set; }

        public UiRouter Router { get; private set; }
        public PracticeSession Session { get; private set; }
        public Hud Battle { get; private set; }
        public Showcase Showcase { get; private set; }
        public CameraRig Cam { get; private set; }

        /// <summary>The match being played (for rewards, play again and results).</summary>
        public MatchSetup LastSetup { get; private set; }
        public MatchMode LastMode { get; private set; }
        public long LastCoins { get; private set; }
        public float LastConditionBefore { get; private set; }
        /// <summary>The First Fight tutorial is running.</summary>
        public bool Tutorial { get; private set; }
        public int LastXp { get; private set; }

        bool _inBattle, _resultsShown;
        /// <summary>Autoplay: an AI drives the player's robot in every match.</summary>
        public System.Func<BotBrain> Autopilot;
        Vector2 _lastPointer;
        bool _dragging;

        public void Init(PracticeSession session, Hud battle, CameraRig cam, Fx fx)
        {
            Instance = this;
            Session = session;
            Battle = battle;
            Cam = cam;
            Router = UiRouter.Create(transform, cam.Cam);
            Coach = TutorialCoach.Create(transform, session);
            Showcase = Showcase.Create(transform, fx, cam.Cam);
            Battle.PauseRequested += Pause;
            Router.BackAtRoot += () => Router.Confirm(L.T("home.quit_confirm"), "home.quit", Application.Quit);
            GameAudio.Music("music_menu");
            Router.Reset(new SplashScreen());
        }

        // ---------- Matches ----------

        /// <summary>The player's selected robot and its fitted add-ons, against a chosen opponent.</summary>
        public MatchSetup SetupFor(string opponentId, List<string> opponentAddOns, ArenaDef arena, BotDifficulty difficulty)
        {
            var me = LocalPlayer.SelectedRobot;
            return new MatchSetup
            {
                PlayerRobot = me.DefId,
                PlayerLevel = me.Level,
                PlayerAddOns = LocalPlayer.FittedIds(me),
                PlayerPaintJob = me.Paint,
                OpponentRobot = opponentId,
                OpponentAddOns = opponentAddOns,
                Arena = arena,
                Difficulty = difficulty,
            };
        }

        /// <summary>A bot opponent at roughly the player's strength (Quick Match backfill until servers exist).</summary>
        public MatchSetup QuickMatchSetup()
        {
            var me = LocalPlayer.SelectedRobot;
            var pool = new List<RobotDef>(GameData.Robots).FindAll(r => r.Id != me.DefId && Mathf.Abs((int)r.Tier - (int)me.Def.Tier) <= 1);
            if (pool.Count == 0) pool = new List<RobotDef>(GameData.Robots);
            var opp = pool[UnityEngine.Random.Range(0, pool.Count)];
            var arena = Arenas.All[UnityEngine.Random.Range(0, Arenas.All.Count)];
            return SetupFor(opp.Id, MatchSetup.RandomAddOns(opp, n => UnityEngine.Random.Range(0, n)), arena, BotDifficulty.Normal);
        }

        /// <summary>Shows the versus intro, then starts the fight.</summary>
        public void Versus(MatchSetup setup, MatchMode mode) => Router.Push(new VersusScreen(setup, mode));

        public void StartMatch(MatchSetup setup, MatchMode mode)
        {
            // Competitive matches start at the robot's lasting condition (GDD 3.3); Practice is always at full health.
            setup.PlayerCondition = MatchRewards.AppliesPersistentDamage(mode) ? LocalPlayer.SelectedRobot.Condition : 1f;
            LastSetup = setup;
            LastMode = mode;
            _inBattle = true;
            _resultsShown = false;
            Showcase.Hide();
            Router.Hide();
            Session.Paused = false;
            Session.Begin(setup);
            GameAudio.Music("music_battle");
            if (Autopilot != null) Session.Autopilot = Autopilot();
            Router.SuppressBackground = true;
            Battle.Show(true);
        }

        /// <summary>
        /// The forced First Fight (approved decision 4): the starter robot against a weakened, easy Dart in the Scrap Yard,
        /// with the coach teaching driving, attacking, rear hits, hazards and the Final Blow.
        /// </summary>
        public void StartTutorial()
        {
            Tutorial = true;
            var setup = SetupFor("striker_dart", new List<string>(), Arenas.ScrapYard, BotDifficulty.Easy);
            setup.OpponentCondition = 0.4f;
            Coach.Begin();
            StartMatch(setup, MatchMode.Practice);
        }

        void FinishTutorial()
        {
            Tutorial = false;
            Coach.End();
            LocalPlayer.Data.TutorialDone = true;
            LocalPlayer.Save();
            EndBattle();
            Router.Reset(new NameScreen());
        }

        public TutorialCoach Coach { get; private set; }

        /// <summary>Is the selected robot fit for a competitive match? Shows the reason if not.</summary>
        public bool ReadyForCompetitive()
        {
            var me = LocalPlayer.SelectedRobot;
            if (LocalPlayer.InRepair(me)) { Router.Toast(L.T("play.in_repair", me.Def.Name)); return false; }
            if (!IronClash.Core.Progression.Condition.CanEnterCompetitive(me)) { Router.Toast(L.T("play.critical", me.Def.Name)); return false; }
            return true;
        }

        public void Pause()
        {
            if (!_inBattle || Session.State == null || Session.State.IsOver) return;
            Session.Paused = LastMode == MatchMode.Practice; // online matches keep running while the menu is open
            Router.ShowMenus();
            Router.Push(new PauseScreen());
        }

        public void Resume()
        {
            Session.Paused = false;
            Router.Back();
            Router.Hide();
        }

        /// <summary>Leaving early: a loss online (forfeit), nothing in Practice.</summary>
        public void Leave()
        {
            if (Session.State != null && !Session.State.IsOver && LastMode != MatchMode.Practice)
                LocalPlayer.RecordMatch(LastMode, false, false, FinalBlowRating.None);
            EndBattle();
            Router.Reset(new HomeScreen());
        }

        public void PlayAgain()
        {
            var setup = LastMode == MatchMode.Practice ? LastSetup : QuickMatchSetup();
            EndBattle();
            Router.Reset(new HomeScreen());
            Versus(setup, LastMode);
        }

        public void ToHome()
        {
            EndBattle();
            Router.Reset(new HomeScreen());
        }

        public void ToGarage()
        {
            EndBattle();
            Router.Reset(new HomeScreen());
            Router.Push(new GarageScreen());
        }

        void EndBattle()
        {
            _inBattle = false;
            Session.Paused = false;
            Session.End();
            Battle.Show(false);
            Router.SuppressBackground = false;
            GameAudio.Music("music_menu");
            Router.ShowMenus();
        }

        void Update()
        {
            if (_inBattle)
            {
                if (!_resultsShown && Battle.ResultsReady)
                {
                    _resultsShown = true;
                    var s = Session.State;
                    bool won = s.Winner == 0, draw = s.Reason == WinReason.Draw;
                    int xpBefore = LocalPlayer.Data.Xp, levelBefore = LocalPlayer.Data.Level;
                    LastConditionBefore = LocalPlayer.SelectedRobot.Condition;
                    LastCoins = LocalPlayer.RecordMatch(LastMode, won, draw, won ? s.FinalBlow : FinalBlowRating.None, s.Robots[0].HealthFraction);
                    if (Tutorial) { FinishTutorial(); return; }
                    LastXp = (int)MatchRewards.Xp(LastMode, won);
                    Router.ShowMenus();
                    Router.Push(new ResultsScreen());
                }
                return;
            }

            // Menu robot: shown where the current screen wants it, turned by dragging
            var at = Router.ShowcaseAt;
            if (at.HasValue)
            {
                var me = LocalPlayer.SelectedRobot;
                Showcase.Show(me.DefId, me.Level, LocalPlayer.FittedIds(me), me.Paint, me.Condition);
                bool drag = PointerDrag(out float dx);
                if (drag) Showcase.Drag(dx);
                Showcase.Tick(at.Value, autoSpin: !drag && Router.Current is HomeScreen, Router.BackgroundName);
            }
            else
            {
                Showcase.Hide();
                Cam.Overview(Vector3.zero);
            }
        }

        /// <summary>A horizontal drag on the right part of the screen (where the robot stands).</summary>
        bool PointerDrag(out float dx)
        {
            dx = 0f;
            var p = UnityEngine.InputSystem.Pointer.current;
            if (p == null || !p.press.isPressed) { _dragging = false; return false; }
            var pos = p.position.ReadValue();
            if (!_dragging)
            {
                _dragging = pos.x > UnityEngine.Screen.width * 0.45f;
                _lastPointer = pos;
                return false;
            }
            dx = pos.x - _lastPointer.x;
            _lastPointer = pos;
            return true;
        }
    }
}
