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
            var title = UiKit.Label("Title", p, "training.title", 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -22f), new Vector2(360f, 40f));
            title.color = UiKit.Hazard;
            title.fontStyle = FontStyle.Bold;
            t._last = UiKit.Label("Last", p, null, 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -68f), new Vector2(370f, 40f));
            t._last.resizeTextForBestFit = true;
            t._last.resizeTextMinSize = 16;
            t._last.resizeTextMaxSize = 26;
            t._dps = UiKit.Label("Dps", p, null, 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -114f), new Vector2(370f, 40f));
            t._total = UiKit.Label("Total", p, null, 26, TextAnchor.MiddleLeft, left, new Vector2(34f, -160f), new Vector2(370f, 40f));
            // What the rings on the floor mean (PracticeHelpers)
            var key = UiKit.Label("Key", p, "training.zones", 20, TextAnchor.UpperLeft, left, new Vector2(34f, -206f), new Vector2(370f, 76f));
            key.color = UiKit.Muted;
            // How combos are made (Simulation.ComboLinks)
            var combos = UiKit.Label("Combos", p, null, 20, TextAnchor.UpperLeft, left, new Vector2(34f, -288f), new Vector2(370f, 80f));
            combos.text = L.T("training.combos", Mathf.RoundToInt(SimConstants.ComboMaxBonus * 100f));
            combos.color = UiKit.Muted;
            session.OnEvent += t.OnSimEvent;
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

        void Update()
        {
            var s = _session.State;
            bool show = s != null && s.Training && !s.IsOver;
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
