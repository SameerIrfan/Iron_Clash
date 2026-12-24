using System.Collections.Generic;
using IronClash.Client.UI.Screens;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>
    /// A controller in the menus (README.md, Appendix A, 7i): the D-pad, the left stick or the arrow keys move a selection
    /// to the nearest button that way, A (or Enter) presses it, B goes back, and Start pauses a fight (and resumes it from the
    /// pause menu). The selection stays in the top layer (a dialog's buttons while one is open), starts on a screen's main
    /// action (the hazard-yellow button; Cancel in a yes/no dialog), comes back to where it was when a screen is returned to,
    /// and scrolls a list to keep itself in view. It is marked by hazard-yellow corners, which go as soon as the screen is
    /// touched or clicked.
    /// </summary>
    public sealed class GamepadNav : MonoBehaviour
    {
        /// <summary>The menus are being driven by a controller or the arrow keys (the selection shows).</summary>
        public static bool Active { get; private set; }

        UiRouter _router;
        Selectable _sel;
        string _selName;
        object _layer;
        readonly Dictionary<UiScreen, string> _remembered = new Dictionary<UiScreen, string>();
        RectTransform _frame;
        Vector2Int _held;
        float _repeatAt;

        const float FirstRepeat = 0.38f, Repeat = 0.12f, Pad = 10f, Arm = 34f, Thick = 7f;

        public static GamepadNav Attach(UiRouter router)
        {
            var nav = router.gameObject.AddComponent<GamepadNav>();
            nav._router = router;
            return nav;
        }

        void Start()
        {
            // The selection is moved and pressed here (on the top layer only), so the input module's own navigation and
            // submit are switched off; pointers, touches and scrolling still go through it.
            var module = EventSystem.current != null ? EventSystem.current.GetComponent<InputSystemUIInputModule>() : null;
            if (module != null)
            {
                module.move = null;
                module.submit = null;
            }
            BuildFrame();
        }

        // ------------------------------------------------------------------ input

        void Update()
        {
            if (Flow.Ads.Busy) { Show(false); return; }
            var pad = Gamepad.current;
            var keys = Keyboard.current;
            if (Active && PointerUsed()) Leave();

            if (!_router.Visible)
            {
                // In a fight the controller drives; Start pauses
                Show(false);
                if (pad != null && pad.startButton.wasPressedThisFrame) _router.PressBack();
                return;
            }

            var dir = Direction(pad, keys, out bool fresh);
            bool submit = (pad != null && pad.buttonSouth.wasPressedThisFrame) || (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame));
            bool back = pad != null && pad.buttonEast.wasPressedThisFrame;
            bool start = pad != null && pad.startButton.wasPressedThisFrame;

            if (!Active)
            {
                if (!fresh && !submit && !back && !start) { Show(false); return; }
                // The first press only wakes the selection (a direction or A shows where it is; B and Start still act)
                Active = true;
                _layer = null;
                fresh = false;
                submit = false;
            }

            var layer = Layer(out var roots);
            if (!ReferenceEquals(layer, _layer))
            {
                if (_layer is UiScreen before && _selName != null) _remembered[before] = _selName;
                _layer = layer;
                _sel = null;
                string name = layer is UiScreen s && _remembered.TryGetValue(s, out var n) ? n : null;
                Select(Named(roots, name) ?? Default(roots, layer));
            }
            else if (!Usable(_sel, roots))
                Select(Named(roots, _selName) ?? Default(roots, layer)); // the screen was built again

            if (fresh && dir != Vector2Int.zero && _sel != null)
            {
                var next = Nearest(roots, _sel, dir);
                if (next != null) { Select(next); GameAudio.Play("ui_click", 0.5f, ui: true); }
            }
            if (submit && _sel != null && _sel.IsInteractable())
                ExecuteEvents.Execute(_sel.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            if (back || (start && _router.Current is PauseScreen)) _router.PressBack();
            Follow();
        }

        /// <summary>A direction pressed this frame, or held long enough to repeat.</summary>
        Vector2Int Direction(Gamepad pad, Keyboard keys, out bool fresh)
        {
            var d = Vector2Int.zero;
            if (pad != null)
            {
                var s = pad.leftStick.ReadValue() + pad.dpad.ReadValue();
                if (Mathf.Abs(s.x) > 0.5f || Mathf.Abs(s.y) > 0.5f)
                    d = Mathf.Abs(s.x) > Mathf.Abs(s.y) ? new Vector2Int(s.x > 0f ? 1 : -1, 0) : new Vector2Int(0, s.y > 0f ? 1 : -1);
            }
            if (d == Vector2Int.zero && keys != null)
            {
                if (keys.upArrowKey.isPressed) d = Vector2Int.up;
                else if (keys.downArrowKey.isPressed) d = Vector2Int.down;
                else if (keys.leftArrowKey.isPressed) d = Vector2Int.left;
                else if (keys.rightArrowKey.isPressed) d = Vector2Int.right;
            }
            fresh = false;
            if (d == Vector2Int.zero) { _held = d; return d; }
            float now = Time.unscaledTime;
            if (d != _held) { _held = d; _repeatAt = now + FirstRepeat; fresh = true; }
            else if (now >= _repeatAt) { _repeatAt = now + Repeat; fresh = true; }
            return d;
        }

        static bool PointerUsed()
        {
            var m = Mouse.current;
            if (m != null && (m.leftButton.wasPressedThisFrame || m.delta.ReadValue().sqrMagnitude > 16f)) return true;
            var t = Touchscreen.current;
            return t != null && t.primaryTouch.press.wasPressedThisFrame;
        }

        void Leave()
        {
            Active = false;
            Show(false);
        }

        // ------------------------------------------------------------------ what can be chosen

        /// <summary>The top layer: an open dialog, else the current screen (with the top bar's Back and Settings unless the
        /// screen is itself a modal panel).</summary>
        object Layer(out List<Transform> roots)
        {
            roots = new List<Transform>();
            var dialog = _router.Dialog;
            if (dialog != null) { roots.Add(dialog.transform); return dialog; }
            var screen = _router.Current;
            if (screen?.Root != null) roots.Add(screen.Root);
            if (screen == null || !screen.Modal) roots.Add(_router.TopBar);
            return screen;
        }

        static readonly List<Selectable> _found = new List<Selectable>();

        static List<Selectable> Candidates(List<Transform> roots)
        {
            var all = new List<Selectable>();
            foreach (var root in roots)
            {
                if (root == null) continue;
                root.GetComponentsInChildren(false, _found);
                foreach (var s in _found)
                    if (s.IsActive() && s.IsInteractable() && !(s is Scrollbar) && ((RectTransform)s.transform).rect.width > 1f) all.Add(s);
            }
            return all;
        }

        static bool Usable(Selectable s, List<Transform> roots)
        {
            if (s == null || !s.IsActive() || !s.IsInteractable()) return false;
            foreach (var r in roots) if (r != null && s.transform.IsChildOf(r)) return true;
            return false;
        }

        static Selectable Named(List<Transform> roots, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var s in Candidates(roots)) if (s.name == name) return s;
            return null;
        }

        /// <summary>Where a layer starts: Cancel in a dialog, else the first hazard-yellow button in reading order (top to
        /// bottom, left to right: PLAY on Home, Quick Match on Choose a mode), else the first button on the screen itself.</summary>
        Selectable Default(List<Transform> roots, object layer)
        {
            var all = Candidates(roots);
            if (all.Count == 0) return null;
            if (layer is GameObject)
            {
                var cancel = all.Find(s => s.name == "Cancel");
                if (cancel != null) return cancel;
            }
            var own = all.FindAll(s => roots.Count == 0 || s.transform.IsChildOf(roots[0]));
            if (own.Count == 0) own = all;
            own.Sort((a, b) =>
            {
                var pa = Centre(a); var pb = Centre(b);
                if (Mathf.Abs(pa.y - pb.y) > 30f) return pb.y.CompareTo(pa.y);
                return pa.x.CompareTo(pb.x);
            });
            foreach (var s in own)
            {
                var img = s.GetComponent<Image>();
                if (img != null && img.sprite != null && img.sprite.name == "Slice_button-primary") return s;
            }
            return own[0];
        }

        /// <summary>The nearest button the way pressed: straight ahead counts for more than off to the side.</summary>
        Selectable Nearest(List<Transform> roots, Selectable from, Vector2Int dir)
        {
            var c = Centre(from);
            var d = new Vector2(dir.x, dir.y);
            Selectable best = null, loose = null;
            float bestScore = float.MaxValue, looseScore = float.MaxValue;
            foreach (var s in Candidates(roots))
            {
                if (s == from) continue;
                var off = Centre(s) - c;
                float along = Vector2.Dot(off, d);
                if (along < 8f) continue;
                float side = Mathf.Abs(off.x * d.y - off.y * d.x);
                if (side <= along * 1.6f)
                {
                    float score = along + side * 2.5f;
                    if (score < bestScore) { bestScore = score; best = s; }
                }
                float ls = along + side * 4f;
                if (ls < looseScore) { looseScore = ls; loose = s; }
            }
            return best ?? loose;
        }

        Vector2 Centre(Selectable s)
        {
            var rt = (RectTransform)s.transform;
            return _router.Overlay.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
        }

        void Select(Selectable s)
        {
            _sel = s;
            _selName = s != null ? s.name : null;
            if (s == null) return;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s.gameObject);
            KeepInView(s);
        }

        /// <summary>Scrolls a list so the selection is inside its window.</summary>
        static void KeepInView(Selectable s)
        {
            var list = s.GetComponentInParent<ScrollRect>();
            if (list == null || list.content == null || list.viewport == null || !s.transform.IsChildOf(list.content)) return;
            var vp = list.viewport;
            var rt = (RectTransform)s.transform;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float bottom = vp.InverseTransformPoint(corners[0]).y, top = vp.InverseTransformPoint(corners[1]).y;
            const float margin = 12f;
            var pos = list.content.anchoredPosition;
            if (top > vp.rect.yMax - margin) pos.y -= top - (vp.rect.yMax - margin);
            else if (bottom < vp.rect.yMin + margin) pos.y += vp.rect.yMin + margin - bottom;
            pos.y = Mathf.Clamp(pos.y, 0f, Mathf.Max(0f, list.content.rect.height - vp.rect.height));
            list.content.anchoredPosition = pos;
            list.velocity = Vector2.zero;
        }

        // ------------------------------------------------------------------ the marker

        void BuildFrame()
        {
            _frame = UiKit.Rect("PadSelection", _router.Overlay, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));
            foreach (var corner in new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) })
            {
                foreach (bool across in new[] { true, false })
                {
                    var bar = UiKit.Img("Bar", _frame, null, corner, Vector2.zero, across ? new Vector2(Arm, Thick) : new Vector2(Thick, Arm));
                    bar.rectTransform.pivot = corner;
                    bar.color = UiKit.Hazard;
                    bar.raycastTarget = false;
                    var o = bar.gameObject.AddComponent<Outline>();
                    o.effectColor = new Color(0f, 0f, 0f, 0.8f);
                    o.effectDistance = new Vector2(2f, -2f);
                }
            }
            Show(false);
        }

        void Show(bool on)
        {
            if (_frame != null && _frame.gameObject.activeSelf != on) _frame.gameObject.SetActive(on);
        }

        void Follow()
        {
            if (_sel == null) { Show(false); return; }
            Show(true);
            _frame.SetAsLastSibling();
            var rt = (RectTransform)_sel.transform;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 a = _router.Overlay.InverseTransformPoint(corners[0]), b = _router.Overlay.InverseTransformPoint(corners[2]);
            float pulse = UiMotion.Reduced ? 0f : Mathf.Sin(Time.unscaledTime * 6f) * 3f;
            _frame.anchoredPosition = (a + b) * 0.5f;
            _frame.sizeDelta = (b - a) + Vector2.one * (2f * Pad + pulse);
        }
    }
}
