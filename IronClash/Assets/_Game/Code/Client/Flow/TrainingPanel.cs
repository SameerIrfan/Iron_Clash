using System.Collections.Generic;
using IronClash.Client.UI;
using IronClash.Core.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// The training dummy's readout: the player's last hit and the zone it landed on, damage per second over the last few
    /// seconds, and the damage done since the dummy was last repaired. Shown only in training.
    /// </summary>
    public sealed class TrainingPanel : MonoBehaviour
    {
        const float Window = 5f;

        PracticeSession _session;
        Canvas _canvas;
        Text _last, _dps, _total;
        // The sparring dummy (Appendix A, 6n): its score, the run of strikes dodged or blocked, and what the floor's red means
        Text _title, _drill, _streak, _sparKey, _key, _combos;
        RectTransform _panel;
        // A skill trial (README 7j): its clock, its score, the three medals' targets and what to do
        Text _trialTime, _trialScore, _trialHow;
        readonly Image[] _medals = new Image[3];
        readonly Text[] _medalAt = new Text[3];
        RectTransform _trialBits;
        Text[] _plain;
        int _run;
        MatchState _bound;
        int _repairs;
        float _seen, _since;
        // Damage the player dealt, with when it happened (fight time), for the moving average
        readonly Queue<(float at, float amount)> _recent = new Queue<(float, float)>();

        public static TrainingPanel Create(Transform parent, PracticeSession session)
        {
            var go = new GameObject("TrainingPanel");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TrainingPanel>();
            t._session = session;
            var safe = UiKit.MakeScreen("Training", 13, go.transform);
            t._canvas = safe.parent.GetComponent<Canvas>();
            var left = new Vector2(0f, 1f);
            var p = UiKit.Panel("Panel", safe, left, new Vector2(30f, -190f), new Vector2(430f, 384f)).rectTransform;
            p.GetComponent<Image>().raycastTarget = false;
            t._panel = p;
            var title = t._title = UiKit.Label("Title", p, "training.title", 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -22f), new Vector2(360f, 40f));
            title.color = UiKit.Hazard;
            title.fontStyle = FontStyle.Bold;
            t._last = UiKit.Label("Last", p, null, 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -68f), new Vector2(370f, 40f));
            t._last.resizeTextForBestFit = true;
            t._last.resizeTextMinSize = 16;
            t._last.resizeTextMaxSize = 26;
            t._last.verticalOverflow = VerticalWrapMode.Truncate; // a long hit with its combo shrinks to fit, two lines at most
            t._dps = UiKit.Label("Dps", p, null, 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -114f), new Vector2(370f, 40f));
            t._total = UiKit.Label("Total", p, null, 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -160f), new Vector2(370f, 40f));
            // What the rings on the floor mean (PracticeHelpers)
            var key = t._key = UiKit.Label("Key", p, "training.zones", 20, TextAnchor.UpperLeft, left, new Vector2(34f, -206f), new Vector2(370f, 76f));
            key.color = UiKit.Muted;
            t._drill = UiKit.Label("Drill", p, null, 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -206f), new Vector2(370f, 40f));
            t._drill.color = UiKit.Hazard;
            t._streak = UiKit.Label("Streak", p, null, 22, TextAnchor.MiddleLeft, left, new Vector2(34f, -250f), new Vector2(370f, 36f));
            foreach (var l in new[] { t._drill, t._streak })
            {
                l.resizeTextForBestFit = true;
                l.resizeTextMinSize = 16;
                l.resizeTextMaxSize = l.fontSize;
            }
            t._sparKey = UiKit.Label("SparKey", p, "training.spar_key", 20, TextAnchor.UpperLeft, left, new Vector2(34f, -294f), new Vector2(370f, 100f));
            t._sparKey.color = UiKit.Muted;
            // How combos are made (Simulation.ComboLinks)
            var combos = t._combos = UiKit.Label("Combos", p, null, 20, TextAnchor.UpperLeft, left, new Vector2(34f, -288f), new Vector2(370f, 80f));
            combos.text = L.T("training.combos", Mathf.RoundToInt(SimConstants.ComboMaxBonus * 100f));
            combos.color = UiKit.Muted;
            // The trial readout, shown instead of the rest in a trial
            var bits = t._trialBits = UiKit.Panel("Trial", p, left, Vector2.zero, new Vector2(430f, 344f)).rectTransform;
            bits.GetComponent<Image>().enabled = false;
            t._trialTime = UiKit.Label("Time", bits, null, 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -68f), new Vector2(370f, 40f));
            t._trialScore = UiKit.Label("Score", bits, null, 30, TextAnchor.MiddleLeft, left, new Vector2(34f, -114f), new Vector2(370f, 44f));
            t._trialScore.fontStyle = FontStyle.Bold;
            for (int i = 0; i < 3; i++)
            {
                t._medals[i] = UiKit.Img("Medal" + i, bits, "Icon_medal_" + new[] { "bronze", "silver", "gold" }[i], left, new Vector2(30f + i * 124f, -160f), new Vector2(48f, 48f));
                t._medalAt[i] = UiKit.Label("At" + i, bits, null, 24, TextAnchor.MiddleLeft, left, new Vector2(82f + i * 124f, -162f), new Vector2(72f, 44f));
                t._medalAt[i].resizeTextForBestFit = true;
                t._medalAt[i].resizeTextMinSize = 14;
                t._medalAt[i].resizeTextMaxSize = 24;
            }
            t._trialHow = UiKit.Label("How", bits, null, 20, TextAnchor.UpperLeft, left, new Vector2(34f, -216f), new Vector2(370f, 108f));
            t._trialHow.color = UiKit.Muted;
            t._trialHow.resizeTextForBestFit = true;
            t._trialHow.resizeTextMinSize = 14;
            t._trialHow.resizeTextMaxSize = 20; t._trialHow.verticalOverflow = VerticalWrapMode.Truncate; // shrinks to stay inside the panel
            t._plain = new[] { t._last, t._dps, t._total };
            session.OnEvent += t.OnSimEvent;
            session.OnSpar += t.OnSpar;
            t._canvas.enabled = false;
            return t;
        }

        void OnSimEvent(SimEvent e)
        {
            if (_session.State == null || !_session.State.Training || e.Robot != 0 || e.Other != 1) return;
            // A combo comes straight after the strike it made: said after the hit
            if (e.Type == SimEventType.Combo)
            {
                _last.text += L.T(e.Zone == IronClash.Core.Data.HitZone.Rear ? "training.counter" : "training.combo", (int)e.Amount, Mathf.RoundToInt(e.Absorbed * 100f));
                return;
            }
            if (e.Type != SimEventType.WeaponHit && e.Type != SimEventType.ContinuousHit) return;
            string zone = L.T("zone." + e.Zone.ToString().ToLowerInvariant());
            // Saws, blades and flames report ten times a second: show their rate, not one tick
            if (e.Type == SimEventType.ContinuousHit) _last.text = L.T("training.last_rate", Mathf.RoundToInt(e.Amount * 10f), zone);
            else _last.text = e.Absorbed >= 1f
                ? L.T("training.last_shield", Mathf.RoundToInt(e.Amount), zone, Mathf.RoundToInt(e.Absorbed))
                : L.T("training.last", Mathf.RoundToInt(e.Amount), zone);
        }

        void OnSpar(SparOutcome o)
        {
            if (o == SparOutcome.Hit) { _run = 0; return; }
            if (o == SparOutcome.Punished) return;
            _run++;
            // A new best run is kept straight away
            if (_run > LocalPlayer.Data.SparBest) { LocalPlayer.Data.SparBest = _run; LocalPlayer.Save(); }
        }

        void Update()
        {
            var s = _session.State;
            bool show = s != null && s.Training && !s.IsOver;
            // A trial's result covers the stopped fight: the readout goes with "Time!"
            if (_session.Trial != null && _session.Trial.Done && Time.unscaledTime - _session.Trial.DoneAt > 1.2f) show = false;
            _canvas.enabled = show && !_session.Paused;
            if (!show) { _bound = null; return; }
            var dummy = s.Robots[1];
            float dealt = s.Robots[0].DamageDealt; // the player's own damage only: no hazards
            if (_bound != s)
            {
                _bound = s;
                _repairs = dummy.Repairs;
                _seen = _since = dealt;
                _recent.Clear();
                _last.text = L.T("training.last_none");
                _run = 0;
                bool spar = s.Sparring;
                _title.text = L.T(spar ? "training.title_spar" : "training.title");
                _key.gameObject.SetActive(!spar);
                _combos.gameObject.SetActive(!spar);
                _drill.gameObject.SetActive(spar);
                _streak.gameObject.SetActive(spar);
                _sparKey.gameObject.SetActive(spar);
                _panel.sizeDelta = new Vector2(430f, spar ? 414f : 384f);
                var trial = _session.Trial;
                _trialBits.gameObject.SetActive(trial != null);
                if (trial != null)
                {
                    foreach (var l in new[] { _key, _combos, _drill, _streak, _sparKey }) l.gameObject.SetActive(false);
                    foreach (var l in _plain) l.gameObject.SetActive(false);
                    _title.text = L.T("trials.panel_title", L.T("trials.name." + trial.Def.Id));
                    _trialHow.text = L.T("trials.how." + trial.Def.Id);
                    _trialHow.color = UiKit.Muted;
                    for (int i = 0; i < 3; i++) _medalAt[i].text = trial.Targets[i].ToString("N0");
                    _panel.sizeDelta = new Vector2(430f, 344f);
                }
                else foreach (var l in _plain) l.gameObject.SetActive(true);
            }
            if (_session.Trial != null)
            {
                var trial = _session.Trial;
                int left = Mathf.CeilToInt(trial.TimeLeft);
                _trialTime.text = trial.Done || left <= 0 ? L.T("trials.time_up") : L.T("trials.time_left", $"{left / 60}:{left % 60:00}");
                _trialTime.color = trial.Done || left <= 5 ? UiKit.Hazard : UiKit.TextColour;
                var course = _session.Course;
                _trialScore.text = course != null ? (course.Hits == 0 ? L.T("trials.score_course_clean", trial.Score.ToString("N0"))
                        : L.T("trials.score_course_live", trial.Score.ToString("N0"), course.Hits, (int)course.Penalty))
                    : L.T("trials.score." + trial.Def.Id, trial.Score.ToString("N0"));
                // Once the first gate is reached the way it works is clear: who is raced, and how that stands, takes its place
                if (course != null && course.Passed > 0 && _session.Setup.Ghost != null)
                {
                    string race = L.T(_session.Setup.GhostIsBest ? "trials.ghost.best" : "trials.ghost.pace", _session.Setup.Ghost.Passed);
                    if (_session.GhostGap is float gap) race += "\n" + PracticeSession.GapText(gap);
                    _trialHow.text = race;
                    _trialHow.color = UiKit.TextColour;
                }
                int won = (int)trial.Medal;
                for (int i = 0; i < 3; i++)
                {
                    // A medal reached lights up; the rest wait in shadow
                    _medals[i].color = i < won ? Color.white : new Color(0.32f, 0.34f, 0.38f, 0.85f);
                    _medalAt[i].color = i < won ? UiKit.Hazard : UiKit.Muted;
                }
                return;
            }
            var d = _session.Spar;
            if (d != null)
            {
                _drill.text = L.T("training.drill", d.Dodged, d.Blocked, d.Hits);
                _streak.text = L.T("training.streak", _run, d.Punished, LocalPlayer.Data.SparBest);
            }
            if (dummy.Repairs != _repairs) { _repairs = dummy.Repairs; _since = dealt; }
            if (dealt > _seen) { _recent.Enqueue((s.FightTime, dealt - _seen)); _seen = dealt; }
            while (_recent.Count > 0 && s.FightTime - _recent.Peek().at > Window) _recent.Dequeue();
            float sum = 0f;
            foreach (var r in _recent) sum += r.amount;
            _dps.text = L.T("training.dps", Mathf.RoundToInt(sum / Window));
            _total.text = L.T("training.total", Mathf.RoundToInt(dealt - _since));
        }
    }
}
