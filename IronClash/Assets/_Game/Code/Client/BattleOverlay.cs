using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client
{
    /// <summary>
    /// Battle graphics from the owner's expansion pack (imported by ArtSource/tools/import_expansion_pack.py):
    /// countdown and word banners, the HAZARD! warning, the energy bar, the Final Blow track and needle,
    /// and the touch controls. Banners and bars use a 1920 x 1080 reference canvas; the touch controls use a
    /// pixel canvas so they sit exactly on PlayerInput's touch zones.
    /// </summary>
    public sealed class BattleOverlay : MonoBehaviour
    {
        const string Dir = "HUD/Pack/";
        /// <summary>Banner moment between the end of the fight and the results panel; a Final Blow plays out first.</summary>
        float ResultDelay => _session.Finisher != null ? _session.Finisher.Seconds : _session.RoundOnly ? 2.4f : 1.5f;
        Finisher _announced;
        Text _connection;

        PracticeSession _session;
        Canvas _canvas, _controls, _dangerCanvas, _cinemaCanvas;
        // The Final Blow's film look: black bars sliding in top and bottom, darker edges, and a flash on the big hits
        Image _barTop, _barBottom, _vignette, _flash;
        RectTransform _root, _controlsRoot;

        Image _banner;
        float _bannerAge;
        string _bannerName;

        Image _hazard;
        RectTransform _energy;
        Image _energyFill;
        RectTransform _finalBlow, _needle;
        Image _tapPrompt;
        Text _keyHint;
        /// <summary>The knockout replay's tag along the foot of the screen (where the controls were), and how to skip it.</summary>
        GameObject _replayTag;
        Image _replayDot;
        Image _attack, _secondary, _boost, _stickBase, _stickKnob, _danger;
        Image _attackWait, _secondaryWait, _boostWait;

        MatchState _boundTo;
        MatchPhase _lastPhase;
        float _endedFor;

        Text _callout;
        float _calloutAge = 99f, _calloutCooldown;
        // The call-out is a little banner: paint burst, bolted plate, then the lettering
        RectTransform _calloutGroup, _calloutPlate, _calloutSplash;
        /// <summary>A call-out is on screen, and where (screen pixels): name tags under it stand aside (NameTags).</summary>
        public static bool CalloutOn;
        public static Rect CalloutArea;
        Image _plateImage, _splashImage, _calloutIcon;
        bool _calloutMajor;
        float _calloutTilt;

        /// <summary>The results may come up: the banner moment is over and the winner has struck its pose.</summary>
        public bool ResultsReady => _session.State != null && _session.State.IsOver && _endedFor >= ResultDelay && !_session.Celebrating();

        public static BattleOverlay Create(Transform parent, PracticeSession session)
        {
            var go = new GameObject("BattleOverlay");
            go.transform.SetParent(parent, false);
            var o = go.AddComponent<BattleOverlay>();
            o._session = session;
            o.Build();
            return o;
        }

        void Build()
        {
            _canvas = MakeCanvas("Banners", 11, true, out _root);
            _controls = MakeCanvas("TouchControls", 9, false, out _controlsRoot);

            // Behind everything: the red edge of the screen when the robot is nearly done for
            _dangerCanvas = MakeCanvas("Danger", 8, false, out var dangerRoot); // under the HUD and the controls
            _danger = Img("Danger", null, dangerRoot, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UI.UiKit.Stretch(_danger.rectTransform);
            _danger.sprite = EdgeGlow();
            _danger.enabled = false;

            // Under the HUD and the banners: the Final Blow plays out behind the timing bar and the health bars
            _cinemaCanvas = MakeCanvas("Cinema", 9, false, out var cinemaRoot);
            _vignette = Img("Vignette", null, cinemaRoot, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UI.UiKit.Stretch(_vignette.rectTransform);
            _vignette.sprite = EdgeGlow();
            _barTop = Img("BarTop", null, cinemaRoot, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            _barBottom = Img("BarBottom", null, cinemaRoot, new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            _barTop.color = _barBottom.color = Color.black;
            _flash = Img("Flash", null, cinemaRoot, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UI.UiKit.Stretch(_flash.rectTransform);
            _cinemaCanvas.enabled = false;

            _banner = Img("Banner", null, _root, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1024f, 384f) * 0.75f);
            _banner.preserveAspect = true;
            _hazard = Img("Hazard", "Banner_hazard", _root, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1024f, 384f) * 0.42f);

            // Energy: frame 576 x 60 with the fill anchored 13 px in (bar-layout.json), drawn at half size.
            var frame = Img("EnergyFrame", "EnergyFrame", _root, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(576f, 60f) * 0.5f);
            _energy = frame.rectTransform;
            _energyFill = Img("EnergyFill", "EnergyFill", _energy, new Vector2(0f, 1f), new Vector2(13f, -13f) * 0.5f, new Vector2(550f, 34f) * 0.5f);
            _energyFill.type = Image.Type.Filled;
            _energyFill.fillMethod = Image.FillMethod.Horizontal;
            _energyFill.fillOrigin = (int)Image.OriginHorizontal.Left;

            // Final Blow: track 768 x 80, needle travels between x 20 and 748 at y 40 (bar-layout.json).
            const float fb = 1.3f;
            var track = Img("FinalBlowTrack", "FinalBlowTrack", _root, new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(768f, 80f) * fb);
            _finalBlow = track.rectTransform;
            _needle = Img("Needle", "FinalBlowNeedle", _finalBlow, new Vector2(0f, 1f), Vector2.zero, new Vector2(38f, 100f) * fb).rectTransform;
            _needle.pivot = new Vector2(0.5f, 0.5f);
            _tapPrompt = Img("TapPrompt", "Control_final-blow", _root, new Vector2(0.5f, 0.5f), new Vector2(0f, -330f), new Vector2(150f, 150f));
            // The replay: a REPLAY plate with a blinking red light where the controls were, and the way out under it
            var holder = UI.UiKit.Rect("Replay", _root, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(600f, 120f));
            _replayTag = holder.gameObject;
            var tag = UI.UiKit.Img("ReplayTag", holder, "Slice_tab", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(300f, 76f));
            _replayDot = UI.UiKit.Img("Dot", tag.rectTransform, "Icon_notification-dot", new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(30f, 30f));
            _replayDot.preserveAspect = true;
            var word = UI.UiKit.Label("Word", tag.rectTransform, "battle.replay", 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(220f, 60f));
            word.fontStyle = FontStyle.Bold;
            var skip = UI.UiKit.Label("Skip", holder, "battle.replay_skip", 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(600f, 34f));
            skip.color = UI.UiKit.Muted;
            UI.UiKit.Outline(skip, 2f);
            _replayTag.SetActive(false);
            // Keyboard players get the key instead of the tap button
            _keyHint = UI.UiKit.Label("KeyHint", _root, "battle.finalblow.hint.keyboard", 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -300f), new Vector2(1200f, 60f));
            _keyHint.fontStyle = FontStyle.Bold;
            _keyHint.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2.5f, -2.5f);
            _keyHint.enabled = false;

            // Call-outs that teach the rules as they happen (REAR HIT!, SHIELD BROKEN!, WALL SLAM!, the finishing
            // move's name), as small banners in the look of the HUD's own: a magenta and cyan paint burst, a bolted
            // gunmetal plate with hazard-stripe ends (UI/Slice_callout, ArtSource/tools/make_callout_plate.py) and
            // brush lettering (BattleText)
            var group = new GameObject("Callout", typeof(RectTransform));
            _calloutGroup = (RectTransform)group.transform;
            _calloutGroup.SetParent(_root, false);
            _calloutGroup.anchorMin = _calloutGroup.anchorMax = _calloutGroup.pivot = new Vector2(0.5f, 1f);
            _calloutGroup.anchoredPosition = new Vector2(0f, -195f);
            _calloutGroup.sizeDelta = new Vector2(900f, 120f);
            _splashImage = Img("Splash", null, _calloutGroup, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(900f, 200f));
            _splashImage.sprite = Resources.Load<Sprite>("HUD/Callout_splash");
            _calloutSplash = _splashImage.rectTransform;
            _calloutSplash.pivot = new Vector2(0.5f, 0.5f);
            _plateImage = Img("Plate", null, _calloutGroup, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 118f));
            _plateImage.sprite = Resources.Load<Sprite>("UI/Slice_callout");
            _plateImage.type = Image.Type.Sliced;
            _calloutPlate = _plateImage.rectTransform;
            _calloutPlate.pivot = new Vector2(0.5f, 0.5f);
            var cgo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var crt = (RectTransform)cgo.transform;
            crt.SetParent(_calloutGroup, false);
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = new Vector2(0f, 2f);
            crt.sizeDelta = new Vector2(1200f, 130f); // room for the outline and tall glyphs ("!") at 66 px
            _callout = cgo.GetComponent<Text>();
            UI.BattleText.Style(_callout, 66, 4f);
            _callout.alignment = TextAnchor.MiddleCenter;
            _callout.horizontalOverflow = HorizontalWrapMode.Overflow;
            // A trait's own icon beside its name (UI/Trait_*)
            _calloutIcon = Img("Icon", null, _calloutGroup, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CalloutIcon, CalloutIcon));
            _calloutIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _calloutIcon.preserveAspect = true;
            _calloutIcon.enabled = false;
            _calloutGroup.gameObject.SetActive(false);

            _connection = UI.UiKit.Label("Connection", _root, null, 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -285f), new Vector2(1300f, 60f));
            _connection.fontStyle = FontStyle.Bold;
            _connection.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2.5f, -2.5f);
            _connection.enabled = false;

            _stickBase = Img("StickBase", "Control_joystick-base", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            _stickKnob = Img("StickKnob", "Control_joystick-knob", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            _secondary = Img("Secondary", "Control_secondary", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            _boost = Img("Boost", "Control_boost", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            _attack = Img("Attack", "Control_attack", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            foreach (var i in new[] { _stickBase, _stickKnob, _secondary, _boost, _attack }) i.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _attackWait = Wait(_attack);
            _secondaryWait = Wait(_secondary);
            _boostWait = Wait(_boost);
            Hide();
        }

        /// <summary>The dark part of a button that shrinks clockwise until it is ready again.</summary>
        static Image Wait(Image button)
        {
            var img = Img("Wait", null, button.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UI.UiKit.Stretch(img.rectTransform);
            img.sprite = button.sprite;
            img.color = new Color(0f, 0f, 0f, 0.6f);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = false;
            img.fillAmount = 0f;
            return img;
        }

        /// <summary>White, clear in the middle and solid at the rim; tinted by the image.</summary>
        static Sprite EdgeGlow()
        {
            const int w = 64, h = 36;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "EdgeGlow", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(2f * (x + 0.5f) / w - 1f), dy = Mathf.Abs(2f * (y + 0.5f) / h - 1f);
                    float a = Mathf.Clamp01((Mathf.Pow(dx * dx * dx * dx + dy * dy * dy * dy, 0.25f) - 0.72f) / 0.4f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }

        /// <summary>The letterbox, the dark edges and the impact flash, as far as the session's Final Blow film has come in.</summary>
        void UpdateCinema()
        {
            float c = Mathf.SmoothStep(0f, 1f, _session.Cinema);
            var flash = _session.ScreenFlash;
            _cinemaCanvas.enabled = c > 0.001f || flash.a > 0.001f;
            if (!_cinemaCanvas.enabled) return;
            float bar = Screen.height * 0.1f * c; // a wide-screen film frame
            _barTop.rectTransform.sizeDelta = _barBottom.rectTransform.sizeDelta = new Vector2(Screen.width + 4f, bar);
            _barTop.enabled = _barBottom.enabled = bar > 0.5f;
            _vignette.color = new Color(0f, 0f, 0f, 0.75f * c);
            _flash.color = flash;
            _flash.enabled = flash.a > 0.001f;
        }

        const float DangerBelow = 0.25f;

        /// <summary>A slow red pulse at the edges under a quarter of the health; steady with the reduced-shake setting.</summary>
        void UpdateDanger(MatchState s)
        {
            float health = s.Robots[0].HealthFraction;
            _danger.enabled = _dangerCanvas.enabled = s.Phase == MatchPhase.Fighting && health > 0f && health < DangerBelow;
            if (!_danger.enabled) return;
            float worse = 1f - health / DangerBelow;
            float pulse = GameSettings.ReduceShake ? 0.6f : 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(4f, 7f, worse));
            _danger.color = new Color(0.9f, 0.05f, 0.02f, Mathf.Lerp(0.2f, 0.38f, worse) * (0.45f + 0.55f * pulse));
        }

        Canvas MakeCanvas(string name, int order, bool reference, out RectTransform root)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            go.AddComponent<UI.RedrawOnRescale>();
            if (reference)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }
            else scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; // 1 canvas unit = 1 screen pixel
            root = (RectTransform)go.transform;
            return c;
        }

        static Image Img(string name, string sprite, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            if (sprite != null) img.sprite = Resources.Load<Sprite>(Dir + sprite);
            return img;
        }

        const float CalloutIcon = 96f;

        /// <summary>Shows a short call-out under the timer. Minor call-outs wait their turn; major ones always show.</summary>
        public void Callout(string text, UI.Tone tone, bool major, string icon = null)
        {
            if (!major && (_calloutCooldown > 0f || _calloutAge < 0.6f || _banner.enabled)) return;
            _callout.text = text;
            UI.BattleText.SetTone(_callout, tone);
            // An icon goes before the words, the two centred together on the plate
            var sprite = icon == null ? null : Resources.Load<Sprite>(icon);
            _calloutIcon.enabled = sprite != null;
            _calloutIcon.sprite = sprite;
            float words = _callout.preferredWidth, extra = sprite != null ? CalloutIcon + 14f : 0f;
            _calloutIcon.rectTransform.anchoredPosition = new Vector2(-(words + extra) * 0.5f + CalloutIcon * 0.5f, 2f);
            _callout.rectTransform.anchoredPosition = new Vector2(extra * 0.5f, 2f);
            // The plate fits the words; its striped ends stay the same size
            float width = Mathf.Clamp(words + extra + 250f, 520f, 1300f);
            _calloutPlate.sizeDelta = new Vector2(width, 118f);
            _calloutSplash.sizeDelta = new Vector2(width * 1.3f, 290f);
            // Your good news gets the magenta and cyan paint; bad news the same burst in red and black
            _splashImage.color = tone == UI.Tone.Danger ? new Color(1f, 0.25f, 0.2f) : Color.white;
            _calloutMajor = major;
            _calloutTilt = Random.Range(-2.5f, 1f);
            _calloutAge = 0f;
            _calloutCooldown = major ? 0.4f : 1.2f;
        }

        /// <summary>Online: who has dropped out, and how long their seat is kept (15 s).</summary>
        void UpdateConnection(MatchState s)
        {
            var net = _session.Online;
            float mine = net == null || s.IsOver || !_session.Dropped ? 0f : net.Silence * SimConstants.Dt;
            float theirs = net == null || s.IsOver || mine > 0f ? 0f : net.FoeSilence;
            _connection.enabled = mine > 0f || theirs > 1.5f;
            if (!_connection.enabled) return;
            int left = Mathf.Max(0, Mathf.CeilToInt(IronClash.Core.Net.NetProtocol.ReconnectSeconds - Mathf.Max(mine, theirs)));
            _connection.text = UI.L.T(mine > 0f ? "net.reconnecting" : "net.foe_dropped", left);
            _connection.color = mine > 0f ? new Color(1f, 0.45f, 0.38f) : UI.UiKit.Hazard;
        }

        void UpdateCallout()
        {
            _calloutAge += Time.deltaTime;
            _calloutCooldown -= Time.deltaTime;
            float life = _calloutMajor ? 1.5f : 1.15f;
            // A banner (FINAL BLOW, EXCELLENT, VICTORY...) takes the stage: the call-out goes at once; even a short fade
            // left it showing through the banner on the phone test (6 Dec 2026)
            if (_banner.enabled) _calloutAge = life;
            bool on = _calloutAge < life && _canvas.enabled;
            if (_calloutGroup.gameObject.activeSelf != on) _calloutGroup.gameObject.SetActive(on);
            CalloutOn = on;
            if (!on) return;
            // Slammed in: the plate shoots out sideways, the words land big and settle with a small bounce, the paint
            // bursts out behind; a major one shakes for a moment
            float a = _calloutAge;
            float plate = Mathf.Clamp01(a / 0.1f);
            _calloutPlate.localScale = new Vector3(Mathf.Lerp(0.4f, 1f, 1f - (1f - plate) * (1f - plate)), Mathf.Lerp(0.7f, 1f, plate), 1f);
            float land = Mathf.Clamp01((a - 0.03f) / 0.14f);
            float bounce = land < 1f ? Mathf.Lerp(1.8f, 0.94f, land * land) : Mathf.Lerp(0.94f, 1f, Mathf.Clamp01((a - 0.17f) / 0.08f));
            _callout.rectTransform.localScale = Vector3.one * bounce;
            _calloutIcon.rectTransform.localScale = Vector3.one * bounce;
            float burst = Mathf.Clamp01((a - 0.04f) / 0.16f);
            _calloutSplash.localScale = new Vector3(Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(burst)), Mathf.Lerp(0.5f, 1f, burst), 1f);
            var shake = _calloutMajor && a < 0.35f ? new Vector2(Random.Range(-6f, 6f), Random.Range(-4f, 4f)) * (1f - a / 0.35f) : Vector2.zero;
            _calloutGroup.anchoredPosition = new Vector2(0f, -195f) + shake;
            // The plate at its full size from the first moment (it grows into it), and a little over: the words land bigger than it
            var full = Vector2.Scale(_calloutPlate.rect.size, new Vector2(1.2f, 1.35f)) * (_canvas.scaleFactor * (_calloutMajor ? 1.12f : 0.92f));
            CalloutArea = new Rect((Vector2)_calloutPlate.position - full * 0.5f, full); // screen pixels: the canvas is an overlay
            _calloutGroup.localRotation = Quaternion.Euler(0f, 0f, _calloutTilt);
            _calloutGroup.localScale = Vector3.one * (_calloutMajor ? 1.12f : 0.92f);
            float fade = Mathf.Clamp01((life - a) / 0.25f);
            SetAlpha(_callout, fade);
            SetAlpha(_plateImage, fade);
            SetAlpha(_calloutIcon, fade);
            SetAlpha(_splashImage, fade * Mathf.Clamp01(burst * 3f));
        }

        static void SetAlpha(Graphic g, float a)
        {
            var c = g.color;
            c.a = a;
            g.color = c;
        }

        void Hide()
        {
            _canvas.enabled = _controls.enabled = _dangerCanvas.enabled = _cinemaCanvas.enabled = false;
        }

        /// <summary>Called every frame by the Hud while a battle (or its results) is on screen.</summary>
        public void Tick(bool visible, bool hazardWarning)
        {
            var s = _session.State;
            if (!visible || s == null)
            {
                Hide();
                _boundTo = null;
                return;
            }
            _canvas.enabled = true;
            if (_boundTo != s)
            {
                _boundTo = s;
                _lastPhase = s.Phase;
                _endedFor = 0f;
                _bannerName = null;
                _roundCalled = false;
            }
            if (s.IsOver) _endedFor += Time.deltaTime;
            var finisher = _session.Finisher;
            if (finisher != null && finisher != _announced)
            {
                _announced = finisher;
                if (finisher.NameKey != null) Callout(UI.L.T(finisher.NameKey), UI.Tone.Gold, true);
            }

            UpdateBanner(s);
            UpdateCallout();
            UpdateConnection(s);
            UpdateDanger(s);
            UpdateCinema();
            bool hazardOn = hazardWarning && s.Phase == MatchPhase.Fighting;
            if (hazardOn && !_hazard.enabled) GameAudio.Play("hazard_warning", 0.45f);
            _hazard.enabled = hazardOn;
            if (_hazard.enabled) _hazard.color = new Color(1f, 1f, 1f, 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 6f)));

            var me = s.Robots[0];
            bool fighting = s.Phase == MatchPhase.Fighting || s.Phase == MatchPhase.Countdown;
            bool touch = _session.Input.HasTouch;
            bool replay = _session.Replaying;
            _replayTag.SetActive(replay && !s.IsOver);
            if (replay) _replayDot.enabled = Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
            _energy.gameObject.SetActive(fighting && me.Stats.Energy > 0f && !me.Out && !replay); // no meter for a robot knocked out of a rumble
            if (_energy.gameObject.activeSelf)
            {
                _energyFill.fillAmount = Mathf.Clamp01(me.Energy / me.Stats.Energy);
                if (touch)
                {
                    // Above the attack button, converted from screen pixels to the reference canvas
                    var input = _session.Input;
                    float k = _root.rect.height / Screen.height;
                    _energy.anchorMin = _energy.anchorMax = Vector2.zero;
                    _energy.pivot = new Vector2(0.5f, 0f);
                    _energy.anchoredPosition = new Vector2(input.PrimaryCenter.x * k, (Screen.height - input.PrimaryCenter.y + input.PrimaryRadius + 12f) * k);
                }
            }

            bool finalBlow = s.Phase == MatchPhase.FinalBlow && s.Winner == 0;
            _finalBlow.gameObject.SetActive(finalBlow);
            _tapPrompt.enabled = finalBlow && touch && !replay; // the replay shows the timing bar and its needle, not the prompt
            _keyHint.enabled = finalBlow && !touch && !replay;
            if (finalBlow)
            {
                float m = FinalBlowJudge.MarkerAt(s.FinalBlowElapsed);
                _needle.anchoredPosition = new Vector2(Mathf.Lerp(20f, 748f, m), -40f) * 1.3f;
                _tapPrompt.rectTransform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.time * 10f));
            }

            UpdateControls(s, touch && s.Phase == MatchPhase.Fighting);
            _lastPhase = s.Phase;
        }

        bool _roundCalled;

        /// <summary>A round of a best of three is over and the series goes on: who took it, and the score.</summary>
        void RoundCallout(MatchState s)
        {
            var x = _session.MatchSeries;
            int rw = s.Reason == WinReason.Draw ? -1 : s.Winner;
            int w0 = x.Wins[0] + (rw == 0 ? 1 : 0), w1 = x.Wins[1] + (rw == 1 ? 1 : 0);
            string foe = _session.Setup?.RivalOf(1)?.Name ?? s.Robots[1].Def.Name;
            if (rw == 0) { Callout(UI.L.T("battle.callout.round_yours", w0, w1), UI.Tone.Gold, true); GameAudio.Play("crowd_cheer", 0.5f); }
            else if (rw == 1) Callout(UI.L.T("battle.callout.round_theirs", foe.ToUpperInvariant(), w0, w1), UI.Tone.Danger, true);
            else Callout(UI.L.T("battle.callout.round_drawn"), UI.Tone.Cream, true);
        }

        void UpdateBanner(MatchState s)
        {
            string want = null;
            if (s.Phase == MatchPhase.Countdown)
                want = "countdown-" + Mathf.Clamp(Mathf.CeilToInt(s.PhaseTimer), 1, 3);
            else if (s.Phase == MatchPhase.Fighting && s.FightTime < 1.1f)
                want = "fight";
            else if (s.Phase == MatchPhase.FinalBlow)
                want = "final-blow";
            else if (_session.Finisher != null && !_session.Finisher.Landed)
                want = null; // nothing covers the finishing move
            else if (s.IsOver && _session.RoundOnly)
            {
                want = null; // the series goes on: a call-out, not VICTORY or DEFEAT
                if (!_roundCalled) { _roundCalled = true; RoundCallout(s); }
            }
            else if (s.IsOver && _endedFor < ResultDelay && s.Winner == 0 && s.Reason == WinReason.Destroyed && s.FinalBlow >= FinalBlowRating.Good)
                want = s.FinalBlow == FinalBlowRating.Perfect ? "perfect" : s.FinalBlow == FinalBlowRating.Excellent ? "excellent" : "good";
            else if (s.IsOver)
            {
                int winner = s.Reason == WinReason.Draw ? -1 : s.Winner;
                if (_session.MatchSeries != null) winner = IronClash.Core.Matchmaking.Series.WinnerAfter(_session.MatchSeries, winner); // the series decides
                want = winner < 0 ? "draw" : winner == 0 ? "victory" : "defeat";
            }

            if (want != _bannerName)
            {
                if (want != null && want.StartsWith("countdown")) GameAudio.Play("countdown", 0.8f, want.EndsWith("1") ? 1.25f : 1f);
                else if (want == "fight") GameAudio.Play("fight_horn", 0.9f);
                _bannerName = want;
                _bannerAge = 0f;
                if (want != null) _banner.sprite = Resources.Load<Sprite>(Dir + "Banner_" + want);
            }
            _banner.enabled = want != null && _banner.sprite != null;
            if (!_banner.enabled) return;

            _bannerAge += Time.deltaTime;
            bool countdown = want.StartsWith("countdown");
            bool results = want == "victory" || want == "defeat" || want == "draw";
            var rt = _banner.rectTransform;
            // Results: banner sits above the results panel. Everything else: centre-screen.
            bool top = (results && _endedFor >= ResultDelay) || (s.IsOver && _session.Finisher != null); // clear of the wreck
            rt.anchoredPosition = top ? new Vector2(0f, 300f) : new Vector2(0f, countdown ? 60f : 120f);
            rt.sizeDelta = countdown ? new Vector2(300f, 300f) : new Vector2(1024f, 384f) * (top ? 0.55f : 0.75f);
            // Punch in: start large and settle, as a broadcast graphic would
            float t = Mathf.Clamp01(_bannerAge / 0.18f);
            rt.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, 1f - (1f - t) * (1f - t));
            _banner.color = new Color(1f, 1f, 1f, t);
        }

        void UpdateControls(MatchState s, bool show)
        {
            show &= !_session.PlayerOut && !_session.Replaying; // spectating a rumble or a replay: nothing to steer
            _controls.enabled = show;
            if (!show) return;
            var input = _session.Input;
            var me = s.Robots[0];

            float wait = me.Primary == null ? 0f : Waiting(me.Primary);
            Button(_attack, _attackWait, input.PrimaryCenter, input.PrimaryRadius, input.Primary, wait, me.Primary == null || Powered(me, me.Primary));
            _secondary.enabled = _secondaryWait.enabled = me.HasAddOnWeapon;
            if (_secondary.enabled)
            {
                wait = 1f; // the button fires every add-on weapon: the one that is ready first counts
                bool powered = false;
                foreach (var w in me.AddOnWeapons)
                {
                    wait = Mathf.Min(wait, Waiting(w));
                    powered |= Powered(me, w);
                }
                Button(_secondary, _secondaryWait, input.SecondaryCenter, input.SecondaryRadius, input.Secondary, wait, powered);
            }
            Button(_boost, _boostWait, input.BoostCenter, input.BoostRadius, input.Boost, Mathf.Clamp01(me.BoostCooldown / SimConstants.BoostCooldown), me.Energy >= SimConstants.BoostEnergy);

            // The stick appears where the left thumb lands. Autoplay screenshots (-touchui) show it at rest.
            bool demo = PlayerInput.ForceTouchUi && !input.StickActive;
            _stickBase.enabled = _stickKnob.enabled = input.StickActive || demo;
            if (_stickBase.enabled)
            {
                float demoX = GameSettings.LeftHanded ? Screen.width - 260f * input.UiScale : 260f * input.UiScale;
                var origin = demo ? new Vector2(demoX, Screen.height - 260f * input.UiScale) : input.StickOrigin;
                var knob = demo ? origin + new Vector2(0.45f, -0.3f) * input.StickRadius : input.StickKnob;
                Place(_stickBase, origin, input.StickRadius * 2f);
                Place(_stickKnob, knob, input.StickRadius * 2f * 0.58f); // joystick-layout.json
            }
        }

        /// <summary>How much of a weapon's wait is left, 0..1.</summary>
        static float Waiting(WeaponSim w) => w.Winding ? 1f : w.Def.Cooldown > 0f ? Mathf.Clamp01(w.Cooldown / w.Def.Cooldown) : 0f;

        static bool Powered(RobotSim r, WeaponSim w) => r.Energy >= w.Def.EnergyCost * (w.Def.Mode == DamageMode.Continuous ? SimConstants.Dt : 1f);

        /// <summary>A control with the wait that is left swept over it; grey while there is not enough energy for it.</summary>
        static void Button(Image img, Image sweep, Vector2 guiCentre, float radius, bool pressed, float wait, bool powered)
        {
            Place(img, guiCentre, radius * 2f * 1.1f);
            img.rectTransform.localScale = Vector3.one * (pressed ? 0.9f : 1f);
            img.color = powered ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.75f);
            sweep.fillAmount = wait;
        }

        /// <summary>PlayerInput works in GUI pixels (y down); this canvas is screen pixels from the bottom-left.</summary>
        static void Place(Image img, Vector2 gui, float size)
        {
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.anchoredPosition = new Vector2(gui.x, Screen.height - gui.y);
            rt.sizeDelta = new Vector2(size, size);
        }
    }
}
