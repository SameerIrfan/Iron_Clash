using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Floating damage numbers over the robot that was hit (Phase 7 impact feel), in the banners' brush lettering
    /// (<see cref="BattleText"/>): plain hits warm white, rear hits bigger and gold, shield-soaked hits steel blue,
    /// damage to the player red. Continuous weapons add up into one number about three times a second instead of a stream.
    /// </summary>
    public sealed class DamageNumbers : MonoBehaviour
    {
        const float Life = 0.85f, Rise = 70f, FlushEvery = 0.3f;

        sealed class Pop
        {
            public Text Text;
            public Vector3 World;
            public float Age;
            public float Scale;
        }

        Camera _cam;
        RectTransform _root;
        readonly List<Pop> _live = new List<Pop>();
        readonly Stack<Text> _pool = new Stack<Text>();
        // Running totals for continuous hits, per target robot
        readonly float[] _pending = new float[8], _pendingSoak = new float[8], _flush = new float[8]; // one per robot, up to a full rumble
        readonly bool[] _pendingRear = new bool[8];
        readonly Vector3[] _pendingAt = new Vector3[8];

        public static DamageNumbers Create(Transform parent, Camera cam)
        {
            var root = UiKit.MakeScreen("DamageNumbers", 8, parent);
            var dn = root.gameObject.AddComponent<DamageNumbers>();
            dn._cam = cam;
            dn._root = (RectTransform)root.parent; // the canvas itself: numbers may sit outside the safe area
            return dn;
        }

        /// <summary>Feed every simulation event; hits become numbers.</summary>
        public void OnEvent(SimEvent e, Vector3 worldAt)
        {
            if (e.Type == SimEventType.WeaponHit)
            {
                if (e.Amount + e.Absorbed < 1f) return;
                Show(worldAt, e.Amount, e.Absorbed, e.Zone == HitZone.Rear, e.Other);
            }
            else if (e.Type == SimEventType.ContinuousHit && e.Other >= 0 && e.Other < _pending.Length)
            {
                int t = e.Other;
                _pending[t] += e.Amount;
                _pendingSoak[t] += e.Absorbed;
                _pendingRear[t] |= e.Zone == HitZone.Rear;
                _pendingAt[t] = worldAt;
            }
        }

        void Show(Vector3 world, float dealt, float soaked, bool rear, int target)
        {
            var t = _pool.Count > 0 ? _pool.Pop() : MakeText();
            t.gameObject.SetActive(true);
            if (dealt < 3f && soaked < 3f) { _pool.Push(t); t.gameObject.SetActive(false); return; } // too small to read
            t.text = Mathf.RoundToInt(dealt).ToString();
            bool shielded = soaked > dealt;
            BattleText.SetTone(t, shielded ? Tone.Steel                          // a shield took most of it
                                : target == 0 ? Tone.Danger                       // damage to the player
                                : rear ? Tone.Gold                                // weak-spot hit
                                : Tone.Cream);
            t.color = Color.white;
            t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-6f, 4f));
            float scale = Mathf.Clamp(0.8f + dealt / 120f, 0.8f, 1.6f) * (rear ? 1.25f : 1f);
            var jitter = new Vector3(Random.Range(-0.35f, 0.35f), 0f, Random.Range(-0.2f, 0.2f));
            _live.Add(new Pop { Text = t, World = world + Vector3.up * 1.2f + jitter, Age = 0f, Scale = scale });
        }

        /// <summary>A few words in place of a number (the gap to the ghost at a course's gate).</summary>
        public void Say(Vector3 world, string text, Tone tone, float scale)
        {
            if (_said != null) _said.Age = Life; // one at a time: gates can be close together
            var t = _pool.Count > 0 ? _pool.Pop() : MakeText();
            t.gameObject.SetActive(true);
            t.text = text;
            BattleText.SetTone(t, tone);
            t.color = Color.white;
            t.rectTransform.localRotation = Quaternion.identity;
            _live.Add(_said = new Pop { Text = t, World = world + Vector3.up * 1.2f, Age = 0f, Scale = scale });
        }

        Pop _said;

        Text MakeText()
        {
            var go = new GameObject("Number", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_root, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(320f, 80f);
            var t = go.GetComponent<Text>();
            BattleText.Style(t, 50, 3.5f);
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        void Update()
        {
            for (int t = 0; t < _pending.Length; t++)
            {
                _flush[t] -= Time.deltaTime;
                if (_flush[t] > 0f || _pending[t] + _pendingSoak[t] < 1f) continue;
                _flush[t] = FlushEvery;
                Show(_pendingAt[t], _pending[t], _pendingSoak[t], _pendingRear[t], t);
                _pending[t] = _pendingSoak[t] = 0f;
                _pendingRear[t] = false;
            }

            var canvas = _root.GetComponent<Canvas>();
            float k = canvas != null && canvas.scaleFactor > 0f ? 1f / canvas.scaleFactor : 1f; // screen px to canvas units
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                var p = _live[i];
                p.Age += Time.deltaTime;
                if (p.Age >= Life || _cam == null)
                {
                    p.Text.gameObject.SetActive(false);
                    _pool.Push(p.Text);
                    _live.RemoveAt(i);
                    continue;
                }
                var sp = _cam.WorldToScreenPoint(p.World);
                float u = p.Age / Life;
                var rt = p.Text.rectTransform;
                rt.anchoredPosition = new Vector2(sp.x * k, sp.y * k + Rise * Mathf.Sqrt(u));
                float pop = Mathf.Clamp01(p.Age / 0.1f);
                rt.localScale = Vector3.one * p.Scale * Mathf.Lerp(1.5f, 1f, pop);
                var c = p.Text.color;
                c.a = u < 0.7f ? 1f : 1f - (u - 0.7f) / 0.3f;
                p.Text.color = c;
                p.Text.enabled = sp.z > 0f;
            }
        }

        public void Clear()
        {
            foreach (var p in _live) { p.Text.gameObject.SetActive(false); _pool.Push(p.Text); }
            _live.Clear();
            for (int t = 0; t < _pending.Length; t++) { _pending[t] = _pendingSoak[t] = 0f; _pendingRear[t] = false; }
        }
    }
}
