using System;
using System.Linq;
using System.Collections.Generic;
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
        /// <summary>Scrap Rumble, knocked out: who is being watched, watch the next robot, leave.</summary>
        RectTransform _spectate;
        UnityEngine.UI.Text _watching, _leaveText;
        float _leaveArmed = -1f;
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
            session.OnSpar += SparCallout;
            session.OnCourseHit += CourseHitCallout;
            session.OnCourseGate += CourseLapCallout;
            // Pause: top right, under the opponent's frame (concept HUD keeps the top edge clear)
            var safe = UI.UiKit.MakeScreen("PauseButton", 12, transform);
            _pauseCanvas = safe.parent.GetComponent<Canvas>();
            _pause = UI.UiKit.FramedIconButton("Pause", safe, "Icon_pause", () => PauseRequested?.Invoke(), new Vector2(1f, 1f), new Vector2(-24f, -150f), new Vector2(96f, 96f));
            BuildSpectate(safe);
            BuildFeed(safe);
            BuildHill(safe);
            BuildTeam(safe);
            Show(false);
        }

        // ---------- King of the Hill ----------

        /// <summary>The points board under the clock (one entry a robot, in its corner colour) and the "back in" count.</summary>
        RectTransform _hillBoard;
        readonly List<(RectTransform root, UnityEngine.UI.Image fill, UnityEngine.UI.Text points)> _hillRows = new List<(RectTransform, UnityEngine.UI.Image, UnityEngine.UI.Text)>();
        UnityEngine.UI.Text _backIn;
        /// <summary>The line in the middle ("BACK IN 3", a rescue) is on screen, and where (screen pixels): name tags under it stand aside.</summary>
        public static bool StatusOn;
        public static Rect StatusArea;
        /// <summary>The same for the list of knockouts on the left.</summary>
        public static bool FeedOn;
        public static Rect FeedArea;
        int _hillSeenHolder = -1, _nearWinCalled = -1;
        bool _hillMoveCalled;
        float _nextHillCallout;
        const float HillRowW = 132f, HillBarW = 74f;
        /// <summary>Points short of the target that get a "nearly there" call-out.</summary>
        const float NearWin = 5f;

        void BuildHill(RectTransform safe)
        {
            var plate = UI.UiKit.Img("HillBoard", safe, "Slice_tab", new Vector2(0.5f, 1f), new Vector2(0f, -138f), new Vector2(HillRowW * IronClash.Core.Combat.Hill.Robots + 40f, 56f));
            plate.pixelsPerUnitMultiplier = 1.6f;
            _hillBoard = plate.rectTransform;
            _hillBoard.gameObject.SetActive(false);
            _backIn = UI.UiKit.Label("BackIn", safe, null, 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(900f, 70f));
            _backIn.fontStyle = FontStyle.Bold;
            _backIn.color = UI.UiKit.Hazard;
            UI.UiKit.Outline(_backIn, 3f);
            _backIn.enabled = false;
        }

        void HillRows(int n)
        {
            while (_hillRows.Count < n)
            {
                int i = _hillRows.Count;
                var row = new GameObject("Row" + i, typeof(RectTransform)).GetComponent<RectTransform>();
                row.SetParent(_hillBoard, false);
                row.anchorMin = row.anchorMax = new Vector2(0f, 0.5f);
                row.pivot = new Vector2(0f, 0.5f);
                row.sizeDelta = new Vector2(HillRowW, 44f);
                var pts = UI.UiKit.Label("Points", row, null, 28, TextAnchor.MiddleRight, new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(44f, 40f));
                pts.fontStyle = FontStyle.Bold;
                pts.rectTransform.pivot = new Vector2(0f, 0.5f);
                var back = UI.UiKit.Img("Bar", row, null, new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(HillBarW, 14f));
                back.rectTransform.pivot = new Vector2(0f, 0.5f);
                back.color = new Color(0f, 0f, 0f, 0.65f);
                var fill = UI.UiKit.Img("Fill", back.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(HillBarW, 14f));
                fill.rectTransform.pivot = new Vector2(0f, 0.5f);
                _hillRows.Add((row, fill, pts));
            }
        }

        /// <summary>The board, the label, the call-outs as the hill changes hands or moves, and the count to dropping back in.</summary>
        void TickHill(MatchState s, bool on)
        {
            var hill = s?.Rumble?.Hill;
            var push = s?.Rumble?.Push; // Push Out uses the same board for its ring-outs
            on &= (hill != null || push != null) && !s.IsOver; // the results have the standings
            _hillBoard.gameObject.SetActive(on);
            var me = on ? s.Robots[0] : null;
            bool waiting = on && s.Phase == MatchPhase.Fighting && !me.InPlay;
            _backIn.enabled = waiting;
            if (!on) return;
            if (waiting) _backIn.text = UI.L.T("hill.back_in", Mathf.Max(1, Mathf.CeilToInt(me.EnterAt - s.FightTime)));

            int n = s.Robots.Length;
            HillRows(n);
            float Points(RobotSim r) => push != null ? r.Knockouts : r.HillTime;
            float target = push != null ? push.Target : hill.Target;
            float lead = 0f;
            foreach (var r in s.Robots) lead = Mathf.Max(lead, Points(r));
            for (int i = 0; i < _hillRows.Count; i++)
            {
                var (root, fill, pts) = _hillRows[i];
                root.gameObject.SetActive(i < n);
                if (i >= n) continue;
                var r = s.Robots[i];
                var c = PracticeSession.CornerOf(i);
                root.anchoredPosition = new Vector2(20f + i * HillRowW, 0f);
                fill.color = c;
                fill.rectTransform.sizeDelta = new Vector2(HillBarW * Mathf.Clamp01(Points(r) / target), 14f);
                pts.text = Mathf.FloorToInt(Points(r)).ToString();
                pts.color = Points(r) >= lead && lead > 0f ? UI.UiKit.Hazard : Color.Lerp(c, Color.white, 0.55f);
                float pulse = hill != null && s.HillHolder == i && s.Phase == MatchPhase.Fighting ? 1.08f + 0.06f * Mathf.Sin(Time.unscaledTime * 8f) : 1f;
                root.localScale = new Vector3(pulse, pulse, 1f);
            }
            if (s.Phase != MatchPhase.Fighting) return;
            if (push != null)
            {
                // Somebody is one ring-out from winning (once a fight)
                if (_nearWinCalled < 0)
                    for (int i = 0; i < n; i++)
                    {
                        if (s.Robots[i].Knockouts < push.Target - 1) continue;
                        _nearWinCalled = i;
                        _overlay.Callout(i == 0 ? UI.L.T("battle.callout.push_near_you") : UI.L.T("battle.callout.push_near", NameOf(i)), i == 0 ? Gold : Danger, true);
                        break;
                    }
                return;
            }

            // Who holds it
            int holder = s.HillHolder;
            if (holder != _hillSeenHolder)
            {
                float now = Time.unscaledTime;
                if (holder == 0 && now >= _nextHillCallout) { _overlay.Callout(UI.L.T("battle.callout.hill_yours"), Gold, false); _nextHillCallout = now + 3f; GameAudio.Play("countdown", 0.45f, 1.4f); }
                else if (holder == -2 && _hillSeenHolder == 0) _overlay.Callout(UI.L.T("battle.callout.hill_contested"), Danger, false);
                else if (holder > 0 && _hillSeenHolder != holder && now >= _nextHillCallout) { _overlay.Callout(UI.L.T("battle.callout.hill_theirs", NameOf(holder)), UI.Tone.Cream, false); _nextHillCallout = now + 4f; }
                _hillSeenHolder = holder;
            }
            // It is about to move
            bool moving = IronClash.Core.Combat.Hill.Moving(s);
            if (moving && !_hillMoveCalled)
            {
                _overlay.Callout(UI.L.T("battle.callout.hill_moves"), Gold, true);
                GameAudio.Play("countdown", 0.6f, 0.9f);
            }
            _hillMoveCalled = moving;
            // Somebody is nearly there (once a fight)
            if (_nearWinCalled < 0)
                for (int i = 0; i < n; i++)
                {
                    if (s.Robots[i].HillTime < hill.Target - NearWin) continue;
                    _nearWinCalled = i;
                    _overlay.Callout(i == 0 ? UI.L.T("battle.callout.hill_near_you", (int)NearWin) : UI.L.T("battle.callout.hill_near", NameOf(i), (int)NearWin), i == 0 ? Gold : Danger, true);
                    break;
                }
        }

        // ---------- Team Brawl ----------

        /// <summary>The two teams under the clock, ours left and theirs right: a chip a robot with its health, or that it is
        /// down (and how far its rescue has got) or out.</summary>
        RectTransform _teamBoard;
        readonly List<(UnityEngine.UI.Image fill, UnityEngine.UI.Text state)> _teamChips = new List<(UnityEngine.UI.Image, UnityEngine.UI.Text)>();
        const float ChipW = 84f, ChipBar = 70f, TeamGap = 26f;

        void BuildTeam(RectTransform safe)
        {
            int side = IronClash.Core.Combat.TeamBrawl.Side;
            float width = ChipW * side * 2 + TeamGap + 32f;
            var plate = UI.UiKit.Img("TeamBoard", safe, "Slice_tab", new Vector2(0.5f, 1f), new Vector2(0f, -138f), new Vector2(width, 62f));
            plate.pixelsPerUnitMultiplier = 1.6f;
            _teamBoard = plate.rectTransform;
            for (int i = 0; i < side * 2; i++)
            {
                float x = 16f + i * ChipW + (i >= side ? TeamGap : 0f) + (ChipW - ChipBar) * 0.5f;
                var state = UI.UiKit.Label("State" + i, _teamBoard, null, 19, TextAnchor.MiddleCenter, new Vector2(0f, 0.5f), new Vector2(x - 4f, 9f), new Vector2(ChipBar + 8f, 26f));
                state.rectTransform.pivot = new Vector2(0f, 0.5f);
                state.fontStyle = FontStyle.Bold;
                state.resizeTextForBestFit = true;
                state.resizeTextMinSize = 13;
                state.resizeTextMaxSize = state.fontSize;
                state.verticalOverflow = VerticalWrapMode.Truncate;
                var back = UI.UiKit.Img("Bar" + i, _teamBoard, null, new Vector2(0f, 0.5f), new Vector2(x, -13f), new Vector2(ChipBar, 12f));
                back.rectTransform.pivot = new Vector2(0f, 0.5f);
                back.color = new Color(0f, 0f, 0f, 0.65f);
                var fill = UI.UiKit.Img("Fill", back.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(ChipBar, 12f));
                fill.rectTransform.pivot = new Vector2(0f, 0.5f);
                _teamChips.Add((fill, state));
            }
            var line = UI.UiKit.Img("Middle", _teamBoard, null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 40f));
            line.color = new Color(1f, 1f, 1f, 0.25f);
            _teamBoard.gameObject.SetActive(false);
        }

        /// <summary>The board, and a line in the middle while the player is down or getting a team-mate running.</summary>
        void TickTeam(MatchState s, bool on)
        {
            on &= s?.Rumble?.Team != null && !s.IsOver;
            _teamBoard.gameObject.SetActive(on);
            if (!on) return;
            for (int i = 0; i < _teamChips.Count && i < s.Robots.Length; i++)
            {
                var (fill, state) = _teamChips[i];
                var r = s.Robots[i];
                var c = PracticeSession.CornerOf(i);
                bool down = IronClash.Core.Combat.TeamBrawl.Down(s, r);
                float share = r.Out ? 0f : down ? r.RescueWork : r.HealthFraction;
                fill.color = down ? UI.UiKit.Hazard : c;
                fill.rectTransform.sizeDelta = new Vector2(ChipBar * Mathf.Clamp01(share), 12f);
                state.text = r.Out ? UI.L.T("team.out") : down ? UI.L.T("team.down") : i == 0 ? UI.L.T("team.you") : UI.L.T("team.health", Mathf.CeilToInt(r.HealthFraction * 100f));
                bool blink = down && Mathf.Repeat(Time.unscaledTime * 1.6f, 1f) < 0.5f;
                state.color = r.Out ? UI.UiKit.Muted : down ? (blink ? new Color(1f, 0.35f, 0.28f) : UI.UiKit.TextColour) : Color.Lerp(c, Color.white, 0.55f);
            }
            if (s.Phase != MatchPhase.Fighting) return;
            var me = s.Robots[0];
            string line = null;
            if (IronClash.Core.Combat.TeamBrawl.Down(s, me))
            {
                int pct = Mathf.FloorToInt(me.RescueWork * 100f);
                line = IronClash.Core.Combat.TeamBrawl.Contested(s, me) ? UI.L.T("team.you_contested")
                    : IronClash.Core.Combat.TeamBrawl.Beside(s, me, true) > 0 ? UI.L.T("team.you_rescue", pct) : UI.L.T("team.you_wait");
            }
            else if (me.InPlay)
                foreach (var r in s.Robots)
                {
                    if (r.Team != me.Team || !IronClash.Core.Combat.TeamBrawl.Down(s, r)
                        || IronClash.Core.Numerics.Vec2.Distance(r.Pos, me.Pos) > s.Rumble.Team.RescueReach) continue;
                    line = IronClash.Core.Combat.TeamBrawl.Contested(s, r) ? UI.L.T("team.contested") : UI.L.T("team.rescuing", NameOf(r.Slot).ToUpperInvariant(), Mathf.FloorToInt(r.RescueWork * 100f));
                    break;
                }
            _backIn.enabled = line != null && !BattleOverlay.CalloutOn; // a call-out banner takes the stage
            if (line != null) _backIn.text = line;
        }

        /// <summary>Team Brawl: who went down, who is out for good.</summary>
        void TeamDownCallout(SimEvent e)
        {
            var st = _session.State;
            bool forGood = st.Robots[e.Robot].Out, mate = st.Robots[e.Robot].Team == st.Robots[0].Team;
            string who = NameOf(e.Robot);
            if (e.Robot == 0) _overlay.Callout(UI.L.T(forGood ? "battle.callout.team_you_out" : "battle.callout.team_you_down"), Danger, true);
            else if (mate) _overlay.Callout(UI.L.T(forGood ? "battle.callout.team_mate_out" : "battle.callout.team_mate_down", who), Danger, false);
            else if (e.Other == 0) _overlay.Callout(UI.L.T(forGood ? "battle.callout.team_foe_out" : "battle.callout.knockout", who), Gold, true);
            else _overlay.Callout(UI.L.T(forGood ? "battle.callout.team_foe_out" : "battle.callout.team_foe_down", who), UI.Tone.Cream, false);
            AddFeed(e.Robot, e.Other, false, wrecked: true);
        }

        void RescueCallout(SimEvent e)
        {
            var st = _session.State;
            bool mate = st.Robots[e.Robot].Team == st.Robots[0].Team;
            if (e.Robot == 0) _overlay.Callout(UI.L.T("battle.callout.you_back"), Gold, true);
            else if (e.Other == 0) _overlay.Callout(UI.L.T("battle.callout.team_rescued", NameOf(e.Robot)), Gold, true);
            else _overlay.Callout(UI.L.T(mate ? "battle.callout.team_mate_back" : "battle.callout.team_foe_back", NameOf(e.Robot)), mate ? Gold : Danger, false);
            if (e.Other < 0) return;
            _feed.Insert(0, (UI.L.T("battle.feed.rescued", FeedName(e.Other), FeedName(e.Robot)), Time.unscaledTime));
            if (_feed.Count > FeedLines) _feed.RemoveAt(_feed.Count - 1);
        }

        void BuildSpectate(RectTransform safe)
        {
            var plate = UI.UiKit.Img("Spectate", safe, "Slice_tab", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1180f, 104f), raycast: true);
            plate.pixelsPerUnitMultiplier = 1.4f;
            _spectate = plate.rectTransform;
            _watching = UI.UiKit.Label("Watching", _spectate, null, 28, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(500f, 60f));
            _watching.fontStyle = FontStyle.Bold;
            _watching.resizeTextForBestFit = true;
            _watching.resizeTextMinSize = 18;
            _watching.resizeTextMaxSize = 28;
            _watching.verticalOverflow = VerticalWrapMode.Truncate;
            UI.UiKit.MakeButton("WatchNext", _spectate, "rumble.watch_next", () => _session.WatchNext(), new Vector2(1f, 0.5f), new Vector2(-344f, 0f), new Vector2(290f, 80f), "Icon_play");
            var leave = UI.UiKit.MakeButton("LeaveOut", _spectate, "rumble.leave", LeaveTapped, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(300f, 80f), "Icon_close");
            _leaveText = leave.GetComponentInChildren<UnityEngine.UI.Text>();
            if (_leaveText != null)
            {
                _leaveText.resizeTextForBestFit = true;
                _leaveText.resizeTextMinSize = 16;
                _leaveText.resizeTextMaxSize = _leaveText.fontSize;
            }
            _spectate.gameObject.SetActive(false);
        }

        /// <summary>Leaving takes a second tap within three seconds, so a stray touch does not end the watching.</summary>
        void LeaveTapped()
        {
            if (_leaveArmed >= 0f && Time.unscaledTime - _leaveArmed < 3f)
            {
                _leaveArmed = -1f;
                _session.LeaveWhileOut();
                return;
            }
            _leaveArmed = Time.unscaledTime;
        }

        void TickSpectate(bool on)
        {
            bool online = _session.Online != null;
            _spectate.gameObject.SetActive(on);
            if (!on) { _leaveArmed = -1f; return; }
            var s = _session.State;
            int f = Mathf.Clamp(_session.Focus, 1, s.Robots.Length - 1);
            string name = _session.Setup?.RivalOf(f)?.Name ?? s.Robots[f].Def.Name;
            _watching.text = UI.L.T("rumble.spectating", name, s.Robots.Count(r => r.InPlay && !r.Out));
            var leave = _spectate.Find("LeaveOut");
            if (leave != null) leave.gameObject.SetActive(!online); // an online rumble is the server's to settle
            bool armed = _leaveArmed >= 0f && Time.unscaledTime - _leaveArmed < 3f;
            if (!armed) _leaveArmed = -1f;
            if (_leaveText != null) _leaveText.text = UI.L.T(armed ? "rumble.leave_sure" : "rumble.leave");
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

        /// <summary>The sparring dummy's strikes: a dodge and a block are called out, and a dodge punished louder.</summary>
        /// <summary>The dodge course: each hit says what it cost; each lap round is cheered.</summary>
        void CourseHitCallout(bool dummy)
            => _overlay.Callout(UI.L.T(dummy ? "battle.callout.course_hit_dummy" : "battle.callout.course_hit_hazard", (int)IronClash.Core.Combat.DodgeCourse.HitPenalty), Danger, true);

        void CourseLapCallout(int passed)
        {
            int n = _session.Course.Gates.Length;
            if (passed % n == 0) _overlay.Callout(UI.L.T("battle.callout.course_lap", passed / n), Gold, false);
        }

        void SparCallout(IronClash.Core.Combat.SparOutcome o)
        {
            if (_session.Course != null) return; // on the dodge course the gates and the hits are what count
            switch (o)
            {
                case IronClash.Core.Combat.SparOutcome.Dodged: _overlay.Callout(UI.L.T("battle.callout.spar_dodged"), Gold, false); break;
                case IronClash.Core.Combat.SparOutcome.Blocked: _overlay.Callout(UI.L.T("battle.callout.spar_blocked"), Gold, false); break;
                case IronClash.Core.Combat.SparOutcome.Punished: _overlay.Callout(UI.L.T("battle.callout.spar_punished"), Gold, true); break;
            }
        }
        readonly float[] _nextMalfunctionCallout = new float[8];
        float _nextComboCallout;
        int _boundFocus = -1, _left = -1;
        bool _pitCallout;
        /// <summary>Boss Brawl: the player was inside the slam's ring as it wound up (a clean escape is called out).</summary>
        bool _slamThreat;
        /// <summary>Meltdown: the next tiles' glow time already called out, and whether the first melt has been.</summary>
        float _meltCalled = -1f;
        bool _meltStarted;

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
            if (!Mine(e) && e.Type != SimEventType.Entered && e.Type != SimEventType.Eliminated && e.Type != SimEventType.BossSlam && e.Type != SimEventType.BossStage && e.Type != SimEventType.Rescued) return;
            if (_session.PlayerOut && e.Type != SimEventType.Eliminated && e.Type != SimEventType.Rescued) return; // watching the rest: only who goes out (or is rescued)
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
                    if (_session.State?.Rumble?.Hill != null || _session.State?.Rumble?.Push != null)
                    {
                        // King of the Hill: a wreck coming back; Push Out: back up from the drop
                        if (e.Robot == 0) _overlay.Callout(UI.L.T("battle.callout.you_back"), Gold, false);
                        break;
                    }
                    _overlay.Callout(UI.L.T("battle.callout.drop_in", NameOf(e.Robot)), Gold, false);
                    break;
                case SimEventType.BossStage:
                    _overlay.Callout(UI.L.T(e.Amount >= 2f ? "battle.callout.boss_overdrive" : "battle.callout.boss_enraged"), Danger, true);
                    break;
                case SimEventType.BossSlam:
                {
                    // Out of the ring, now; then whether the player got clear
                    var st = _session.State;
                    var me = st.Robots[0];
                    if (e.Other == -2)
                    {
                        _slamThreat = me.InPlay && !me.Disabled && IronClash.Core.Combat.BossBrawl.InSlam(st, me.Pos, me.Radius + 1f);
                        if (_slamThreat) _overlay.Callout(UI.L.T("battle.callout.boss_slam"), Danger, false);
                    }
                    else if (e.Other == 0) { _overlay.Callout(UI.L.T("battle.callout.boss_slammed"), Danger, false); _slamThreat = false; }
                    else if (e.Other == -1 && _slamThreat && me.InPlay && !me.Disabled && !IronClash.Core.Combat.BossBrawl.InSlam(st, me.Pos, me.Radius))
                    {
                        _slamThreat = false;
                        _overlay.Callout(UI.L.T("battle.callout.boss_dodged"), Gold, false);
                    }
                    break;
                }
                case SimEventType.Rescued: RescueCallout(e); break;
                case SimEventType.Eliminated when _session.State?.Rumble?.Team != null: TeamDownCallout(e); break;
                case SimEventType.Eliminated when _session.State?.Rumble?.Boss != null:
                {
                    // Boss Brawl: the Titan down, an ally down, or the player down (the crew fights on)
                    var st = _session.State;
                    if (IronClash.Core.Combat.BossBrawl.IsTitan(st, st.Robots[e.Robot])) _overlay.Callout(UI.L.T("battle.callout.boss_down"), Gold, true);
                    else if (e.Robot == 0) _overlay.Callout(UI.L.T("battle.callout.boss_you_down"), Danger, true);
                    else _overlay.Callout(UI.L.T("battle.callout.boss_ally_down", NameOf(e.Robot)), Danger, false);
                    AddFeed(e.Robot, e.Other, false);
                    break;
                }
                case SimEventType.Eliminated when _session.State?.Rumble?.Push != null:
                    // Push Out: over the edge, back soon
                    if (e.Robot == 0) _overlay.Callout(UI.L.T("battle.callout.pushed_off"), Danger, true);
                    else if (e.Other == 0) _overlay.Callout(UI.L.T("battle.callout.ring_out", NameOf(e.Robot)), Gold, true);
                    else _overlay.Callout(UI.L.T("battle.callout.over_edge", NameOf(e.Robot)), UI.Tone.Cream, false);
                    AddFeed(e.Robot, e.Other, true, push: true);
                    break;
                case SimEventType.Eliminated when _session.State?.Rumble?.Hill != null:
                    // King of the Hill: wrecked, not out
                    if (e.Robot == 0) _overlay.Callout(UI.L.T("battle.callout.you_wrecked"), Danger, true);
                    else if (e.Other == 0) _overlay.Callout(UI.L.T("battle.callout.knockout", NameOf(e.Robot)), Gold, true);
                    else _overlay.Callout(UI.L.T("battle.callout.wrecked", NameOf(e.Robot)), UI.Tone.Cream, false);
                    AddFeed(e.Robot, e.Other, false, wrecked: true);
                    break;
                case SimEventType.Eliminated when _session.State?.Rumble == null:
                    // The Cage's pit: the fight is over at once
                    if (e.Robot == 0) _overlay.Callout(UI.L.T("battle.callout.you_pitted"), Danger, true);
                    else _overlay.Callout(UI.L.T("battle.callout.pitted", NameOf(e.Robot)), Gold, true);
                    break;
                case SimEventType.Eliminated:
                {
                    // Your knockouts are big and gold; your own exit is red with your place; the rest are small news
                    int place = (int)e.Amount;
                    bool fell = e.Zone == HitZone.Rear;
                    var st = _session.State;
                    bool melted = st?.Rumble?.Melt != null && IronClash.Core.Combat.Meltdown.Molten(st, e.Position); // burned out on the melt
                    if (e.Robot == 0) _overlay.Callout(UI.L.T(fell ? "battle.callout.you_fell" : melted ? "battle.callout.you_melted" : "battle.callout.you_out", UI.L.T("rumble.place." + Mathf.Clamp(place, 1, 8))), Danger, true);
                    else if (e.Other == 0) _overlay.Callout(UI.L.T("battle.callout.knockout", NameOf(e.Robot)), Gold, true);
                    else _overlay.Callout(UI.L.T(fell ? "battle.callout.fell" : melted ? "battle.callout.melted" : "battle.callout.out", NameOf(e.Robot)), UI.Tone.Cream, false);
                    AddFeed(e.Robot, e.Other, fell, melted: melted);
                    break;
                }
            }
        }

        void Update()
        {
            var s = _session.State;
            bool show = _visible && s != null;
            bool leftOut = _session.LeftWhileOut; // nothing that gives away the winner or the places
            _battleHud.Show(show && !leftOut);
            _overlay.Tick(show, show && HazardWarning(s));
            TickFeed(show && s.Rumble != null && !leftOut && !s.IsOver); // the results have the standings
            TickSpectate(show && _session.PlayerOut);
            TickHill(s, show && !leftOut);
            TickTeam(s, show && !leftOut);
            StatusOn = show && _backIn.enabled;
            if (StatusOn)
            {
                // Where the line's words are (screen pixels: the canvas is an overlay), for the name tags to stand aside
                float k = _backIn.canvas.scaleFactor, w = Mathf.Min(_backIn.preferredWidth, _backIn.rectTransform.rect.width) * k, h = _backIn.fontSize * 1.3f * k;
                var mid = _backIn.rectTransform.TransformPoint(_backIn.rectTransform.rect.center);
                StatusArea = new Rect(mid.x - w * 0.5f, mid.y - h * 0.5f, w, h);
            }
            _pause.gameObject.SetActive(show && !s.IsOver && !_session.Replaying);
            if (!show) return;
            int focus = s.Rumble != null ? Mathf.Clamp(_session.Focus, 1, s.Robots.Length - 1) : 1;
            if (_hudBoundTo != s || focus != _boundFocus)
            {
                bool fresh = _hudBoundTo != s;
                _hudBoundTo = s;
                _boundFocus = focus;
                // A rumble's right-hand frame follows the opponent nearest the player
                // A Titan shows its robot's portrait, with its own name as the driver's
                var fd = s.Robots[focus].Def;
                _battleHud.SetRobots(s.Robots[0].Def.Name, "red", (fd.Base ?? fd).Name, "blue",
                    _session.Online == null ? _session.Setup?.RivalOf(focus)?.Name ?? (fd.Base != null ? fd.Name : null) : null,
                    _session.Setup?.MasteryOf(0) ?? 0, _session.Setup?.MasteryOf(focus) ?? 0);
                if (fresh)
                {
                    _battleHud.SetRound(Mathf.Max(1, _session.Setup?.GauntletRound ?? 0)); // a Gauntlet fight shows its round
                    var series = _session.MatchSeries;
                    if (series != null)
                    {
                        // Best of three: the round and the score where the round goes, and the score called out from round 2
                        int round = IronClash.Core.Matchmaking.Series.Round(series), mine = series.Wins[0], theirs = series.Wins[1];
                        _battleHud.SetLabel(UI.L.T("battle.series_round", round, mine, theirs));
                        if (round > 1)
                            _overlay.Callout(IronClash.Core.Matchmaking.Series.MatchPoint(series) && mine == theirs ? UI.L.T("battle.callout.series_decider", round, mine, theirs)
                                : mine > theirs ? UI.L.T("battle.callout.series_lead", round, mine, theirs)
                                : mine < theirs ? UI.L.T("battle.callout.series_behind", round, mine, theirs)
                                : UI.L.T("battle.callout.series_level", round, mine, theirs), mine >= theirs ? Gold : Danger, true);
                    }
                    _left = -1;
                    _pitCallout = false;
                    _meltCalled = -1f;
                    _meltStarted = false;
                    _slamThreat = false;
                    _feed.Clear();
                    _hillSeenHolder = _nearWinCalled = -1;
                    _hillMoveCalled = false;
                    _nextHillCallout = 0f;
                }
            }
            if (s.Rumble?.Boss != null)
            {
                // Boss Brawl: the Titan's mood where the round goes
                int stage = IronClash.Core.Combat.BossBrawl.Stage(s);
                if (_left != -10 - stage) { _left = -10 - stage; _battleHud.SetLabel(UI.L.T("boss.stage." + stage)); }
            }
            else if (s.Rumble?.Team != null)
            {
                // Team Brawl: how many run on each side where the round goes
                int ours = IronClash.Core.Combat.TeamBrawl.Running(s, 0), theirs = IronClash.Core.Combat.TeamBrawl.Running(s, 1);
                int key = -100 - ours * 10 - theirs;
                if (_left != key) { _left = key; _battleHud.SetLabel(UI.L.T("team.count", ours, theirs)); }
            }
            else if (s.Rumble?.Push != null)
            {
                // Push Out: the target where the round goes (the ring-outs are on the board below)
                if (_left != -3) { _left = -3; _battleHud.SetLabel(UI.L.T("push.first_to", s.Rumble.Push.Target)); }
            }
            else if (s.Rumble?.Hill != null)
            {
                // King of the Hill: the target where the round goes (the points are on the board below)
                if (_left != -2) { _left = -2; _battleHud.SetLabel(UI.L.T("hill.first_to", Mathf.RoundToInt(s.Rumble.Hill.Target))); }
            }
            else if (s.Rumble != null)
            {
                // Robots still in it (fighting or still to drop in) where the round goes, and one warning as the pits open
                int left = 0;
                foreach (var r in s.Robots) if (!r.Out) left++;
                if (left != _left) { _left = left; _battleHud.SetLabel(UI.L.T("rumble.left", left)); }
                if (s.Rumble.Melt != null && s.Phase == MatchPhase.Fighting) MeltCallouts(s);
                if (!_pitCallout && IronClash.Core.Combat.Rumble.PitWarning(s) && !s.Robots[0].Out)
                {
                    _pitCallout = true;
                    _overlay.Callout(UI.L.T("battle.callout.pits"), Danger, true);
                    GameAudio.Play("countdown", 0.6f, 0.8f);
                }
            }
            else if (!_pitCallout && s.Phase == MatchPhase.Fighting)
            {
                // The Cage: one warning as the pit's doors start to part
                foreach (var hz in s.Arena.Hazards)
                {
                    if (hz.Type != IronClash.Core.Combat.HazardType.Pit || hz.PhaseAt(s.FightTime) != IronClash.Core.Combat.HazardPhase.Warning) continue;
                    _pitCallout = true;
                    _overlay.Callout(UI.L.T("battle.callout.pit_opening"), Danger, true);
                    GameAudio.Play("hazard_warning", 0.7f);
                    GameAudio.Play("crowd_ooh", 0.6f);
                    break;
                }
            }
            _battleHud.SetHealth(s.Robots[0].HealthFraction, s.Robots[focus].HealthFraction, Time.deltaTime);
            if (_session.Trial != null) _battleHud.SetTime(_session.Trial.TimeLeft, _session.Trial.TimeLeft <= LateSeconds); // a skill trial: its time left
            else if (s.Training) _battleHud.SetTime(s.FightTime); // no limit: count up
            else
            {
                bool late = s.Phase == MatchPhase.Fighting && s.PhaseTimer <= LateSeconds;
                // After a knockout the clock stops where the fight ended, not at 0:00 as if time had run out
                _battleHud.SetTime(s.Phase == MatchPhase.Countdown ? s.FightSeconds : s.Phase == MatchPhase.Fighting ? s.PhaseTimer : Mathf.Max(0f, s.FightSeconds - s.FightTime), late);
                int second = late ? Mathf.CeilToInt(s.PhaseTimer) : -1;
                if (second != _lateSecond && second > 0) GameAudio.Play("countdown", second <= 3 ? 0.6f : 0.35f, second <= 3 ? 1.25f : 1.05f);
                _lateSecond = second;
            }
            bool live = !s.IsOver;
            _battleHud.SetStatus(false, live && !s.Robots[0].Out && !IronClash.Core.Combat.TeamBrawl.Down(s, s.Robots[0]), s.Robots[0]); // a robot knocked out of a rumble has no live state
            _battleHud.SetStatus(true, live && s.Robots[focus].InPlay, s.Robots[focus]);
        }

        // ---------- Kill feed (Scrap Rumble) ----------

        /// <summary>Lines kept on screen, and for how long each stays before it fades.</summary>
        const int FeedLines = 4;
        const float FeedSeconds = 7f, FeedFade = 1f;
        readonly List<(string text, float at)> _feed = new List<(string, float)>();
        readonly UnityEngine.UI.Text[] _feedText = new UnityEngine.UI.Text[FeedLines];

        /// <summary>Under the player's frame on the left, newest at the top: who knocked out whom, in their corner colours.</summary>
        void BuildFeed(RectTransform parent)
        {
            for (int i = 0; i < FeedLines; i++)
            {
                var t = UI.UiKit.Label("Feed" + i, parent, null, 26, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(28f, -292f - i * 38f), new Vector2(720f, 36f)); // below the frame's wear badges (two rows of them)
                t.supportRichText = true;
                t.fontStyle = FontStyle.Bold;
                UI.UiKit.Outline(t, 2f);
                _feedText[i] = t;
            }
        }

        string FeedName(int slot)
        {
            string name = slot == 0 ? UI.L.T("battle.feed.you") : NameOf(slot);
            return "<color=#" + ColorUtility.ToHtmlStringRGB(PracticeSession.CornerOf(slot)) + ">" + name + "</color>";
        }

        void AddFeed(int robot, int by, bool fell, bool wrecked = false, bool push = false, bool melted = false)
        {
            if (_session.State?.Rumble == null) return;
            string line = by >= 0 && by != robot ? UI.L.T(push ? "battle.feed.ring_out" : melted ? "battle.feed.melted_by" : "battle.feed.knockout", FeedName(by), FeedName(robot))
                : UI.L.T(push ? "battle.feed.fell_off" : melted ? "battle.feed.melted" : wrecked ? "battle.feed.wrecked" : fell ? "battle.feed.fell" : "battle.feed.out", FeedName(robot));
            _feed.Insert(0, (line, Time.unscaledTime));
            if (_feed.Count > FeedLines) _feed.RemoveAt(_feed.Count - 1);
        }

        void TickFeed(bool on)
        {
            float now = Time.unscaledTime;
            _feed.RemoveAll(f => now - f.at > FeedSeconds);
            FeedOn = on && _feed.Count > 0;
            float widest = 0f;
            for (int i = 0; i < FeedLines; i++)
            {
                var t = _feedText[i];
                bool shown = on && i < _feed.Count;
                t.enabled = shown;
                if (!shown) continue;
                t.text = _feed[i].text;
                float age = now - _feed[i].at;
                var c = t.color;
                c.a = Mathf.Clamp01((FeedSeconds - age) / FeedFade) * Mathf.Clamp01(age / 0.15f); // quick fade in, slow fade out
                t.color = c;
                widest = Mathf.Max(widest, Mathf.Min(t.preferredWidth, t.rectTransform.rect.width));
                if (i < _feed.Count - 1 && i < FeedLines - 1) continue;
                // The last line: from its foot up to the first one's top (screen pixels: the canvas is an overlay)
                var first = _feedText[0].rectTransform;
                var top = first.TransformPoint(new Vector3(first.rect.xMin, first.rect.yMax));
                var foot = t.rectTransform.TransformPoint(new Vector3(t.rectTransform.rect.xMin, t.rectTransform.rect.yMin));
                FeedArea = Rect.MinMaxRect(top.x, foot.y, top.x + widest * t.canvas.scaleFactor, top.y);
            }
        }

        /// <summary>Meltdown: once as the first tiles glow, and each wave whose glowing tiles the player is on or next to.</summary>
        void MeltCallouts(MatchState s)
        {
            var me = s.Robots[0];
            var m = s.Rumble.Melt;
            for (int k = 0; k < m.MeltAt.Length; k++)
            {
                if (!IronClash.Core.Combat.Meltdown.Glowing(s, k) || m.MeltAt[k] <= _meltCalled) continue;
                if (!_meltStarted)
                {
                    _meltStarted = true;
                    _meltCalled = m.MeltAt[k];
                    if (!me.Out) _overlay.Callout(UI.L.T("battle.callout.melt_start"), Danger, true);
                    GameAudio.Play("hazard_warning", 0.7f);
                    return;
                }
                if (me.Out || Vector2.Distance(new Vector2(me.Pos.X, me.Pos.Y), ToV2(IronClash.Core.Combat.Meltdown.TileCentre(s, k))) > 2.6f) continue;
                _meltCalled = m.MeltAt[k];
                _overlay.Callout(UI.L.T("battle.callout.melt_move"), Danger, false);
                GameAudio.Play("hazard_warning", 0.5f);
                return;
            }
        }

        static Vector2 ToV2(IronClash.Core.Numerics.Vec2 v) => new Vector2(v.X, v.Y);

        /// <summary>True while a hazard the player stands in (or next to) is about to fire.</summary>
        static bool HazardWarning(MatchState s)
        {
            if (s == null || s.Phase != MatchPhase.Fighting) return false;
            var me = s.Robots[0];
            if (s.Rumble != null && me.InPlay && IronClash.Core.Combat.Rumble.PitWarning(s)
                && IronClash.Core.Combat.Rumble.OverPit(s, me.Pos, me.Radius + 1.5f + (IronClash.Core.Combat.Rumble.PitWidthAt(s.Rumble, s.FightTime + 4f) - IronClash.Core.Combat.Rumble.PitWidth(s))))
                return true;
            if (IronClash.Core.Combat.BossBrawl.Winding(s) && me.InPlay && !me.Disabled && IronClash.Core.Combat.BossBrawl.InSlam(s, me.Pos, me.Radius + 1f))
                return true; // Boss Brawl: inside the slam's ring
            if (s.Rumble?.Melt != null && me.InPlay && !me.Disabled)
            {
                // Meltdown: on a glowing tile, or on the melt itself
                int tile = IronClash.Core.Combat.Meltdown.TileAt(s, me.Pos);
                if (IronClash.Core.Combat.Meltdown.Glowing(s, tile) || IronClash.Core.Combat.Meltdown.Molten(s, me.Pos)) return true;
            }
            foreach (var hz in s.Arena.Hazards)
                if (hz.PhaseAt(s.FightTime) == HazardPhase.Warning && hz.Contains(me.Pos, me.Radius + 1.5f, s.Arena))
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
