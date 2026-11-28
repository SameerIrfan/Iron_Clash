using IronClash.Core.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client
{
    /// <summary>
    /// Battle HUD built from the owner's broadcast art pack (Iron-Clash-Broadcast-Art-Pack, imported by
    /// ArtSource/tools/import_broadcast_pack.py into Resources/HUD/Pack). The frames carry no baked text: names,
    /// health, time and round are live. Positions inside each frame come from the measured layout.json, so the
    /// text and health sit exactly in the frame's dark fields. Left = player (red corner), right = opponent (blue).
    /// Layout is in 1920 x 1080 reference pixels, as in the pack's concept; on narrower screens the canvas
    /// scales by width so the three frames never overlap.
    /// </summary>
    public sealed class BattleHud : MonoBehaviour
    {
        const float RefW = 1920f, RefH = 1080f;
        const float FrameScale = 0.58f;            // pack frames are drawn at 58% of their PNG size, as in the concept
        const float Margin = 14f, Top = 10f;       // frame offset from the screen corners
        const string Dir = "HUD/Pack/";

        [System.Serializable] sealed class FrameLayout { public int[] size, socket, name, health; }
        [System.Serializable] sealed class TimerLayout { public int[] size, timer, round; }
        [System.Serializable] sealed class Layout { public FrameLayout red, blue; public TimerLayout timer; }

        sealed class Side
        {
            public Image Portrait;
            public Text Name;
            public RectTransform Fill;
            public float FillWidth;
            public float Shown = 1f;
            public bool Right;
            public Image Burning, Stunned, Slowed;
        }

        Side _left, _right;
        Text _timer, _round;
        Canvas _canvas;
        Font _font;
        Layout _layout;

        public static BattleHud Create(Transform parent)
        {
            var go = new GameObject("BattleHud");
            go.transform.SetParent(parent, false);
            var hud = go.AddComponent<BattleHud>();
            hud.Build();
            hud.Show(false);
            return hud;
        }

        public void Show(bool on)
        {
            if (_canvas != null) _canvas.enabled = on;
        }

        void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // wider phones: more room between frames
            _font = Resources.Load<Font>("Fonts/Roboto-Bold");
            var json = Resources.Load<TextAsset>(Dir + "layout");
            _layout = JsonUtility.FromJson<Layout>(json.text);

            _left = BuildSide(false, _layout.red);
            _right = BuildSide(true, _layout.blue);

            var t = _layout.timer;
            var frame = MakeImage("TimerFrame", Dir + "TimerFrame", (RectTransform)transform, new Vector2(0.5f, 1f),
                new Vector2(0f, -Top + 6f), Size(t.size));
            _timer = MakeText("Time", frame.rectTransform, t.timer, 50, TextAnchor.MiddleCenter);
            _round = MakeText("Round", frame.rectTransform, t.round, 22, TextAnchor.MiddleCenter);
            _round.text = UI.L.T("battle.round", 1);
        }

        static Vector2 Size(int[] wh) => new Vector2(wh[0], wh[1]) * FrameScale;

        Side BuildSide(bool right, FrameLayout l)
        {
            var s = new Side { Right = right };
            string colour = right ? "blue" : "red";
            var anchor = right ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            var root = new GameObject("Player_" + colour, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(transform, false);
            root.anchorMin = root.anchorMax = root.pivot = anchor;
            root.anchoredPosition = new Vector2(right ? -Margin : Margin, -Top);
            root.sizeDelta = Size(l.size);

            // Behind the frame: dark backdrop in the octagon socket, clipping the portrait to it.
            var socket = Place(MakeImage("Socket", Dir + "Socket_" + colour, root, Vector2.zero, Vector2.zero, Vector2.zero), l.socket);
            socket.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            s.Portrait = MakeImage("Portrait", null, socket.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            s.Portrait.preserveAspect = true;
            var pr = s.Portrait.rectTransform;
            pr.anchorMin = Vector2.zero;
            pr.anchorMax = Vector2.one;
            pr.offsetMin = pr.offsetMax = Vector2.zero;

            var frame = MakeImage("Frame", Dir + "Frame_" + colour, root, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(frame.rectTransform);

            // Health: the lime fill, clipped to the exact shape of the frame's health field.
            var well = Place(MakeImage("HealthField", Dir + "HealthMask_" + colour, root, Vector2.zero, Vector2.zero, Vector2.zero), l.health);
            well.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var fill = MakeImage("HealthFill", Dir + "HealthFill_" + colour, well.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(fill.rectTransform);
            s.Fill = fill.rectTransform;
            s.FillWidth = l.health[2] * FrameScale;

            s.Name = MakeText("Name", root, l.name, 30, right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);

            // Status icons (expansion pack, 256 px) in a row under the name field, growing away from the portrait
            const float icon = 46f;
            float x0 = right ? (l.name[0] + l.name[2]) * FrameScale - icon : l.name[0] * FrameScale;
            float y = -l.size[1] * FrameScale + 6f;
            Image Status(string kind, int slot)
            {
                var img = MakeImage("Status_" + kind, Dir + "Status_" + kind, root, new Vector2(0f, 1f),
                    new Vector2(x0 + (right ? -slot : slot) * (icon + 6f), y), new Vector2(icon, icon));
                img.enabled = false;
                return img;
            }
            s.Burning = Status("burning", 0);
            s.Stunned = Status("stunned", 1);
            s.Slowed = Status("slowed", 2);
            return s;
        }

        /// <summary>Positions an element over a pixel rectangle [x, y, w, h] of its frame PNG (origin top-left).</summary>
        static Image Place(Image img, int[] r)
        {
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(r[0], -r[1]) * FrameScale;
            rt.sizeDelta = new Vector2(r[2], r[3]) * FrameScale;
            return img;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        Image MakeImage(string name, string sprite, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            if (sprite != null) img.sprite = Resources.Load<Sprite>(sprite);
            return img;
        }

        Text MakeText(string name, RectTransform frame, int[] rect, int fontSize, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(frame, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            // Keep names clear of the field's bevel
            float pad = align == TextAnchor.MiddleCenter ? 0f : 14f;
            rt.anchoredPosition = new Vector2(rect[0] * FrameScale + pad, -rect[1] * FrameScale);
            rt.sizeDelta = new Vector2(rect[2] * FrameScale - 2f * pad, rect[3] * FrameScale);
            var t = go.GetComponent<Text>();
            t.font = _font != null ? _font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = new Color(0.97f, 0.97f, 0.98f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true; // long names shrink to fit the field
            t.resizeTextMinSize = 14;
            t.resizeTextMaxSize = fontSize;
            t.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        /// <summary>Sets the robots shown on each side. Colour is the corner: "red" or "blue".</summary>
        public void SetRobots(string leftName, string leftColour, string rightName, string rightColour)
        {
            Apply(_left, leftName, leftColour);
            Apply(_right, rightName, rightColour);
        }

        void Apply(Side s, string robot, string colour)
        {
            s.Name.text = robot;
            // The pack's portrait in the corner's colour, otherwise our own render.
            var sprite = Resources.Load<Sprite>($"{Dir}Portrait_{robot.Replace(" ", "").ToLowerInvariant()}_{colour}");
            if (sprite == null) sprite = Resources.Load<Sprite>($"{Dir}Render_{robot}_{colour}");
            s.Portrait.sprite = sprite;
            s.Portrait.enabled = sprite != null;
            s.Shown = 1f;
            SetFill(s, 1f);
        }

        public void SetHealth(float left, float right, float dt)
        {
            Ease(_left, left, dt);
            Ease(_right, right, dt);
        }

        void Ease(Side s, float target, float dt)
        {
            // Drain smoothly, so a big hit reads as a fast slide rather than a jump
            s.Shown = Mathf.MoveTowards(s.Shown, Mathf.Clamp01(target), Mathf.Max(0.6f, Mathf.Abs(s.Shown - target) * 4f) * dt);
            SetFill(s, s.Shown);
        }

        static void SetFill(Side s, float fraction)
        {
            // Slide the fill out of its field toward the frame's portrait end; the mask keeps the field's shape.
            float travel = s.FillWidth * (1f - fraction);
            s.Fill.offsetMin = new Vector2(s.Right ? travel : -travel, 0f);
            s.Fill.offsetMax = new Vector2(s.Right ? travel : -travel, 0f);
        }

        /// <summary>Shows Burning / Stunned / Slowed icons under a player's frame while those effects last.</summary>
        public void SetStatus(bool right, bool live, RobotSim r)
        {
            var s = right ? _right : _left;
            s.Burning.enabled = live && r.BurnTimer > 0f;
            s.Stunned.enabled = live && r.StunTimer > 0f;
            s.Slowed.enabled = live && r.SlowTimer > 0f;
        }

        public void SetTime(float secondsLeft)
        {
            int t = Mathf.Max(0, Mathf.CeilToInt(secondsLeft));
            _timer.text = $"{t / 60:00}:{t % 60:00}";
        }

        public void SetRound(int round) => _round.text = UI.L.T("battle.round", round);
    }
}
