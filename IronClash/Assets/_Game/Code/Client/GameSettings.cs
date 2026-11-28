using System;
using UnityEngine;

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
        public static bool Haptics { get => GetB("haptics", true); set => SetB("haptics", value); }
        /// <summary>Accessibility: screen shake at a quarter strength.</summary>
        public static bool ReduceShake { get => GetB("reduceShake", false); set => SetB("reduceShake", value); }
        /// <summary>Touch control size, 0.8 to 1.3.</summary>
        public static float ControlScale { get => GetF("controlScale", 1f); set => SetF("controlScale", Mathf.Clamp(value, 0.8f, 1.3f)); }
        /// <summary>Joystick on the right, buttons on the left.</summary>
        public static bool LeftHanded { get => GetB("leftHanded", false); set => SetB("leftHanded", value); }
        /// <summary>Menu text size, 1.0 to 1.3.</summary>
        public static float TextScale { get => GetF("textScale", 1f); set => SetF("textScale", Mathf.Clamp(value, 1f, 1.3f)); }
        public static string Language
        {
            get => PlayerPrefs.GetString(Prefix + "language", "en");
            set { PlayerPrefs.SetString(Prefix + "language", value); UI.L.SetLanguage(value); Save(); }
        }

        public static Quality GraphicsQuality
        {
            get
            {
                int q = PlayerPrefs.GetInt(Prefix + "quality", -1);
                return q < 0 ? Detect() : (Quality)q;
            }
            set { PlayerPrefs.SetInt(Prefix + "quality", (int)value); Apply(); Save(); }
        }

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

        /// <summary>Applies the graphics level: shadows, frame rate and the render scale on phones.</summary>
        public static void Apply()
        {
            var q = GraphicsQuality;
            int levels = QualitySettings.names.Length;
            if (levels > 0) QualitySettings.SetQualityLevel(Mathf.Clamp((int)q * (levels - 1) / 2, 0, levels - 1), true);
            QualitySettings.shadows = q == Quality.Low ? ShadowQuality.Disable : ShadowQuality.All;
            Application.targetFrameRate = q == Quality.Low ? 30 : 60;
        }
    }
}
