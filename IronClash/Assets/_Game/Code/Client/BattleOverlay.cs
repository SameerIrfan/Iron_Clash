using IronClash.Core.Combat;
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
        const float ResultDelay = 1.5f; // banner moment between the end of the fight and the results panel

        PracticeSession _session;
        Canvas _canvas, _controls;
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
        Image _attack, _secondary, _boost, _stickBase, _stickKnob;

        MatchState _boundTo;
        MatchPhase _lastPhase;
        float _endedFor;

        Text _callout;
        float _calloutAge = 99f, _calloutCooldown;

        /// <summary>Seconds since the match ended (results wait for the banner moment).</summary>
        public float EndedFor => _endedFor;
        public bool ResultsReady => _session.State != null && _session.State.IsOver && _endedFor >= ResultDelay;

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
            // Keyboard players get the key instead of the tap button
            _keyHint = UI.UiKit.Label("KeyHint", _root, "battle.finalblow.hint.keyboard", 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -300f), new Vector2(1200f, 60f));
            _keyHint.fontStyle = FontStyle.Bold;
            _keyHint.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2.5f, -2.5f);
            _keyHint.enabled = false;

            // Call-outs that teach the hit-zone rules as they happen (REAR HIT!, SHIELD BROKEN!)
            var cgo = new GameObject("Callout", typeof(RectTransform), typeof(Text), typeof(Outline));
            var crt = (RectTransform)cgo.transform;
            crt.SetParent(_root, false);
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, -205f);
            crt.sizeDelta = new Vector2(900f, 70f);
            _callout = cgo.GetComponent<Text>();
            _callout.font = Resources.Load<Font>("Fonts/Roboto-Bold");
            _callout.fontSize = 46;
            _callout.fontStyle = FontStyle.BoldAndItalic;
            _callout.alignment = TextAnchor.MiddleCenter;
            _callout.raycastTarget = false;
            var outline = cgo.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            _callout.enabled = false;

            _stickBase = Img("StickBase", "Control_joystick-base", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            _stickKnob = Img("StickKnob", "Control_joystick-knob", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            _secondary = Img("Secondary", "Control_secondary", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            _boost = Img("Boost", "Control_boost", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            _attack = Img("Attack", "Control_attack", _controlsRoot, Vector2.zero, Vector2.zero, Vector2.zero);
            foreach (var i in new[] { _stickBase, _stickKnob, _secondary, _boost, _attack }) i.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Hide();
        }

        Canvas MakeCanvas(string name, int order, bool reference, out RectTransform root)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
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

        /// <summary>Shows a short call-out under the timer. Minor call-outs wait their turn; major ones always show.</summary>
        public void Callout(string text, Color colour, bool major)
        {
            if (!major && (_calloutCooldown > 0f || _calloutAge < 0.6f)) return;
            _callout.text = text;
            _callout.color = colour;
            _calloutAge = 0f;
            _calloutCooldown = major ? 0.4f : 1.2f;
        }

        void UpdateCallout()
        {
            _calloutAge += Time.deltaTime;
            _calloutCooldown -= Time.deltaTime;
            const float life = 1.1f;
            _callout.enabled = _calloutAge < life && _canvas.enabled;
            if (!_callout.enabled) return;
            float pop = Mathf.Clamp01(_calloutAge / 0.12f);
            _callout.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, pop);
            var c = _callout.color;
            c.a = Mathf.Clamp01((life - _calloutAge) / 0.3f);
            _callout.color = c;
        }

        void Hide()
        {
            _canvas.enabled = _controls.enabled = false;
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
            }
            if (s.IsOver) _endedFor += Time.deltaTime;

            UpdateBanner(s);
            UpdateCallout();
            bool hazardOn = hazardWarning && s.Phase == MatchPhase.Fighting;
            if (hazardOn && !_hazard.enabled) GameAudio.Play("hazard_warning", 0.45f);
            _hazard.enabled = hazardOn;
            if (_hazard.enabled) _hazard.color = new Color(1f, 1f, 1f, 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 6f)));

            var me = s.Robots[0];
            bool fighting = s.Phase == MatchPhase.Fighting || s.Phase == MatchPhase.Countdown;
            bool touch = _session.Input.HasTouch;
            _energy.gameObject.SetActive(fighting && me.Stats.Energy > 0f);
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
            _tapPrompt.enabled = finalBlow && touch;
            _keyHint.enabled = finalBlow && !touch;
            if (finalBlow)
            {
                float m = FinalBlowJudge.MarkerAt(s.FinalBlowElapsed);
                _needle.anchoredPosition = new Vector2(Mathf.Lerp(20f, 748f, m), -40f) * 1.3f;
                _tapPrompt.rectTransform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.time * 10f));
            }

            UpdateControls(s, touch && s.Phase == MatchPhase.Fighting);
            _lastPhase = s.Phase;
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
            else if (s.IsOver && _endedFor < ResultDelay && s.Winner == 0 && s.Reason == WinReason.Destroyed && s.FinalBlow >= FinalBlowRating.Good)
                want = s.FinalBlow == FinalBlowRating.Perfect ? "perfect" : s.FinalBlow == FinalBlowRating.Excellent ? "excellent" : "good";
            else if (s.IsOver)
                want = s.Reason == WinReason.Draw ? "draw" : (s.Winner == 0 ? "victory" : "defeat");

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
            rt.anchoredPosition = results && _endedFor >= ResultDelay ? new Vector2(0f, 300f) : new Vector2(0f, countdown ? 60f : 120f);
            rt.sizeDelta = countdown ? new Vector2(300f, 300f) : new Vector2(1024f, 384f) * (results && _endedFor >= ResultDelay ? 0.55f : 0.75f);
            // Punch in: start large and settle, as a broadcast graphic would
            float t = Mathf.Clamp01(_bannerAge / 0.18f);
            rt.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, 1f - (1f - t) * (1f - t));
            _banner.color = new Color(1f, 1f, 1f, t);
        }

        void UpdateControls(MatchState s, bool show)
        {
            _controls.enabled = show;
            if (!show) return;
            var input = _session.Input;
            var me = s.Robots[0];

            bool ready = me.Primary == null || (me.Primary.Cooldown <= 0f && !me.Primary.Winding);
            Button(_attack, input.PrimaryCenter, input.PrimaryRadius, input.Primary, ready);
            _secondary.enabled = me.HasAddOnWeapon;
            if (_secondary.enabled)
            {
                bool addOnReady = false;
                foreach (var w in me.AddOnWeapons) addOnReady |= w.Cooldown <= 0f && !w.Winding;
                Button(_secondary, input.SecondaryCenter, input.SecondaryRadius, input.Secondary, addOnReady);
            }
            Button(_boost, input.BoostCenter, input.BoostRadius, input.Boost, me.BoostCooldown <= 0f);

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

        static void Button(Image img, Vector2 guiCentre, float radius, bool pressed, bool ready)
        {
            Place(img, guiCentre, radius * 2f * 1.1f);
            img.rectTransform.localScale = Vector3.one * (pressed ? 0.9f : 1f);
            img.color = ready ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.75f);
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
