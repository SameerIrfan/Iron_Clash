using System;
using System.Collections.Generic;
using IronClash.Client.Flow;
using IronClash.Core.Economy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>A menu screen. Builds its own uGUI under <see cref="Root"/> from UiKit pieces.</summary>
    public abstract class UiScreen
    {
        public UiRouter Router { get; internal set; }
        public RectTransform Root { get; internal set; }

        /// <summary>Full-screen art behind the screen (and behind any 3D robot), from Resources/UI; null = none.</summary>
        public virtual string Background => null;
        /// <summary>Profile, currencies and settings along the top.</summary>
        public virtual bool TopBar => true;
        /// <summary>Dims what is underneath (dialog-style screens such as Pause).</summary>
        public virtual bool Modal => false;
        /// <summary>Where the 3D robot stands on screen (viewport 0..1), or null for no robot.</summary>
        public virtual Vector2? Showcase => null;
        public virtual string TitleKey => null;

        public abstract void Build();
        public virtual void Tick() { }
        public virtual void OnClose() { }
        /// <summary>Back on top after the screen above it closed.</summary>
        public virtual void OnShown() { }
        /// <summary>Back button / Escape. Return false to stay.</summary>
        public virtual bool OnBack() => true;

        protected static Vector2 TopLeft => new Vector2(0f, 1f);
        protected static Vector2 TopRight => new Vector2(1f, 1f);
        protected static Vector2 Centre => new Vector2(0.5f, 0.5f);
        protected static Vector2 BottomRight => new Vector2(1f, 0f);
        protected static Vector2 BottomLeft => new Vector2(0f, 0f);
    }

    /// <summary>
    /// Screen navigation for every menu (README.md, Appendix D): a stack with Back (Android back button and Escape),
    /// full-screen background art on a camera-space layer so 3D robots draw in front of it, a top bar, toasts and a
    /// confirm dialog. Battles hide the menus; the battle HUD is separate.
    /// </summary>
    public sealed class UiRouter : MonoBehaviour
    {
        readonly List<UiScreen> _stack = new List<UiScreen>();
        RectTransform _content, _overlay, _topBar;
        Canvas _bgCanvas, _canvas;
        Image _background, _dim;
        Image _toastPlate, _toastIcon;
        Text _toast, _coins, _cash, _name, _level;
        float _toastAge = 99f;
        GameObject _confirm;

        public UiScreen Current => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;
        bool _suppressBackground;
        /// <summary>During a battle no menu art is drawn behind the arena (pause and results sit over the fight).</summary>
        public bool SuppressBackground { get => _suppressBackground; set { _suppressBackground = value; Apply(); } }
        public bool Visible => _canvas.enabled;
        public int Depth => _stack.Count;
        /// <summary>Raised when Back is pressed on the bottom screen (Home asks to quit).</summary>
        public event Action BackAtRoot;
        /// <summary>Raised when Back is pressed while the menus are hidden (in a battle).</summary>
        public event Action BackInBattle;

        public static UiRouter Create(Transform parent, Camera cam)
        {
            var go = new GameObject("UiRouter");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<UiRouter>();
            r.Build(cam);
            return r;
        }

        void Build(Camera cam)
        {
            // Background layer: camera space, far behind any 3D robot
            var bgRoot = new GameObject("Background", typeof(RectTransform));
            bgRoot.transform.SetParent(transform, false);
            _bgCanvas = bgRoot.AddComponent<Canvas>();
            _bgCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            _bgCanvas.worldCamera = cam;
            _bgCanvas.planeDistance = 100f;
            _bgCanvas.sortingOrder = -100;
            var bgScaler = bgRoot.AddComponent<CanvasScaler>();
            bgScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            bgScaler.referenceResolution = new Vector2(1920f, 1080f);
            bgScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _background = new GameObject("Art", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _background.transform.SetParent(bgRoot.transform, false);
            UiKit.Stretch(_background.rectTransform);
            _background.raycastTarget = false;
            var fit = _background.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; // fill the screen, crop the overflow
            fit.aspectRatio = 16f / 9f;

            // Foreground: screens, top bar, toasts, dialogs
            var safe = UiKit.MakeScreen("Menus", 20, transform);
            _canvas = safe.parent.GetComponent<Canvas>();
            _dim = UiKit.Img("Dim", (RectTransform)safe.parent, null, Centre, Vector2.zero, Vector2.zero, raycast: true);
            UiKit.Stretch(_dim.rectTransform);
            _dim.color = new Color(0f, 0f, 0f, 0.6f);
            _dim.transform.SetAsFirstSibling();
            _dim.enabled = false;
            _content = UiKit.Rect("Content", safe, Centre, Vector2.zero, Vector2.zero);
            UiKit.Stretch(_content);
            BuildTopBar(safe);
            _overlay = UiKit.Rect("Overlay", safe, Centre, Vector2.zero, Vector2.zero);
            UiKit.Stretch(_overlay);
            _toast = UiKit.Label("Toast", _overlay, null, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, ToastY), new Vector2(1400f, 68f));
            _toast.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            // A dark plate behind it, as wide as the text, so it reads over buttons
            _toastPlate = UiKit.Rect("ToastPlate", _overlay, new Vector2(0.5f, 1f), new Vector2(0f, ToastY), new Vector2(400f, 68f)).gameObject.AddComponent<Image>();
            _toastPlate.color = new Color(0.03f, 0.04f, 0.06f, 0.92f);
            _toastPlate.raycastTarget = false;
            _toastPlate.transform.SetSiblingIndex(_toast.transform.GetSiblingIndex());
            _toastIcon = UiKit.Img("ToastIcon", _overlay, null, new Vector2(0.5f, 1f), new Vector2(0f, ToastY), new Vector2(ToastIcon, ToastIcon));
            _toastIcon.preserveAspect = true;
            _toastIcon.raycastTarget = false;
            _toast.enabled = _toastPlate.enabled = _toastIcon.enabled = false;
            LocalPlayer.Changed += RefreshTopBar;
        }

        static Vector2 Centre => new Vector2(0.5f, 0.5f);

        void BuildTopBar(RectTransform safe)
        {
            _topBar = UiKit.Rect("TopBar", safe, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 110f));
            _topBar.anchorMin = new Vector2(0f, 1f);
            _topBar.anchorMax = new Vector2(1f, 1f);
            _topBar.pivot = new Vector2(0.5f, 1f);
            _topBar.sizeDelta = new Vector2(0f, 110f);
            var strip = UiKit.Img("Strip", _topBar, null, Centre, Vector2.zero, Vector2.zero);
            UiKit.Stretch(strip.rectTransform);
            strip.color = new Color(0.03f, 0.035f, 0.045f, 0.72f);

            var back = UiKit.IconButton("Back", _topBar, "Icon_back", () => Back(), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(96f, 84f));
            back.name = "BackButton";
            UiKit.Img("Avatar", _topBar, "Avatar_avatar-red-spinner", new Vector2(0f, 0.5f), new Vector2(130f, 0f), new Vector2(88f, 88f));
            UiKit.Img("AvatarFrame", _topBar, "Avatar_avatar-frame", new Vector2(0f, 0.5f), new Vector2(130f, 0f), new Vector2(88f, 88f));
            _name = UiKit.Label("Name", _topBar, null, 30, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(232f, 16f), new Vector2(420f, 44f));
            _level = UiKit.Label("Level", _topBar, null, 22, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(232f, -22f), new Vector2(420f, 34f));
            _level.color = UiKit.Muted;

            UiKit.IconButton("Settings", _topBar, "Icon_settings", () => { if (!(Current is Screens.SettingsScreen)) Push(new Screens.SettingsScreen()); }, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(96f, 84f));
            _cash = Counter("SpecialCash", "Currency_special-cash", -140f);
            _coins = Counter("Coins", "Currency_coins", -440f);
            RefreshTopBar();
        }

        Text Counter(string name, string icon, float x)
        {
            var plate = UiKit.Img(name, _topBar, "Slice_tab", new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(280f, 76f));
            UiKit.Img("Icon", plate.rectTransform, icon, new Vector2(0f, 0.5f), new Vector2(-14f, 0f), new Vector2(84f, 84f));
            return UiKit.Label("Value", plate.rectTransform, null, 32, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(180f, 60f));
        }

        void RefreshTopBar()
        {
            if (_coins == null) return;
            _coins.text = LocalPlayer.Balance(Currency.Coins).ToString("N0");
            _cash.text = LocalPlayer.Balance(Currency.SpecialCash).ToString("N0");
            _name.text = LocalPlayer.DisplayName;
            _level.text = L.T("profile.level", LocalPlayer.Data.Level);
        }

        // ---------- Navigation ----------

        public void Push(UiScreen screen)
        {
            if (Current != null && !screen.Modal) Current.Root.gameObject.SetActive(false);
            Open(screen);
        }

        /// <summary>Clears the stack and opens <paramref name="screen"/> as the new bottom screen.</summary>
        public void Reset(UiScreen screen)
        {
            while (_stack.Count > 0) CloseTop();
            Open(screen);
        }

        public void Back()
        {
            if (_confirm != null) { Destroy(_confirm); _confirm = null; return; }
            if (Current == null) return;
            if (!Current.OnBack()) return;
            if (_stack.Count <= 1) { BackAtRoot?.Invoke(); return; }
            CloseTop();
            if (Current != null)
            {
                Current.Root.gameObject.SetActive(true);
                Current.OnShown();
            }
            Apply();
        }

        /// <summary>Hides all menus (a battle is starting); the stack is kept for coming back.</summary>
        public void Hide()
        {
            _canvas.enabled = false;
            _bgCanvas.enabled = false;
        }

        public void ShowMenus()
        {
            _canvas.enabled = true;
            Apply();
        }

        void Open(UiScreen screen)
        {
            screen.Router = this;
            screen.Root = UiKit.Rect(screen.GetType().Name, _content, Centre, Vector2.zero, Vector2.zero);
            UiKit.Stretch(screen.Root);
            UiKit.ScreenRoots.Add(screen.Root);
            _stack.Add(screen);
            screen.Build();
            _canvas.enabled = true;
            Apply();
        }

        void CloseTop()
        {
            var top = Current;
            _stack.RemoveAt(_stack.Count - 1);
            top.OnClose();
            UiKit.ScreenRoots.Remove(top.Root);
            Destroy(top.Root.gameObject);
        }

        void Apply()
        {
            var s = Current;
            if (s == null) return;
            // Background: the nearest non-modal screen's art
            string bg = null;
            for (int i = _stack.Count - 1; i >= 0 && bg == null; i--)
                if (!_stack[i].Modal || i == 0) bg = _stack[i].Background;
            _background.sprite = bg != null ? UiKit.LoadSprite(bg) : null;
            BackgroundName = bg;
            _bgCanvas.enabled = bg != null && _canvas.enabled && !_suppressBackground;
            _dim.enabled = s.Modal;
            _dim.transform.SetSiblingIndex(0);
            _topBar.gameObject.SetActive(s.TopBar && !s.Modal);
            _topBar.Find("BackButton").gameObject.SetActive(_stack.Count > 1);
            // Avatar and name shift right of the back button only when it shows
            RefreshTopBar();
        }

        /// <summary>The background art showing now (a Resources/UI sprite name), or null.</summary>
        public string BackgroundName { get; private set; }

        /// <summary>The 3D robot's place on screen for the current screen (viewport coordinates), if any.</summary>
        public Vector2? ShowcaseAt
        {
            get
            {
                if (!_canvas.enabled) return null;
                for (int i = _stack.Count - 1; i >= 0; i--)
                {
                    if (_stack[i].Showcase.HasValue) return _stack[i].Showcase;
                    if (!_stack[i].Modal) return null;
                }
                return null;
            }
        }

        // ---------- Global overlays ----------

        const float ToastIcon = 60f;
        const float ToastY = -21f; // the top edge: centred on the 110-high top bar

        /// <summary>
        /// A short message over everything for a moment, with an optional icon (UI sprite name) before it. It sits over the top
        /// bar: lower down it covered cards, stats and buttons on almost every screen (phone test, 6 Dec 2026).
        /// </summary>
        public void Toast(string text, string icon = null)
        {
            _toast.text = text;
            _toast.enabled = _toastPlate.enabled = true;
            var sprite = icon == null ? null : UiKit.LoadSprite(icon);
            float words = Mathf.Min(_toast.preferredWidth, 1400f), extra = sprite != null ? ToastIcon + 12f : 0f;
            _toastPlate.rectTransform.sizeDelta = new Vector2(words + extra + 60f, 68f);
            _toast.rectTransform.anchoredPosition = new Vector2(extra * 0.5f, ToastY);
            _toastIcon.enabled = sprite != null;
            _toastIcon.sprite = sprite;
            _toastIcon.rectTransform.anchoredPosition = new Vector2(-(words + extra) * 0.5f + ToastIcon * 0.5f, ToastY - (68f - ToastIcon) * 0.5f);
            _toastAge = 0f;
        }

        /// <summary>A yes/no dialog over everything. Nothing destructive happens without it.</summary>
        public void Confirm(string message, string confirmKey, Action onConfirm)
        {
            if (_confirm != null) Destroy(_confirm);
            var dim = UiKit.Img("Confirm", _overlay, null, Centre, Vector2.zero, Vector2.zero, raycast: true);
            UiKit.Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.7f);
            _confirm = dim.gameObject;
            var panel = UiKit.Panel("Panel", dim.rectTransform, Centre, Vector2.zero, new Vector2(900f, 420f)).rectTransform;
            var msg = UiKit.Label("Message", panel, null, 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(800f, 200f));
            msg.text = message;
            UiKit.MakeButton("Cancel", panel, "common.cancel", () => { Destroy(_confirm); _confirm = null; }, new Vector2(0f, 0f), new Vector2(60f, 50f), new Vector2(360f, 100f));
            UiKit.MakeButton("Yes", panel, confirmKey, () => { Destroy(_confirm); _confirm = null; onConfirm?.Invoke(); }, new Vector2(1f, 0f), new Vector2(-60f, 50f), new Vector2(360f, 100f), primary: true);
        }

        /// <summary>A pop-up panel over the screen, filled by the caller. Back, a tap beside it or <see cref="CloseModal"/> closes it.</summary>
        public RectTransform Modal(Vector2 size)
        {
            CloseModal();
            var dim = UiKit.Img("Modal", _overlay, null, Centre, Vector2.zero, Vector2.zero, raycast: true);
            UiKit.Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.7f);
            UiKit.Clickable(dim, CloseModal).transition = Selectable.Transition.None;
            _confirm = dim.gameObject;
            var panel = UiKit.Panel("Panel", dim.rectTransform, Centre, Vector2.zero, size);
            panel.raycastTarget = true; // a tap on the panel itself does not close it
            return panel.rectTransform;
        }

        public void CloseModal()
        {
            if (_confirm != null) Destroy(_confirm);
            _confirm = null;
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) // Android back arrives as Escape
            {
                if (_canvas.enabled) Back();
                else BackInBattle?.Invoke();
            }
            if (_toast.enabled)
            {
                _toastAge += Time.deltaTime;
                var c = _toast.color;
                c.a = Mathf.Clamp01((2.6f - _toastAge) / 0.4f);
                _toast.color = c;
                _toastPlate.color = new Color(0.03f, 0.04f, 0.06f, 0.92f * c.a);
                _toastIcon.color = new Color(1f, 1f, 1f, c.a);
                if (_toastAge > 2.6f) _toast.enabled = _toastPlate.enabled = _toastIcon.enabled = false;
            }
            if (_canvas.enabled) Current?.Tick();
        }

        void OnDestroy() => LocalPlayer.Changed -= RefreshTopBar;
    }
}
