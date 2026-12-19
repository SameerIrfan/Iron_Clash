using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Menu motion (README, Appendix A, 7e): a screen slides in a little and fades up, its parts appearing one after another;
    /// pop-ups spring open over a fading dim; buttons and cards press down under the finger. All of it runs on unscaled time
    /// (it works in the pause menu, with the fight stopped) and lasts under half a second, so nothing waits on it.
    /// With Reduce motion (Settings, Accessibility) nothing moves or grows: screens and pop-ups only fade in, quickly.
    /// </summary>
    public static class UiMotion
    {
        public const float ScreenSeconds = 0.26f, PartSeconds = 0.2f, Stagger = 0.03f, PopSeconds = 0.24f, FadeSeconds = 0.12f;
        /// <summary>How many of a screen's parts come in one after another (the rest come with the last).</summary>
        public const int MaxStaggered = 10;
        /// <summary>How far a screen slides in: from the right when opened, from the left when gone back to.</summary>
        public const float Slide = 70f;

        public static bool Reduced => ForceReduced || GameSettings.ReduceMotion;
        /// <summary>Autoplay's -reducemotion: as if the setting were on, for this run only (the device's settings are left alone).</summary>
        public static bool ForceReduced;

        /// <summary>A screen coming in: <paramref name="from"/> is where it starts, relative to where it rests.</summary>
        public static void Enter(RectTransform root, Vector2 from)
        {
            if (root == null) return;
            var old = root.GetComponent<MotionEnter>();
            if (old != null) old.Finish();
            root.gameObject.AddComponent<MotionEnter>().Begin(Reduced ? Vector2.zero : from, !Reduced);
        }

        /// <summary>A pop-up panel springing open, and the dim behind it fading up (either may be null).</summary>
        public static void Pop(RectTransform panel, Graphic dim = null)
        {
            var host = panel != null ? panel.gameObject : dim != null ? dim.gameObject : null;
            if (host == null) return;
            host.AddComponent<MotionPop>().Begin(panel, dim, !Reduced);
        }

        /// <summary>Makes a button or card press down while held (not the fight's own buttons).</summary>
        public static void Pressable(Component target)
        {
            if (target != null && target.GetComponent<PressFeedback>() == null) target.gameObject.AddComponent<PressFeedback>();
        }

        public static float EaseOut(float t) { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }

        /// <summary>Overshoots a little and settles: a spring.</summary>
        public static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }

    /// <summary>A screen sliding and fading in, its direct parts fading up one after another. Removes itself when done.</summary>
    sealed class MotionEnter : MonoBehaviour
    {
        RectTransform _rt;
        Vector2 _rest, _from;
        CanvasGroup _group;
        readonly List<CanvasGroup> _parts = new List<CanvasGroup>();
        float _age, _length;
        bool _stagger;

        public void Begin(Vector2 from, bool stagger)
        {
            _rt = (RectTransform)transform;
            _rest = _rt.anchoredPosition;
            _from = from;
            _stagger = stagger;
            // The screen's fade stays on it, fully up between entrances (a second entrance can start in the same frame)
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _length = stagger ? UiMotion.ScreenSeconds : UiMotion.FadeSeconds;
            if (stagger)
            {
                // The screen's own parts (panels, cards, buttons) one after another; a part that fades itself is left alone
                foreach (Transform c in transform)
                {
                    if (_parts.Count >= UiMotion.MaxStaggered) break;
                    if (!c.gameObject.activeSelf || c.GetComponent<CanvasGroup>() != null) continue;
                    _parts.Add(c.gameObject.AddComponent<CanvasGroup>());
                }
                _length = Mathf.Max(_length, (_parts.Count - 1) * UiMotion.Stagger + UiMotion.PartSeconds);
            }
            Apply();
        }

        void Update()
        {
            _age += Time.unscaledDeltaTime;
            if (_age >= _length) { Finish(); return; }
            Apply();
        }

        void Apply()
        {
            float screen = _stagger ? UiMotion.ScreenSeconds : UiMotion.FadeSeconds;
            float e = UiMotion.EaseOut(_age / screen);
            _rt.anchoredPosition = _rest + _from * (1f - e);
            if (_group != null) _group.alpha = Mathf.Clamp01(_age / (screen * 0.7f));
            for (int i = 0; i < _parts.Count; i++)
                if (_parts[i] != null) _parts[i].alpha = UiMotion.EaseOut((_age - i * UiMotion.Stagger) / UiMotion.PartSeconds);
        }

        /// <summary>Straight to the end (another entrance is starting, or the time is up).</summary>
        public void Finish()
        {
            if (_rt != null) _rt.anchoredPosition = _rest;
            foreach (var p in _parts) if (p != null) { p.alpha = 1f; Destroy(p); }
            _parts.Clear();
            if (_group != null) _group.alpha = 1f;
            Destroy(this);
        }
    }

    /// <summary>A pop-up springing open from a little smaller, and its dim fading up. Removes itself when done.</summary>
    sealed class MotionPop : MonoBehaviour
    {
        RectTransform _panel;
        Graphic _dim;
        float _dimAlpha, _age;
        bool _grow;
        CanvasGroup _group;

        public void Begin(RectTransform panel, Graphic dim, bool grow)
        {
            _panel = panel;
            _dim = dim;
            _grow = grow;
            if (_dim != null) _dimAlpha = _dim.color.a;
            if (_panel != null && _panel.GetComponent<CanvasGroup>() == null) _group = _panel.gameObject.AddComponent<CanvasGroup>();
            Apply();
        }

        float Length => _grow ? UiMotion.PopSeconds : UiMotion.FadeSeconds;

        void Update()
        {
            _age += Time.unscaledDeltaTime;
            if (_age >= Length) { Finish(); return; }
            Apply();
        }

        void Apply()
        {
            float t = _age / Length;
            if (_panel != null && _grow) _panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.86f, 1f, UiMotion.EaseOutBack(t));
            if (_group != null) _group.alpha = Mathf.Clamp01(t * 2.2f);
            if (_dim != null) { var c = _dim.color; c.a = _dimAlpha * UiMotion.EaseOut(t * 1.4f); _dim.color = c; }
        }

        bool _done;

        void Finish()
        {
            Restore();
            if (_group != null) { _group.alpha = 1f; Destroy(_group); }
            Destroy(this);
        }

        void Restore()
        {
            if (_done) return;
            _done = true;
            if (_panel != null) _panel.localScale = Vector3.one;
            if (_dim != null) { var c = _dim.color; c.a = _dimAlpha; _dim.color = c; }
        }

        // Closed before it finished opening: a dim that outlives the pop-up (the router's own) is left at full strength
        void OnDestroy() => Restore();
    }

    /// <summary>A button or card that sinks a little while pressed and springs back when let go.</summary>
    public sealed class PressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        const float Pressed = 0.93f, Speed = 24f;
        Vector3 _rest;
        bool _down, _restSet;
        float _k = 1f;
        Selectable _sel;

        void Awake()
        {
            _sel = GetComponent<Selectable>();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_sel != null && !_sel.IsInteractable()) return;
            // Only buttons and cards: a tap anywhere on a dim or a whole screen does not shrink the screen
            var r = ((RectTransform)transform).rect;
            if (r.width > 1100f || r.height > 760f) return;
            if (!_restSet) { _rest = transform.localScale; _restSet = true; }
            _down = !UiMotion.Reduced;
            enabled = true;
        }

        public void OnPointerUp(PointerEventData e) => _down = false;
        public void OnPointerExit(PointerEventData e) => _down = false;

        void Update()
        {
            if (!_restSet) { enabled = false; return; }
            float target = _down ? Pressed : 1f;
            _k = Mathf.Lerp(_k, target, 1f - Mathf.Exp(-Speed * Time.unscaledDeltaTime));
            transform.localScale = _rest * _k;
            if (!_down && Mathf.Abs(_k - 1f) < 0.001f) { _k = 1f; transform.localScale = _rest; enabled = false; }
        }

        void OnDisable()
        {
            // A screen hidden mid-press comes back at its size
            if (_restSet) transform.localScale = _rest;
            _k = 1f;
            _down = false;
        }
    }
}
