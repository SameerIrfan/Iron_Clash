using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Floating damage numbers over the robot that was hit (Phase 7 impact feel). Rear hits show bigger and gold,
    /// shield-soaked hits steel blue, damage to the player red. Continuous weapons add up into one number about
    /// three times a second instead of a stream.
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
        readonly float[] _pending = new float[2], _pendingSoak = new float[2], _flush = new float[2];
        readonly bool[] _pendingRear = new bool[2];
        readonly Vector3[] _pendingAt = new Vector3[2];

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
            else if (e.Type == SimEventType.ContinuousHit && e.Other >= 0 && e.Other < 2)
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
            t.color = shielded ? new Color(0.62f, 0.78f, 1f)                     // a shield took most of it
                    : target == 0 ? new Color(1f, 0.38f, 0.3f)                    // damage to the player
                    : rear ? UiKit.Hazard                                         // weak-spot hit
                    : Color.white;
            float scale = Mathf.Clamp(0.8f + dealt / 120f, 0.8f, 1.6f) * (rear ? 1.25f : 1f);
            var jitter = new Vector3(Random.Range(-0.35f, 0.35f), 0f, Random.Range(-0.2f, 0.2f));
            _live.Add(new Pop { Text = t, World = world + Vector3.up * 1.2f + jitter, Age = 0f, Scale = scale });
        }

        Text MakeText()
        {
            var go = new GameObject("Number", typeof(RectTransform), typeof(Text), typeof(Outline));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_root, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(320f, 70f);
            var t = go.GetComponent<Text>();
            t.font = UiKit.Font;
            t.fontSize = 40;
            t.fontStyle = FontStyle.BoldAndItalic;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = go.GetComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(2.5f, -2.5f);
            return t;
        }

        void Update()
        {
            for (int t = 0; t < 2; t++)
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
            for (int t = 0; t < 2; t++) { _pending[t] = _pendingSoak[t] = 0f; _pendingRear[t] = false; }
        }
    }
}
