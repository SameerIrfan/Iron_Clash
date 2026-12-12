using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// Move the buttons (Ideas.md): the fight's touch buttons drawn where they sit, to be dragged where the thumbs rest.
    /// Each place is saved as it is dropped (GameSettings.ButtonAt); Reset puts them back. The joystick's side of the screen
    /// is shaded: the buttons stay out of it, so a thumb landing there always brings up the joystick.
    /// </summary>
    public sealed class ControlLayoutScreen : UiScreen
    {
        public override bool TopBar => false;
        public override string Background => "Bg_title";

        static readonly string[] Sprites = { "HUD/Pack/Control_attack", "HUD/Pack/Control_secondary", "HUD/Pack/Control_boost" };
        static readonly string[] Names = { "controls.attack", "controls.addon", "controls.boost" };

        readonly Image[] _buttons = new Image[PlayerInput.ButtonCount];
        readonly Text[] _names = new Text[PlayerInput.ButtonCount];
        RectTransform _stickZone;
        Image _stick;
        int _screenW, _screenH;
        bool _left;
        float _scale;

        /// <summary>Has the player moved any button?</summary>
        public static bool Moved
        {
            get
            {
                for (int b = 0; b < PlayerInput.ButtonCount; b++) if (GameSettings.ButtonAt(b).HasValue) return true;
                return false;
            }
        }

        public override void Build()
        {
            var dim = UiKit.Img("Dim", Root, null, Centre, Vector2.zero, Vector2.zero);
            UiKit.Stretch(dim.rectTransform, -400f); // past the safe area to the screen's edges
            dim.color = new Color(0.02f, 0.03f, 0.05f, 0.72f);

            // The joystick's side
            _stickZone = UiKit.Rect("StickZone", Root, Centre, Vector2.zero, Vector2.zero);
            var zone = _stickZone.gameObject.AddComponent<Image>();
            zone.color = new Color(0.35f, 0.8f, 1f, 0.08f);
            zone.raycastTarget = false;
            var zoneName = UiKit.Label("ZoneName", _stickZone, "controls.stick_zone", 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(700f, 120f));
            zoneName.color = new Color(0.55f, 0.85f, 1f);
            _stick = UiKit.Img("Stick", Root, null, Centre, Vector2.zero, Vector2.zero);
            _stick.sprite = Resources.Load<Sprite>("HUD/Pack/Control_joystick-base");
            _stick.color = new Color(1f, 1f, 1f, 0.5f);

            for (int b = 0; b < PlayerInput.ButtonCount; b++)
            {
                int button = b;
                var img = UiKit.Img("Button" + b, Root, null, Centre, Vector2.zero, Vector2.zero, raycast: true);
                img.sprite = Resources.Load<Sprite>(Sprites[b]);
                img.preserveAspect = true;
                var drag = img.gameObject.AddComponent<Draggable>();
                drag.Moved = pos => Drop(button, pos, false);
                drag.Dropped = pos => Drop(button, pos, true);
                _buttons[b] = img;
                _names[b] = UiKit.Label("Name" + b, Root, Names[b], 26, TextAnchor.MiddleCenter, Centre, Vector2.zero, new Vector2(240f, 40f));
                _names[b].fontStyle = FontStyle.Bold;
                _names[b].gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);
            }

            var title = UiKit.Label("Title", Root, "controls.move_title", 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1200f, 64f));
            title.fontStyle = FontStyle.Bold;
            title.color = UiKit.Hazard;
            var hint = UiKit.Label("Hint", Root, "controls.move_hint", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1300f, 44f));
            hint.color = UiKit.TextColour;
            UiKit.MakeButton("Reset", Root, "controls.reset", Reset, new Vector2(0.5f, 1f), new Vector2(-170f, -170f), new Vector2(300f, 80f));
            UiKit.MakeButton("Done", Root, "controls.done", () => Router.Back(), new Vector2(0.5f, 1f), new Vector2(170f, -170f), new Vector2(300f, 80f), primary: true);
            Layout();
        }

        void Reset()
        {
            for (int b = 0; b < PlayerInput.ButtonCount; b++) GameSettings.SetButtonAt(b, null);
            Layout();
        }

        /// <summary>A button dragged to <paramref name="screen"/> (screen pixels, y up): it follows the thumb, kept where
        /// the fight would put it, and its place is saved when it is let go.</summary>
        void Drop(int button, Vector2 screen, bool save)
        {
            var spot = PlayerInput.SpotAt(new Vector2(screen.x, Screen.height - screen.y));
            // Round trip through the fight's own placing, so what shows here is exactly where it will be
            var gui = PlayerInput.ToGui(spot, PlayerInput.Radii[button] * PlayerInput.Scale);
            spot = PlayerInput.SpotAt(gui);
            if (save) GameSettings.SetButtonAt(button, spot);
            Place(button, gui);
        }

        public override void Tick()
        {
            // The screen turned, or the control size or hand changed underneath
            if (Screen.width != _screenW || Screen.height != _screenH || GameSettings.LeftHanded != _left || !Mathf.Approximately(PlayerInput.Scale, _scale)) Layout();
        }

        void Layout()
        {
            _screenW = Screen.width;
            _screenH = Screen.height;
            _left = GameSettings.LeftHanded;
            _scale = PlayerInput.Scale;
            for (int b = 0; b < PlayerInput.ButtonCount; b++) Place(b, PlayerInput.CentreOf(b));
            // The joystick's side, and the joystick where it shows at rest
            float units = 1f / Mathf.Max(0.0001f, Root.lossyScale.x);
            float w = Screen.width * PlayerInput.StickShare;
            var corner = Local(new Vector2(_left ? Screen.width - w : 0f, 0f));
            var far = Local(new Vector2(_left ? Screen.width : w, Screen.height));
            _stickZone.anchorMin = _stickZone.anchorMax = Root.pivot;
            _stickZone.pivot = Vector2.zero;
            _stickZone.anchoredPosition = new Vector2(Mathf.Min(corner.x, far.x), corner.y);
            _stickZone.sizeDelta = new Vector2(Mathf.Abs(far.x - corner.x), far.y - corner.y);
            float stickPx = 130f * PlayerInput.Scale;
            var stickAt = new Vector2(_left ? Screen.width - 260f * PlayerInput.Scale : 260f * PlayerInput.Scale, 260f * PlayerInput.Scale);
            Set(_stick.rectTransform, Local(stickAt), stickPx * 2f * units);
        }

        /// <summary>Puts a button's picture and name at a centre in GUI pixels (y down).</summary>
        void Place(int b, Vector2 gui)
        {
            float units = 1f / Mathf.Max(0.0001f, Root.lossyScale.x);
            float size = PlayerInput.Radii[b] * PlayerInput.Scale * 2f * 1.1f * units;
            var at = Local(new Vector2(gui.x, Screen.height - gui.y));
            Set(_buttons[b].rectTransform, at, size);
            var name = _names[b].rectTransform;
            name.anchorMin = name.anchorMax = Root.pivot;
            name.pivot = new Vector2(0.5f, 0.5f);
            name.anchoredPosition = at + new Vector2(0f, size * 0.5f + 22f); // above: the bottom edge would cut it off
        }

        void Set(RectTransform rt, Vector2 local, float size)
        {
            rt.anchorMin = rt.anchorMax = Root.pivot;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = local;
            rt.sizeDelta = new Vector2(size, size);
        }

        /// <summary>A screen point (pixels, y up) in the screen's own units, from its pivot.</summary>
        Vector2 Local(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out var local);
            return local;
        }

        /// <summary>Reports where a dragged picture is (screen pixels) as it moves and when it is let go.</summary>
        sealed class Draggable : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public System.Action<Vector2> Moved, Dropped;
            Vector2 _grab;

            public void OnBeginDrag(PointerEventData e)
            {
                // Held where it was picked up, not by its centre
                var centre = RectTransformUtility.WorldToScreenPoint(null, transform.position);
                _grab = centre - e.position;
                transform.localScale = Vector3.one * 1.08f;
            }

            public void OnDrag(PointerEventData e) => Moved?.Invoke(e.position + _grab);

            public void OnEndDrag(PointerEventData e)
            {
                transform.localScale = Vector3.one;
                Dropped?.Invoke(e.position + _grab);
            }
        }
    }
}
