using IronClash.Client.UI;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// The First Fight's coach (Phase 7 onboarding): one instruction at a time in a panel above the controls, each
    /// cleared by doing it. Drive, attack, get behind for a rear hit, respect hazards, then finish with the Final Blow.
    /// </summary>
    public sealed class TutorialCoach : MonoBehaviour
    {
        enum Step { Drive, Attack, Flank, Hazard, Finish, FinalBlow, Done }

        PracticeSession _session;
        Canvas _canvas;
        Text _text, _progress;
        RectTransform _panel;
        Step _step;
        float _stepTime, _driven;
        bool _active, _hit, _rearHit;
        Vector3 _lastPos;

        public static TutorialCoach Create(Transform parent, PracticeSession session)
        {
            var go = new GameObject("TutorialCoach");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<TutorialCoach>();
            c._session = session;
            var safe = UiKit.MakeScreen("Coach", 13, go.transform);
            c._canvas = safe.parent.GetComponent<Canvas>();
            c._panel = UiKit.Panel("Panel", safe, new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(1100f, 170f)).rectTransform;
            c._panel.GetComponent<Image>().raycastTarget = false;
            c._progress = UiKit.Label("Step", c._panel, null, 22, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(40f, -18f), new Vector2(600f, 34f));
            c._progress.color = UiKit.Hazard;
            c._text = UiKit.Label("Text", c._panel, null, 36, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(40f, 18f), new Vector2(1020f, 110f));
            c._text.fontStyle = FontStyle.Bold;
            session.OnEvent += c.OnSimEvent;
            c._canvas.enabled = false;
            return c;
        }

        public void Begin()
        {
            _active = true;
            _hit = _rearHit = false;
            _driven = 0f;
            Go(Step.Drive);
        }

        public void End()
        {
            _active = false;
            _canvas.enabled = false;
        }

        void Go(Step s)
        {
            _step = s;
            _stepTime = 0f;
            bool touch = _session.Input.HasTouch;
            string key = s switch
            {
                Step.Drive => touch ? "tutorial.drive" : "tutorial.drive_keys",
                Step.Attack => touch ? "tutorial.attack" : "tutorial.attack_keys",
                Step.Flank => "tutorial.flank",
                Step.Hazard => "tutorial.hazard",
                Step.Finish => "tutorial.finish",
                Step.FinalBlow => touch ? "tutorial.final_blow" : "tutorial.final_blow_keys",
                _ => null
            };
            if (key == null) { _canvas.enabled = false; return; }
            _text.text = L.T(key);
            _progress.text = L.T("tutorial.step", (int)s + 1, (int)Step.Done);
            _panel.localScale = Vector3.one * 1.08f;
        }

        void OnSimEvent(SimEvent e)
        {
            if (!_active) return;
            if ((e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit) && e.Robot == 0 && e.Amount > 0f)
            {
                _hit = true;
                if (e.Zone == HitZone.Rear) _rearHit = true;
            }
        }

        void Update()
        {
            var s = _session.State;
            _canvas.enabled = _active && s != null && _step != Step.Done && !s.IsOver;
            if (!_canvas.enabled) return;
            _stepTime += Time.deltaTime;
            _panel.localScale = Vector3.MoveTowards(_panel.localScale, Vector3.one, Time.deltaTime);

            var me = s.Robots[0];
            var pos = Greybox.World(me.Pos);
            if (s.Phase == MatchPhase.Fighting) _driven += Vector3.Distance(pos, _lastPos);
            _lastPos = pos;

            if (s.Phase == MatchPhase.FinalBlow && _step != Step.FinalBlow) { Go(Step.FinalBlow); return; }
            switch (_step)
            {
                case Step.Drive: if (_driven > 4f) Go(Step.Attack); break;
                case Step.Attack: if (_hit) Go(Step.Flank); break;
                case Step.Flank: if (_rearHit || _stepTime > 14f) Go(Step.Hazard); break;
                case Step.Hazard: if (_stepTime > 7f) Go(Step.Finish); break;
            }
        }
    }
}
