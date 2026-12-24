using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace IronClash.Client
{
    /// <summary>
    /// Player settings (Phase 7 settings screen), saved on the device. Graphics quality is detected from the hardware
    /// on first launch and can be changed. Read anywhere; <see cref="Changed"/> fires after any change.
    /// </summary>
    public static class GameSettings
    {
        public enum Quality { Low = 0, Medium = 1, High = 2 }

        public static event Action Changed;

        const string Prefix = "settings.";

        static float GetF(string k, float d) => PlayerPrefs.GetFloat(Prefix + k, d);
        static void SetF(string k, float v) { PlayerPrefs.SetFloat(Prefix + k, v); Save(); }
        static bool GetB(string k, bool d) => PlayerPrefs.GetInt(Prefix + k, d ? 1 : 0) == 1;
        static void SetB(string k, bool v) { PlayerPrefs.SetInt(Prefix + k, v ? 1 : 0); Save(); }

        static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static float MusicVolume { get => GetF("music", 0.8f); set => SetF("music", Mathf.Clamp01(value)); }
        public static float EffectsVolume { get => GetF("sfx", 1f); set => SetF("sfx", Mathf.Clamp01(value)); }
        /// <summary>The match server last joined by hand (development builds).</summary>
        public static string ServerAddress
        {
            get => PlayerPrefs.GetString(Prefix + "server", "");
            set { PlayerPrefs.SetString(Prefix + "server", value ?? ""); PlayerPrefs.Save(); }
        }
        public static bool Haptics { get => GetB("haptics", true); set => SetB("haptics", value); }
        /// <summary>Accessibility: screen shake at a quarter strength.</summary>
        public static bool CourseGhost { get => GetB("courseGhost", true); set => SetB("courseGhost", value); } // a ghost to race on the dodge courses
        public static bool ReduceShake { get => GetB("reduceShake", false); set => SetB("reduceShake", value); }
        /// <summary>Accessibility: menus do not slide, spring or press down; screens and pop-ups only fade in (UiMotion).</summary>
        public static bool ReduceMotion { get => GetB("reduceMotion", false); set => SetB("reduceMotion", value); }
        /// <summary>Accessibility: the robots' corner colours from a set told apart with any kind of colour blindness
        /// (PracticeSession.CornerOf), from the next fight.</summary>
        public static bool ColourBlind { get => ForceColourBlind || GetB("colourBlind", false); set => SetB("colourBlind", value); }
        /// <summary>Autoplay's -colourblind: this run only, the saved setting untouched.</summary>
        public static bool ForceColourBlind;
        /// <summary>Touch control size, 0.8 to 1.3.</summary>
        public static float ControlScale { get => GetF("controlScale", 1f); set => SetF("controlScale", Mathf.Clamp(value, 0.8f, 1.3f)); }
        /// <summary>Joystick on the right, buttons on the left.</summary>
        public static bool LeftHanded { get => GetB("leftHanded", false); set => SetB("leftHanded", value); }

        /// <summary>
        /// Where the player moved a touch button (Settings > Controls > Move the buttons): its centre in 1080p units from the
        /// buttons' side of the screen and from the bottom (<see cref="PlayerInput.DefaultSpots"/>), so it follows the
        /// left-handed setting and the control size. Null while the button is where it started.
        /// </summary>
        public static Vector2? ButtonAt(int button)
        {
            var parts = PlayerPrefs.GetString(Prefix + "button" + button, "").Split(',');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (parts.Length == 2 && float.TryParse(parts[0], System.Globalization.NumberStyles.Float, inv, out float x)
                && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, inv, out float y)) return new Vector2(x, y);
            return null;
        }

        public static void SetButtonAt(int button, Vector2? at)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (at.HasValue) PlayerPrefs.SetString(Prefix + "button" + button, at.Value.x.ToString("0.#", inv) + "," + at.Value.y.ToString("0.#", inv));
            else PlayerPrefs.DeleteKey(Prefix + "button" + button);
            Save();
        }
        /// <summary>Aim help: a light turn towards the opponent while attacking (Core.Combat.AimHelp). On by default on phones.</summary>
        public static bool AimHelp { get => GetB("aimHelp", Application.isMobilePlatform); set => SetB("aimHelp", value); }
        /// <summary>Battery saver: the menus run at 30 frames a second, fights at <see cref="FrameRate"/>. On by default on phones.</summary>
        public static bool MenuSaver { get => GetB("menuSaver", Application.isMobilePlatform); set { SetB("menuSaver", value); ApplyFrameRate(); } }
        /// <summary>Menu text size, 1.0 to 1.3.</summary>
        public static float TextScale { get => GetF("textScale", 1f); set => SetF("textScale", Mathf.Clamp(value, 1f, 1.3f)); }
        public static string Language
        {
            get => PlayerPrefs.GetString(Prefix + "language", "en");
            set { PlayerPrefs.SetString(Prefix + "language", value); UI.L.SetLanguage(value); Save(); }
        }

        static int _forced = -1;

        /// <summary>-quality 0..2: this run's graphics level, without touching the saved one (autoplay).</summary>
        public static void ForceQuality(int level)
        {
            _forced = Mathf.Clamp(level, 0, 2);
            Apply();
            Changed?.Invoke();
        }

        public static Quality GraphicsQuality
        {
            get
            {
                if (_forced >= 0) return (Quality)_forced;
                int q = PlayerPrefs.GetInt(Prefix + "quality", -1);
                return q < 0 ? Detect() : (Quality)q;
            }
            set { PlayerPrefs.SetInt(Prefix + "quality", (int)value); Apply(); Save(); }
        }

        /// <summary>30 or 60 frames a second: the player's choice, otherwise 30 on Low graphics.</summary>
        public static int FrameRate
        {
            get
            {
                int f = PlayerPrefs.GetInt(Prefix + "fps", 0);
                return f == 30 || f == 60 ? f : GraphicsQuality == Quality.Low ? 30 : 60;
            }
            set { PlayerPrefs.SetInt(Prefix + "fps", value == 30 ? 30 : 60); Apply(); Save(); }
        }

        static bool _inFight, _uncapped;

        /// <summary>A fight is on screen (set by the match): it gets the full frame rate, the menus may get less.</summary>
        public static bool InFight { get => _inFight; set { if (_inFight == value) return; _inFight = value; ApplyFrameRate(); } }

        /// <summary>Autoplay's -uncapped: draw as fast as the machine can, menus and fights alike.</summary>
        public static void Uncap() { _uncapped = true; ApplyFrameRate(); }

        /// <summary>The frame rate right now: the setting in a fight; 30 in the menus with the battery saver.</summary>
        public static int CurrentFrameRate => _uncapped ? -1 : !_inFight && MenuSaver ? Mathf.Min(30, FrameRate) : FrameRate;

        static void ApplyFrameRate() => Application.targetFrameRate = CurrentFrameRate;

        /// <summary>Screen-shake multiplier for the camera.</summary>
        public static float ShakeScale => ReduceShake ? 0.25f : 1f;

        /// <summary>Picks a level from memory and GPU so low-end phones start smooth (workflow Appendix B).</summary>
        public static Quality Detect()
        {
            int ram = SystemInfo.systemMemorySize;     // MB
            int vram = SystemInfo.graphicsMemorySize;  // MB
            if (ram < 3500 || vram < 1024 || SystemInfo.processorCount < 6) return Quality.Low;
            if (ram < 6000) return Quality.Medium;
            return Quality.High;
        }

        /// <summary>The most lines the 3D picture is drawn at, by graphics level; the menus and HUD always use the whole screen.</summary>
        static readonly int[] MaxLines = { 720, 900, 1080 };

        /// <summary>
        /// Applies the graphics level: the render settings (Assets/_Game/Settings, made by ProjectSetup: shadows, lights,
        /// edge smoothing), how finely the 3D is drawn on sharp screens, and the frame rate. The arena, the effects and the
        /// robots' ground shadows follow Changed.
        /// </summary>
        public static void Apply()
        {
            var q = GraphicsQuality;
            QualitySettings.SetQualityLevel((int)q, true);
            // A phone short of memory: the 3D textures load at half size (a quarter of the memory; the menus' art has no
            // smaller copies and stays sharp) and the 3D picture is drawn at fewer lines
            bool lean = DeviceCheck.LowMemory && q == Quality.Low;
            QualitySettings.globalTextureMipmapLimit = lean ? 1 : 0;
            int lines = Mathf.Min(Screen.width, Screen.height);
            if (!Application.isEditor && lines > 0 && QualitySettings.renderPipeline is UniversalRenderPipelineAsset urp)
                urp.renderScale = Mathf.Clamp((lean ? 600 : MaxLines[(int)q]) / (float)lines, 0.5f, 1f); // not in the editor: it would be saved
            ApplyFrameRate();
        }
    }
}
