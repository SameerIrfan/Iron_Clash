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
            return t;
        }

        /// <summary>A menu-kit button: sliced normal and pressed art, a localised label, and an optional icon.</summary>
        public static UButton MakeButton(string name, RectTransform parent, string key, Action onClick, Vector2 anchor, Vector2 pos, Vector2 size, string icon = null, bool primary = false)
        {
            var img = Img(name, parent, "Slice_button", anchor, pos, size, raycast: true);
            if (primary) img.color = new Color(1f, 0.86f, 0.45f); // the main action reads warmer
            var b = img.gameObject.AddComponent<UButton>();
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState { pressedSprite = LoadSprite("Slice_button-pressed"), disabledSprite = img.sprite };
            b.onClick.AddListener(() => { GameAudio.Play(primary ? "ui_confirm" : "ui_click", ui: true); onClick?.Invoke(); });
            float iconSize = size.y * 0.62f;
            float textLeft = 0f;
            if (icon != null)
            {
                Img("Icon", img.rectTransform, icon, new Vector2(0f, 0.5f), new Vector2(size.y * 0.25f, 0f), new Vector2(iconSize, iconSize));
                textLeft = size.y * 0.25f + iconSize;
            }
            var label = Label("Label", img.rectTransform, key, Mathf.RoundToInt(size.y * 0.36f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(textLeft * 0.5f, 0f), new Vector2(size.x - textLeft - 24f, size.y));
            label.fontStyle = FontStyle.Bold;
            return b;
        }

        /// <summary>A square button showing only an icon (back, settings, pause).</summary>
        public static UButton IconButton(string name, RectTransform parent, string icon, Action onClick, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var img = Img(name, parent, "Slice_button", anchor, pos, size, raycast: true);
            var b = img.gameObject.AddComponent<UButton>();
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState { pressedSprite = LoadSprite("Slice_button-pressed"), disabledSprite = img.sprite };
            b.onClick.AddListener(() => { GameAudio.Play(icon == "Icon_back" || icon == "Icon_close" ? "ui_back" : "ui_click", ui: true); onClick?.Invoke(); });
            Img("Icon", img.rectTransform, icon, new Vector2(0.5f, 0.5f), Vector2.zero, size * 0.72f);
            return b;
        }

        /// <summary>Greys a button out (disabled state for kits without disabled art).</summary>
        public static void SetEnabled(UButton b, bool on)
        {
            b.interactable = on;
            var g = b.GetComponent<UImage>();
            g.color = on ? Color.white : new Color(0.55f, 0.55f, 0.58f, 0.85f);
            foreach (var t in b.GetComponentsInChildren<Text>()) t.color = on ? TextColour : Muted;
        }
    }
}
