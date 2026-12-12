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

        const float LateSeconds = 10f;
        int _lateSecond = -1;

        const UI.Tone Gold = UI.Tone.Gold, Danger = UI.Tone.Danger;
        readonly float[] _nextMalfunctionCallout = new float[8];
        float _nextComboCallout;
        int _boundFocus = -1, _left = -1;
        bool _pitCallout;

        /// <summary>The robot an event is about counts for the HUD: always in a duel; in a rumble, the player's own fights.</summary>
        bool Mine(SimEvent e) => _session.State?.Rumble == null || e.Robot == 0 || e.Other == 0 || e.Robot == _session.Focus;

        /// <summary>What a slot is called: its rival's name, or its robot's.</summary>
        string NameOf(int slot)
        {
            var s = _session.State;
            return _session.Setup?.RivalOf(slot)?.Name ?? s.Robots[slot].Def.Name;
        }

        /// <summary>Teaches the hit-zone rules in play: rear hits and broken shields get a call-out.</summary>
        void Callouts(SimEvent e)
        {
            if (!Mine(e) && e.Type != SimEventType.Entered && e.Type != SimEventType.Eliminated) return;
            if (_session.PlayerOut && e.Type != SimEventType.Eliminated) return; // watching the rest: only who goes out
            switch (e.Type)
            {
                case SimEventType.WeaponHit:
                case SimEventType.ContinuousHit:
                    if (e.Zone != HitZone.Rear || e.Amount <= 0f) break;
                    if (e.Robot == 0) _overlay.Callout(UI.L.T("battle.callout.rear_hit"), Gold, false);
                    else _overlay.Callout(UI.L.T("battle.callout.hit_from_behind"), Danger, false);
                    break;
                case SimEventType.ShieldBroken:
                    if (e.Robot != 0) _overlay.Callout(UI.L.T("battle.callout.shield_broken"), Gold, true);
                    else _overlay.Callout(UI.L.T("battle.callout.your_shield_down"), Danger, true);
                    break;
                case SimEventType.Malfunction:
                {
                    // A worn area breaking down: gold when it is the opponent's, red when it is yours. The momentary
                    // ones (a jam, a stall, a power cut) are spaced out so they explain the moment without crowding it.
                    var m = (Malfunction)(int)e.Amount;
                    bool momentary = m >= Malfunction.Jam;
                    if (momentary)
                    {
                        float now = Time.unscaledTime;
                        if (now < _nextMalfunctionCallout[e.Robot]) break;
                        _nextMalfunctionCallout[e.Robot] = now + (e.Robot == 0 ? 2f : 4f);
                    }
                    _overlay.Callout(UI.L.T("battle.malfunction." + m.ToString().ToLowerInvariant()), e.Robot != 0 ? Gold : Danger, !momentary && m >= Malfunction.WeaponFailing);
                    break;
                }
                case SimEventType.Combo:
                {
                    // Two weapons in quick succession, or a strike straight after a block: gold when yours, red when done to you.
                    // Using both weapons makes plain combos often, so their banner is spaced out (the chime and flare always
                    // play); chains of three and counters always get one, the opponent's only from three
                    int links = (int)e.Amount;
                    bool counter = e.Zone == HitZone.Rear;
                    float now = Time.unscaledTime;
                    if (e.Robot == 0 ? links < 3 && !counter && now < _nextComboCallout : links < 3) break;
                    if (e.Robot == 0 && links < 3 && !counter) _nextComboCallout = now + 8f;
                    _overlay.Callout(counter ? UI.L.T("battle.callout.counter") : UI.L.T("battle.callout.combo", links), e.Robot == 0 ? Gold : Danger, links >= 3);
                    break;
                }
                case SimEventType.Trait:
                {
                    // Each weapon's trait names itself when it goes off: gold when it is yours, red when it is done to you
                    var effect = GameData.Weapon(e.Weapon).Effect;
                    _overlay.Callout(UI.L.T("battle.callout." + effect.ToString().ToLowerInvariant()), e.Robot == 0 ? Gold : Danger, effect == WeaponEffect.WallSlam, TraitIcon(effect));
                    break;
                }
                case SimEventType.Entered:
                    _overlay.Callout(UI.L.T("battle.callout.drop_in", NameOf(e.Robot)), Gold, false);
                    break;
                case SimEventType.Eliminated:
                {
                    // Your knockouts are big and gold; your own exit is red with your place; the rest are small news
                    int place = (int)e.Amount;
                    bool fell = e.Zone == HitZone.Rear;
                    if (e.Robot == 0) _overlay.Callout(UI.L.T(fell ? "battle.callout.you_fell" : "battle.callout.you_out", UI.L.T("rumble.place." + Mathf.Clamp(place, 1, 8))), Danger, true);
                    else if (e.Other == 0) _overlay.Callout(UI.L.T("battle.callout.knockout", NameOf(e.Robot)), Gold, true);
                    else _overlay.Callout(UI.L.T(fell ? "battle.callout.fell" : "battle.callout.out", NameOf(e.Robot)), UI.Tone.Cream, false);
                    break;
                }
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
            int focus = s.Rumble != null ? Mathf.Clamp(_session.Focus, 1, s.Robots.Length - 1) : 1;
            if (_hudBoundTo != s || focus != _boundFocus)
            {
                bool fresh = _hudBoundTo != s;
                _hudBoundTo = s;
                _boundFocus = focus;
                // A rumble's right-hand frame follows the opponent nearest the player
                _battleHud.SetRobots(s.Robots[0].Def.Name, "red", s.Robots[focus].Def.Name, "blue", _session.Online == null ? _session.Setup?.RivalOf(focus)?.Name : null);
                if (fresh) { _battleHud.SetRound(1); _left = -1; _pitCallout = false; }
            }
            if (s.Rumble != null)
            {
                // Robots still in it (fighting or still to drop in) where the round goes, and one warning as the pits open
                int left = 0;
                foreach (var r in s.Robots) if (!r.Out) left++;
                if (left != _left) { _left = left; _battleHud.SetLabel(UI.L.T("rumble.left", left)); }
                if (!_pitCallout && IronClash.Core.Combat.Rumble.PitWarning(s) && !s.Robots[0].Out)
                {
                    _pitCallout = true;
                    _overlay.Callout(UI.L.T("battle.callout.pits"), Danger, true);
                    GameAudio.Play("countdown", 0.6f, 0.8f);
                }
            }
            _battleHud.SetHealth(s.Robots[0].HealthFraction, s.Robots[focus].HealthFraction, Time.deltaTime);
            if (s.Training) _battleHud.SetTime(s.FightTime); // no limit: count up
            else
            {
                bool late = s.Phase == MatchPhase.Fighting && s.PhaseTimer <= LateSeconds;
                _battleHud.SetTime(s.Phase == MatchPhase.Countdown ? s.FightSeconds : (s.Phase == MatchPhase.Fighting ? s.PhaseTimer : 0f), late);
                int second = late ? Mathf.CeilToInt(s.PhaseTimer) : -1;
                if (second != _lateSecond && second > 0) GameAudio.Play("countdown", second <= 3 ? 0.6f : 0.35f, second <= 3 ? 1.25f : 1.05f);
                _lateSecond = second;
            }
            bool live = !s.IsOver;
            _battleHud.SetStatus(false, live, s.Robots[0]);
            _battleHud.SetStatus(true, live && s.Robots[focus].InPlay, s.Robots[focus]);
        }

        /// <summary>True while a hazard the player stands in (or next to) is about to fire.</summary>
        static bool HazardWarning(MatchState s)
        {
            if (s == null || s.Phase != MatchPhase.Fighting) return false;
            var me = s.Robots[0];
            if (s.Rumble != null && me.InPlay && IronClash.Core.Combat.Rumble.PitWarning(s)
                && IronClash.Core.Combat.Rumble.OverPit(s, me.Pos, me.Radius + 1.5f + (IronClash.Core.Combat.Rumble.PitWidthAt(s.Rumble, s.FightTime + 4f) - IronClash.Core.Combat.Rumble.PitWidth(s))))
                return true;
            foreach (var hz in s.Arena.Hazards)
                if (hz.PhaseAt(s.FightTime) == HazardPhase.Warning && hz.Contains(me.Pos, me.Radius + 1.5f, s.Arena.HalfSize))
                    return true;
            return false;
        }

        /// <summary>The icon of a weapon trait (UI/Trait_*), or the status icon of a burn, stun or slow.</summary>
        static string TraitIcon(WeaponEffect e) => e switch
        {
            WeaponEffect.None => null,
            WeaponEffect.Burn => "HUD/Pack/Status_burning",
            WeaponEffect.Stun => "HUD/Pack/Status_stunned",
            WeaponEffect.Slow => "HUD/Pack/Status_slowed",
            _ => "UI/" + UI.Screens.Art.Trait(e.ToString()),
        };
    }
}
