using System;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Battle UI: the concept-art top HUD (BattleHud), banners, bars and touch controls (BattleOverlay), call-outs that
    /// teach the hit-zone rules, and the pause button. Menus and results are uGUI screens run by Flow.GameFlow.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        PracticeSession _session;
        BattleHud _battleHud;
        BattleOverlay _overlay;
        MatchState _hudBoundTo;
        UnityEngine.UI.Button _pause;
        Canvas _pauseCanvas;
        bool _visible;

        /// <summary>The pause button was pressed.</summary>
        public event Action PauseRequested;
        public bool ResultsReady => _overlay.ResultsReady;

        public void Init(PracticeSession session, CameraRig cam)
        {
            _session = session;
            _battleHud = BattleHud.Create(transform);
            _overlay = BattleOverlay.Create(transform, session);
            session.OnEvent += Callouts;
            // Pause: top right, under the opponent's frame (concept HUD keeps the top edge clear)
            var safe = UI.UiKit.MakeScreen("PauseButton", 12, transform);
            _pauseCanvas = safe.parent.GetComponent<Canvas>();
            _pause = UI.UiKit.IconButton("Pause", safe, "Icon_pause", () => PauseRequested?.Invoke(), new Vector2(1f, 1f), new Vector2(-24f, -150f), new Vector2(96f, 96f));
            Show(false);
        }

        public void Show(bool on)
        {
            _visible = on;
            _pauseCanvas.enabled = on;
            if (!on) { _battleHud.Show(false); _overlay.Tick(false, false); }
        }

        static readonly Color Gold = new Color(1f, 0.82f, 0.2f), Danger = new Color(1f, 0.35f, 0.25f);

        /// <summary>Teaches the hit-zone rules in play: rear hits and broken shields get a call-out.</summary>
        void Callouts(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.WeaponHit:
                case SimEventType.ContinuousHit:
                    if (e.Zone != HitZone.Rear || e.Amount <= 0f) break;
                    if (e.Robot == 0) _overlay.Callout(UI.L.T("battle.callout.rear_hit"), Gold, false);
                    else _overlay.Callout(UI.L.T("battle.callout.hit_from_behind"), Danger, false);
                    break;
                case SimEventType.ShieldBroken:
                    if (e.Robot == 1) _overlay.Callout(UI.L.T("battle.callout.shield_broken"), Gold, true);
                    else _overlay.Callout(UI.L.T("battle.callout.your_shield_down"), Danger, true);
                    break;
            }
        }

        void Update()
        {
            var s = _session.State;
            bool show = _visible && s != null;
            _battleHud.Show(show);
            _overlay.Tick(show, show && HazardWarning(s));
            _pause.gameObject.SetActive(show && !s.IsOver);
            if (!show) return;
            if (_hudBoundTo != s)
            {
                _hudBoundTo = s;
                _battleHud.SetRobots(s.Robots[0].Def.Name, "red", s.Robots[1].Def.Name, "blue");
                _battleHud.SetRound(1);
            }
            _battleHud.SetHealth(s.Robots[0].HealthFraction, s.Robots[1].HealthFraction, Time.deltaTime);
            _battleHud.SetTime(s.Phase == MatchPhase.Countdown ? SimConstants.MatchSeconds : (s.Phase == MatchPhase.Fighting ? s.PhaseTimer : 0f));
            bool live = !s.IsOver;
            _battleHud.SetStatus(false, live, s.Robots[0]);
            _battleHud.SetStatus(true, live, s.Robots[1]);
        }

        /// <summary>True while a hazard the player stands in (or next to) is about to fire.</summary>
        static bool HazardWarning(MatchState s)
        {
            if (s == null || s.Phase != MatchPhase.Fighting) return false;
            var me = s.Robots[0];
            foreach (var hz in s.Arena.Hazards)
                if (hz.PhaseAt(s.FightTime) == HazardPhase.Warning && hz.Contains(me.Pos, me.Radius + 1.5f, s.Arena.HalfSize))
                    return true;
            return false;
        }
    }
}
