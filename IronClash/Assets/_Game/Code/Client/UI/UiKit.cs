using System;
using UnityEngine;
using UnityEngine.UI;
using UImage = UnityEngine.UI.Image;
using UButton = UnityEngine.UI.Button;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Building blocks for every Phase 7 screen, made from the owner's menu kit (Resources/UI, imported by
    /// ArtSource/tools/import_expansion_pack.py). All layout is in 1920 x 1080 reference pixels; the canvas scales to
    /// the screen and a safe-area root keeps content clear of notches and rounded corners.
    /// Text goes through <see cref="L"/> (localisation) and honours the player's text-size setting.
    /// </summary>
    public static class UiKit
    {
        public const string Dir = "UI/";
        public static readonly Color TextColour = new Color(0.96f, 0.96f, 0.97f);
        public static readonly Color Muted = new Color(0.68f, 0.71f, 0.75f);
        public static readonly Color Hazard = new Color(0.98f, 0.76f, 0.16f);

        static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.Load<Font>("Fonts/Roboto-Bold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static Sprite LoadSprite(string name) => Resources.Load<Sprite>(Dir + name);

        /// <summary>A screen-space canvas at the reference resolution with a safe-area child to build in.</summary>
        public static RectTransform MakeScreen(string name, int order, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // 16:9 to 21:9 phones and 4:3 tablets
            go.AddComponent<RedrawOnRescale>();
            go.AddComponent<GraphicRaycaster>();
            var safe = new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(go.transform, false);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeArea>();
            return safe;
        }

        public static RectTransform Rect(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static UImage Img(string name, RectTransform parent, string sprite, Vector2 anchor, Vector2 pos, Vector2 size, bool raycast = false)
        {
            var rt = Rect(name, parent, anchor, pos, size);
            var img = rt.gameObject.AddComponent<UImage>();
            img.sprite = sprite != null ? LoadSprite(sprite) : null;
            img.raycastTarget = raycast;
            if (img.sprite != null && img.sprite.border != Vector4.zero) img.type = UImage.Type.Sliced;
            else img.preserveAspect = sprite != null;
            return img;
        }

        /// <summary>A picture cut to fill its box, centred, what does not fit trimmed off (the owner's mode pictures on cards
        /// and buttons). Null when the picture is missing: the box stays empty.</summary>
        public static UImage Cover(string name, RectTransform parent, string sprite, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var s = LoadSprite(sprite);
            if (s == null) return null;
            var box = Rect(name, parent, anchor, pos, size);
            box.gameObject.AddComponent<RectMask2D>();
            var img = Img("Picture", box, null, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            img.sprite = s;
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = s.rect.width / s.rect.height;
            return img;
        }

        /// <summary>A picture in place of a button's icon, as tall as the button allows, the label moved over beside it.
        /// Call it straight after <see cref="MakeButton"/>, before the label is changed.</summary>
        public static UImage Thumb(UButton b, string sprite)
        {
            var rt = (RectTransform)b.transform;
            var s = LoadSprite(sprite);
            if (s == null) return null;
            var size = rt.sizeDelta;
            float h = size.y - 18f, w = Mathf.Min(h * s.rect.width / s.rect.height, size.x * 0.42f);
            var icon = rt.Find("Icon");
            if (icon != null) UnityEngine.Object.Destroy(icon.gameObject);
            var pic = Cover("Thumb", rt, sprite, new Vector2(0f, 0.5f), new Vector2(9f, 0f), new Vector2(w, h));
            if (rt.Find("Label") is RectTransform label)
            {
                // Beside the picture on one line, a little smaller when it is long ("Weekend event"), never wrapped
                float left = 9f + w + 6f;
                label.anchoredPosition = new Vector2((left - 22f) * 0.5f, label.anchoredPosition.y); // clear of the button's frame on the right
                var t = label.GetComponent<Text>();
                label.sizeDelta = new Vector2(size.x - left - 30f, t != null ? Mathf.Min(label.sizeDelta.y, t.fontSize * 1.3f) : label.sizeDelta.y);
                if (t != null)
                {
                    t.resizeTextForBestFit = true;
                    t.resizeTextMaxSize = t.fontSize;
                    t.resizeTextMinSize = Mathf.Max(14, Mathf.RoundToInt(t.fontSize * 0.6f));
                    t.verticalOverflow = VerticalWrapMode.Truncate; // best fit is skipped while text may overflow
                }
            }
            return pic;
        }

        /// <summary>A stretchable panel from the menu kit (fixed corners, stretched edges and centre).</summary>
        public static UImage Panel(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size) =>
            Img(name, parent, "Slice_panel", anchor, pos, size, raycast: true);

        /// <summary>Text from a localisation key. Size is in reference pixels before the player's text-size setting.</summary>
        public static Text Label(string name, RectTransform parent, string key, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, params object[] args)
        {
            var rt = Rect(name, parent, anchor, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = Mathf.RoundToInt(size * GameSettings.TextScale);
            t.alignment = align;
            t.color = TextColour;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = key == null ? "" : L.T(key, args);
            // Text laid straight on a screen's background art gets a dark edge, or it is lost on busy pictures (phone test, 6 Dec 2026)
            if (ScreenRoots.Contains(parent)) Outline(t);
            return t;
        }

        /// <summary>The roots of open screens; text placed directly on one sits on background art.</summary>
        public static readonly System.Collections.Generic.HashSet<Transform> ScreenRoots = new System.Collections.Generic.HashSet<Transform>();

        /// <summary>Gives text a dark edge so it reads on any picture; safe to call twice.</summary>
        public static Outline Outline(Text t, float distance = 2f)
        {
            var o = t.GetComponent<Outline>();
            if (o == null) o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(distance, -distance);
            return o;
        }

        public static readonly Color Primary = new Color(1f, 0.86f, 0.45f);
        /// <summary>Text on the hazard-yellow primary button.</summary>
        public static readonly Color OnPrimary = new Color(0.09f, 0.08f, 0.06f);

        /// <summary>A menu-kit button: sliced normal and pressed art, a localised label, and an optional icon.</summary>
        public static UButton MakeButton(string name, RectTransform parent, string key, Action onClick, Vector2 anchor, Vector2 pos, Vector2 size, string icon = null, bool primary = false)
        {
            // The main action is the hazard-yellow button
            var img = Img(name, parent, primary ? "Slice_button-primary" : "Slice_button", anchor, pos, size, raycast: true);
            var b = img.gameObject.AddComponent<UButton>();
            b.transition = Selectable.Transition.SpriteSwap;
            // The yellow button stays yellow while it is held (it shrinks instead): on the dark pressed art its dark text was lost
            b.spriteState = new SpriteState { pressedSprite = primary ? null : LoadSprite("Slice_button-pressed"), disabledSprite = LoadSprite("Slice_button-disabled") };
            b.onClick.AddListener(() => { GameAudio.Play(primary ? "ui_confirm" : "ui_click", ui: true); onClick?.Invoke(); });
            UiMotion.Pressable(b);
            float iconSize = size.y * 0.62f;
            float textLeft = 0f;
            if (icon != null)
            {
                Img("Icon", img.rectTransform, icon, new Vector2(0f, 0.5f), new Vector2(size.y * 0.25f, 0f), new Vector2(iconSize, iconSize));
                textLeft = size.y * 0.25f + iconSize;
            }
            var label = Label("Label", img.rectTransform, key, Mathf.RoundToInt(size.y * 0.36f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(textLeft * 0.5f, 0f), new Vector2(size.x - textLeft - 24f, size.y));
            label.fontStyle = FontStyle.Bold;
            if (primary) label.color = OnPrimary;
            return b;
        }

        static bool IsPrimary(UButton b) { var g = b.GetComponent<UImage>(); return g != null && g.sprite != null && g.sprite.name == "Slice_button-primary"; }

        /// <summary>A square button showing only an icon (back, settings, pause).</summary>
        public static UButton IconButton(string name, RectTransform parent, string icon, Action onClick, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var img = Img(name, parent, "Slice_button", anchor, pos, size, raycast: true);
            var b = img.gameObject.AddComponent<UButton>();
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState { pressedSprite = LoadSprite("Slice_button-pressed"), disabledSprite = LoadSprite("Slice_button-disabled") };
            b.onClick.AddListener(() => { GameAudio.Play(icon == "Icon_back" || icon == "Icon_close" ? "ui_back" : "ui_click", ui: true); onClick?.Invoke(); });
            Img("Icon", img.rectTransform, icon, new Vector2(0.5f, 0.5f), Vector2.zero, size * 0.72f);
            UiMotion.Pressable(b);
            return b;
        }

        /// <summary>A button that is just its icon (the icon art has its own frame, like the pause button): it dims when pressed.</summary>
        public static UButton FramedIconButton(string name, RectTransform parent, string icon, Action onClick, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var img = Img(name, parent, icon, anchor, pos, size, raycast: true);
            var b = img.gameObject.AddComponent<UButton>();
            b.transition = Selectable.Transition.ColorTint;
            b.colors = new ColorBlock { normalColor = Color.white, highlightedColor = Color.white, selectedColor = Color.white, pressedColor = new Color(0.75f, 0.75f, 0.75f), disabledColor = new Color(1f, 1f, 1f, 0.5f), colorMultiplier = 1f, fadeDuration = 0.06f };
            b.onClick.AddListener(() => { GameAudio.Play("ui_click", ui: true); onClick?.Invoke(); });
            return b;
        }

        /// <summary>Makes a card or tab pressable, with the click every button has.</summary>
        public static UButton Clickable(UImage img, Action onClick, bool press = true)
        {
            var b = img.gameObject.AddComponent<UButton>();
            b.onClick.AddListener(() => { GameAudio.Play("ui_click", ui: true); onClick(); });
            if (press) UiMotion.Pressable(b);
            return b;
        }

        /// <summary>
        /// A list that scrolls when it is taller than its place: from <paramref name="top"/> below the parent's top down to
        /// <paramref name="bottom"/> above its foot. Returns where to build (origin top-left). A screen that rebuilds itself
        /// passes back the position it was told by <paramref name="moved"/>.
        /// </summary>
        public static RectTransform Scroll(string name, RectTransform parent, float left, float top, float width, float bottom, float height, float at = 0f, Action<float> moved = null)
        {
            var window = Img(name, parent, null, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, raycast: true);
            window.color = Color.clear; // what a drag between the cards takes hold of
            var rt = window.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0f, 1f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(left + width, -top);
            window.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", rt, new Vector2(0f, 1f), new Vector2(0f, at), new Vector2(width, height));

            var bar = Img("Bar", rt, null, new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            bar.color = new Color(0f, 0f, 0f, 0.45f);
            bar.rectTransform.anchorMin = new Vector2(1f, 0f);
            bar.rectTransform.anchorMax = Vector2.one;
            bar.rectTransform.offsetMin = new Vector2(-8f, 0f);
            bar.rectTransform.offsetMax = Vector2.zero;
            var handle = Img("Handle", bar.rectTransform, null, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            handle.color = Hazard;
            var sb = bar.gameObject.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handle.rectTransform;
            sb.transition = Selectable.Transition.None;
            sb.interactable = false;

            var list = window.gameObject.AddComponent<ScrollRect>();
            list.content = content;
            list.viewport = rt;
            list.horizontal = false;
            list.movementType = ScrollRect.MovementType.Clamped;
            list.scrollSensitivity = 60f;
            list.verticalScrollbar = sb;
            list.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            if (moved != null) list.onValueChanged.AddListener(_ => moved(content.anchoredPosition.y));
            return content;
        }

        /// <summary>
        /// Turns a button off or back on. A kit button shows the disabled art (its sprite swap); anything else is greyed out.
        /// </summary>
        public static void SetEnabled(UButton b, bool on)
        {
            b.interactable = on;
            var g = b.GetComponent<UImage>();
            bool art = b.transition == Selectable.Transition.SpriteSwap && b.spriteState.disabledSprite != null && b.spriteState.disabledSprite.name == "Slice_button-disabled";
            g.color = on || art ? Color.white : new Color(0.55f, 0.55f, 0.58f, 0.85f);
            foreach (var t in b.GetComponentsInChildren<Text>()) t.color = on ? (IsPrimary(b) ? OnPrimary : TextColour) : Muted;
            foreach (var i in b.GetComponentsInChildren<UImage>())
                if (i != g) i.color = on ? Color.white : new Color(1f, 1f, 1f, 0.45f); // the icon fades with it
        }
    }
}
