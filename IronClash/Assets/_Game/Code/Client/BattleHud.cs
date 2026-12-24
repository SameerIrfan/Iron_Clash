using IronClash.Core.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client
{
    /// <summary>
    /// Battle HUD built from the owner's broadcast art pack (ArtSource/OwnerArtPacks/Iron-Clash-Broadcast-Art-Pack, imported by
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
            /// <summary>The robot's mastery badge on the portrait's outer lower corner (none for a Rookie).</summary>
            public Image Mastery;
            public Text Name;
            /// <summary>With a rival: their name, and their robot's under it smaller, each in its own half of the name field.</summary>
            public Text Driver, Robot;
            public RectTransform Fill;
            public float FillWidth;
            public float Shown = 1f;
            public bool Right;
            public Image Burning, Stunned, Slowed;
            /// <summary>One gauge per shield add-on: its picture and the shield's health, at the start of the status row.</summary>
            public Image[] Shield, ShieldIcon, ShieldFill;
            public string[] ShieldId;
            public bool[] ShieldWasBroken;
            public float[] ShieldBrokeAt;
            public float RowX, RowY;
            /// <summary>One badge per area (weapon, drive, power, armour), shown once it is damaged: amber, then blinking red when failing.</summary>
            public Image[] Area;
            public Text[] AreaText;
            public Image[] AreaStrip;
            public float[] AreaWidth;
            public float BadgeX, BadgeY;
            public int Shown4;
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
            gameObject.AddComponent<UI.RedrawOnRescale>();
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
            _round.horizontalOverflow = HorizontalWrapMode.Overflow; // one line: a longer label shrinks instead (FitRound)
            _round.resizeTextForBestFit = false; // FitRound picks the size (best fit would ignore it on an unwrapped line)
            FitRound();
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
            // The mastery badge pinned over the socket's outer lower corner, like a rank pin on a photo
            const float pin = 44f;
            float px = (right ? l.socket[0] + l.socket[2] - 14f : l.socket[0] + 14f) * FrameScale - pin / 2f;
            float py = -(l.socket[1] + l.socket[3] - 18f) * FrameScale + pin / 2f;
            s.Mastery = MakeImage("Mastery", null, root, new Vector2(0f, 1f), new Vector2(px, py), new Vector2(pin, pin));
            s.Mastery.preserveAspect = true;
            s.Mastery.enabled = false;

            // Health: the lime fill, clipped to the exact shape of the frame's health field.
            var well = Place(MakeImage("HealthField", Dir + "HealthMask_" + colour, root, Vector2.zero, Vector2.zero, Vector2.zero), l.health);
            well.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var fill = MakeImage("HealthFill", Dir + "HealthFill_" + colour, well.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(fill.rectTransform);
            s.Fill = fill.rectTransform;
            s.FillWidth = l.health[2] * FrameScale;

            var align = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            s.Name = MakeText("Name", root, l.name, 30, align);
            // A rival and their robot: two labels, one over the other, each in its own half of the name field
            // The dark field measured in the frame art runs 70 px down from 3 px under the layout's top (layout.json's box
            // is 85 tall and reaches onto the bevel): the rival's name in its upper part, the robot's in the lower, with room
            // between them for descenders (the j of Ironjaw)
            int top = l.name[1] + 3;
            // The rival's box reaches down to where the robot's begins, so a descender (the q of Torque) stays in it; it reaches
            // up onto the bevel by as much, where no ink goes, so the name sits where it did (the size is set by width alone)
            s.Driver = MakeText("Driver", root, new[] { l.name[0], top - 7, l.name[2], 47 }, 23, align);
            s.Robot = MakeText("Robot", root, new[] { l.name[0], top + 40, l.name[2], 29 }, 16, align);
            // The field's lower corner carries a bolt: the robot's name stops short of it
            var rr = s.Robot.rectTransform;
            rr.sizeDelta -= new Vector2(14f, 0f);
            if (!right) rr.anchoredPosition += new Vector2(14f, 0f);
            s.Robot.color = new Color(0.8f, 0.82f, 0.86f);
            s.Driver.enabled = s.Robot.enabled = false;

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
            s.RowX = right ? (l.name[0] + l.name[2]) * FrameScale : l.name[0] * FrameScale;
            s.RowY = y;

            // Shield gauges: the kit's metal tab with the add-on's picture and a bar for what the shield can still soak
            s.Shield = new Image[2]; s.ShieldIcon = new Image[2]; s.ShieldFill = new Image[2];
            s.ShieldId = new string[2]; s.ShieldWasBroken = new bool[2]; s.ShieldBrokeAt = new float[2];
            for (int i = 0; i < 2; i++)
            {
                var plate = MakeImage("Shield" + i, "UI/Slice_tab", root, new Vector2(0f, 1f), Vector2.zero, new Vector2(ShieldW, icon));
                plate.type = Image.Type.Sliced;
                plate.pixelsPerUnitMultiplier = 2.4f;
                var ic = MakeImage("Icon", null, plate.rectTransform, new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(icon - 4f, icon - 4f));
                ic.preserveAspect = true;
                var track = MakeImage("Track", null, plate.rectTransform, new Vector2(0f, 0.5f), new Vector2(icon + 2f, 0f), new Vector2(ShieldW - icon - 12f, 12f));
                track.color = new Color(0f, 0f, 0f, 0.6f);
                var bar = MakeImage("Fill", null, track.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(ShieldW - icon - 12f, 12f));
                bar.color = ShieldColour;
                plate.gameObject.SetActive(false);
                s.Shield[i] = plate; s.ShieldIcon[i] = ic; s.ShieldFill[i] = bar;
            }

            // Area badges on a second row: the menu kit's metal tab plate with the part's icon, its name in the
            // warning colour and a warning strip along the foot. Only damaged areas show, packed side by side.
            s.BadgeX = right ? (l.name[0] + l.name[2]) * FrameScale : l.name[0] * FrameScale;
            s.BadgeY = y - icon - 8f;
            s.Area = new Image[4];
            s.AreaText = new Text[4];
            s.AreaStrip = new Image[4];
            s.AreaWidth = new float[4];
            s.Shown4 = -1;
            string[] keys = { "weapon", "drive", "power", "armour" };
            string[] icons = { "Icon_weapon-mechanism", "Icon_drive", "Icon_power-pack", "Icon_armour-plating" };
            for (int i = 0; i < 4; i++)
            {
                var img = MakeImage("Area_" + keys[i], "UI/Slice_tab", root, new Vector2(0f, 1f), Vector2.zero, new Vector2(100f, BadgeH));
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2.4f; // the plate's corners at badge scale
                var ic = MakeImage("Icon", "UI/" + icons[i], img.rectTransform, new Vector2(0f, 0.5f), new Vector2(5f, 1f), new Vector2(BadgeH - 6f, BadgeH - 6f));
                ic.preserveAspect = true;
                var strip = MakeImage("Strip", null, img.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), Vector2.zero);
                var sr = strip.rectTransform;
                sr.anchorMin = new Vector2(0f, 0f);
                sr.anchorMax = new Vector2(1f, 0f);
                sr.offsetMin = new Vector2(8f, 4f);
                sr.offsetMax = new Vector2(-8f, 7f);
                var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
                var rt = (RectTransform)go.transform;
                rt.SetParent(img.rectTransform, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(BadgeH, 2f);
                rt.offsetMax = new Vector2(-10f, 0f);
                var t = go.GetComponent<Text>();
                t.font = _font != null ? _font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                t.fontSize = 19;
                t.alignment = TextAnchor.MiddleLeft;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.raycastTarget = false;
                t.text = UI.L.T("battle.area." + keys[i]);
                var sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.8f);
                sh.effectDistance = new Vector2(1.5f, -1.5f);
                s.AreaWidth[i] = BadgeH + Mathf.Ceil(t.preferredWidth) + 12f;
                img.rectTransform.sizeDelta = new Vector2(s.AreaWidth[i], BadgeH);
                img.gameObject.SetActive(false);
                s.Area[i] = img;
                s.AreaText[i] = t;
                s.AreaStrip[i] = strip;
            }
            return s;
        }

        const float BadgeH = 42f, BadgeGap = 6f, ShieldW = 112f, StatusIcon = 46f;
        static readonly Color ShieldColour = new Color(0.36f, 0.82f, 1f);

        /// <summary>The status row, from the name field's edge away from the portrait: shield gauges, then the effects on now.</summary>
        static void PackRow(Side s)
        {
            float x = 0f;
            void Place(Graphic g, float w)
            {
                if (!g.gameObject.activeSelf || !g.enabled) return;
                g.rectTransform.anchoredPosition = new Vector2(s.Right ? s.RowX - x - w : s.RowX + x, s.RowY);
                x += w + 6f;
            }
            for (int i = 0; i < 2; i++) Place(s.Shield[i], ShieldW);
            Place(s.Burning, StatusIcon);
            Place(s.Stunned, StatusIcon);
            Place(s.Slowed, StatusIcon);
        }

        /// <summary>Each shield's gauge: full blue, draining as it soaks hits, a red flash when it breaks, then greyed out.</summary>
        void SetShields(Side s, bool live, RobotSim r)
        {
            for (int i = 0; i < 2; i++)
            {
                var sh = live && r.Shields != null && i < r.Shields.Length ? r.Shields[i] : null;
                s.Shield[i].gameObject.SetActive(sh != null);
                if (sh == null) { s.ShieldId[i] = null; continue; }
                if (s.ShieldId[i] != sh.Def.Id)
                {
                    s.ShieldId[i] = sh.Def.Id;
                    s.ShieldIcon[i].sprite = Resources.Load<Sprite>("UI/AddOn_" + sh.Def.Name.Replace(" ", "").ToLowerInvariant());
                    s.ShieldWasBroken[i] = sh.Broken;
                    s.ShieldBrokeAt[i] = -99f;
                }
                if (sh.Broken && !s.ShieldWasBroken[i]) s.ShieldBrokeAt[i] = Time.unscaledTime;
                s.ShieldWasBroken[i] = sh.Broken;
                float share = sh.MaxHealth > 0f ? Mathf.Clamp01(sh.Health / sh.MaxHealth) : 0f;
                var fill = s.ShieldFill[i].rectTransform;
                fill.sizeDelta = new Vector2((ShieldW - StatusIcon - 12f) * share, fill.sizeDelta.y);
                s.ShieldFill[i].color = share < 0.3f ? new Color(1f, 0.74f, 0.2f) : ShieldColour;
                float since = Time.unscaledTime - s.ShieldBrokeAt[i];
                bool flashing = since < 1.2f;
                s.Shield[i].color = flashing ? Color.Lerp(new Color(1f, 0.3f, 0.25f), Color.white, since / 1.2f) : sh.Broken ? new Color(0.6f, 0.6f, 0.62f, 0.75f) : Color.white;
                s.ShieldIcon[i].color = sh.Broken && !flashing ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            }
        }

        /// <summary>
        /// Lays the shown badges two to a row from the name field's edge, growing away from the portrait, in columns as wide
        /// as the widest badge: a full set stays clear of the call-out banners in the middle of the screen.
        /// </summary>
        static void PackBadges(Side s, int mask)
        {
            if (mask == s.Shown4) return;
            s.Shown4 = mask;
            float col = Mathf.Max(Mathf.Max(s.AreaWidth[0], s.AreaWidth[1]), Mathf.Max(s.AreaWidth[2], s.AreaWidth[3]));
            int n = 0;
            for (int i = 0; i < 4; i++)
            {
                bool on = (mask & (1 << i)) != 0;
                s.Area[i].gameObject.SetActive(on);
                if (!on) continue;
                float x = (n % 2) * (col + BadgeGap), y = s.BadgeY - (n / 2) * (BadgeH + BadgeGap);
                var rt = s.Area[i].rectTransform;
                rt.sizeDelta = new Vector2(col, BadgeH);
                rt.anchoredPosition = new Vector2(s.Right ? s.BadgeX - x - col : s.BadgeX + x, y);
                n++;
            }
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
        /// <summary>A rival's name, when given, is shown over the robot's, which goes smaller in the lower half of the field.</summary>
        /// <summary>Each side's mastery rank shows as a badge on its portrait (none for a Rookie).</summary>
        public void SetRobots(string leftName, string leftColour, string rightName, string rightColour, string rightDriver = null, int leftRank = 0, int rightRank = 0)
        {
            Apply(_left, leftName, leftColour, null);
            Apply(_right, rightName, rightColour, rightDriver);
            SetBadge(_left, leftRank);
            SetBadge(_right, rightRank);
        }

        static void SetBadge(Side s, int rank)
        {
            s.Mastery.sprite = IronClash.Client.UI.Screens.MasteryUi.BadgeSprite(rank);
            s.Mastery.enabled = s.Mastery.sprite != null;
        }

        void Apply(Side s, string robot, string colour, string driver)
        {
            s.Name.text = robot;
            s.Name.enabled = driver == null;
            s.Driver.text = driver ?? "";
            s.Robot.text = robot;
            s.Driver.enabled = s.Robot.enabled = driver != null;
            // The pack's portrait in the corner's colour, otherwise our own render.
            var sprite = Resources.Load<Sprite>($"{Dir}Portrait_{robot.Replace(" ", "").ToLowerInvariant()}_{colour}");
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
            SetShields(s, live, r);
            PackRow(s);
            if (r.Wear == null) { PackBadges(s, 0); return; }
            int mask = 0;
            for (int i = 0; i < 4; i++)
            {
                int level = live ? Malfunctions.Level(r.Wear[i]) : 0;
                if (level == 0) continue;
                mask |= 1 << i;
                // A flash of white while the area is acting up right now (stall, power cut, weapon cut-out)
                bool acting = (i == 0 && r.WeaponCutTimer > 0f) || (i == 1 && r.StallTimer > 0f) || (i == 2 && r.PowerCutTimer > 0f);
                var c = acting ? Color.white : level == 2 ? new Color(1f, 0.32f, 0.25f) : UI.UiKit.Hazard;
                if (level == 2 && !acting) c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f));
                s.AreaStrip[i].color = c;
                s.AreaText[i].color = new Color(c.r, c.g, c.b, 1f);
                s.Area[i].color = acting ? new Color(1f, 0.85f, 0.85f) : Color.white;
            }
            PackBadges(s, mask);
        }

        /// <summary>Red for the last seconds.</summary>
        public void SetTime(float secondsLeft, bool late = false)
        {
            int t = Mathf.Max(0, Mathf.CeilToInt(secondsLeft));
            _timer.color = late ? new Color(1f, 0.3f, 0.22f) : new Color(0.97f, 0.97f, 0.98f);
            _timer.text = $"{t / 60:00}:{t % 60:00}";
        }

        public void SetRound(int round) { _round.text = UI.L.T("battle.round", round); FitRound(); }

        /// <summary>Any text in the round label's place (a rumble shows how many robots are left).</summary>
        public void SetLabel(string text) { _round.text = text; FitRound(); }

        /// <summary>The round label stays on one line inside its frame: a long one ("6 RING-OUTS") is set a little smaller.</summary>
        void FitRound()
        {
            float room = _round.rectTransform.rect.width - 6f;
            for (int size = 22; size >= 14; size--)
            {
                _round.fontSize = size;
                if (_round.preferredWidth <= room) break;
            }
        }
    }
}
