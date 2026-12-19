using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// What the phone has against what the game needs (README, Appendix B). The game installs on Android 7.1 (API 25) and
    /// up, 32- and 64-bit; it plays best with 3 GB of memory or more. A phone short of that is told once what it lacks,
    /// starts on Low graphics with smaller textures and a lighter picture, and gives memory back when Android asks.
    /// </summary>
    public static class DeviceCheck
    {
        /// <summary>Below this much memory (MB) the game may run out and be closed by Android.</summary>
        public const int MinMemory = 2048;
        /// <summary>From this much memory (MB) the game runs well on Low.</summary>
        public const int GoodMemory = 3000;
        /// <summary>Android 8.0: older versions run the game but are slower and have more driver faults.</summary>
        public const int GoodApi = 26;

        public static int Memory => SystemInfo.systemMemorySize;

        /// <summary>The phone has little memory: textures load at half size and the 3D is drawn at fewer lines.</summary>
        public static bool LowMemory => Application.isMobilePlatform && Memory > 0 && Memory < GoodMemory;

        /// <summary>The Android API level, or 0 off Android.</summary>
        public static int AndroidApi
        {
            get
            {
                if (Application.platform != RuntimePlatform.Android) return 0;
                var m = Regex.Match(SystemInfo.operatingSystem, @"API-(\d+)");
                return m.Success ? int.Parse(m.Groups[1].Value) : 0;
            }
        }

        /// <summary>The Android version name (7.1, 8.0 ...) from the API level.</summary>
        static string AndroidName(int api) => api switch
        {
            25 => "7.1", 26 => "8.0", 27 => "8.1", 28 => "9", 29 => "10", 30 => "11", 31 => "12", 32 => "12L", 33 => "13", 34 => "14", 35 => "15",
            _ => api < 25 ? "7.0" : api.ToString(),
        };

        /// <summary>What this phone lacks, in the player's words (empty when nothing).</summary>
        public static List<string> Problems()
        {
            var list = new List<string>();
            if (!Application.isMobilePlatform && !AutoPlay.Has("-lowend")) return list;
            int mem = AutoPlay.Has("-lowend") ? 1536 : Memory;
            int api = AutoPlay.Has("-lowend") ? 25 : AndroidApi;
            if (mem > 0 && mem < MinMemory) list.Add(UI.L.T("device.memory_low", (mem / 1024f).ToString("0.0"), (GoodMemory / 1024f).ToString("0")));
            else if (mem > 0 && mem < GoodMemory) list.Add(UI.L.T("device.memory_some", (mem / 1024f).ToString("0.0"), (GoodMemory / 1024f).ToString("0")));
            if (api > 0 && api < GoodApi) list.Add(UI.L.T("device.android_old", AndroidName(api)));
            int cores = AutoPlay.Has("-lowend") ? 2 : SystemInfo.processorCount;
            if (cores > 0 && cores < 4) list.Add(UI.L.T("device.cpu_few", cores));
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 && !SystemInfo.supportsComputeShaders)
                list.Add(UI.L.T("device.gpu_old"));
            return list;
        }

        const string Pref = "device.warned";

        /// <summary>Whether to tell the player now: there is a problem they have not been told about on this phone.</summary>
        public static bool ShouldWarn(out string message)
        {
            message = null;
            var problems = Problems();
            if (problems.Count == 0) return false;
            string key = string.Join("|", problems);
            if (PlayerPrefs.GetString(Pref, "") == key && !AutoPlay.Has("-lowend")) return false;
            PlayerPrefs.SetString(Pref, key);
            PlayerPrefs.Save();
            var sb = new StringBuilder(UI.L.T("device.warning_intro"));
            foreach (var p in problems) sb.Append("\n• ").Append(p);
            sb.Append("\n\n").Append(UI.L.T("device.warning_outro"));
            message = sb.ToString();
            return true;
        }

        /// <summary>Gives memory back when Android says it is running short (at start-up).</summary>
        public static void Watch()
        {
            Application.lowMemory -= OnLowMemory;
            Application.lowMemory += OnLowMemory;
        }

        static float _lastFreed = -99f;

        static void OnLowMemory()
        {
            if (Time.realtimeSinceStartup - _lastFreed < 10f) return;
            _lastFreed = Time.realtimeSinceStartup;
            Resources.UnloadUnusedAssets();
            System.GC.Collect();
        }

        /// <summary>The phone in one block (developer tools, error log).</summary>
        public static string Report()
        {
            int api = AndroidApi;
            return $"{SystemInfo.deviceModel}\n{SystemInfo.operatingSystem}{(api > 0 ? $" (Android {AndroidName(api)})" : "")}\n" +
                   $"Memory {Memory} MB, graphics memory {SystemInfo.graphicsMemorySize} MB\n" +
                   $"{SystemInfo.processorType}, {SystemInfo.processorCount} cores\n" +
                   $"{SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsDeviceVersion})\n" +
                   $"Screen {Screen.width}x{Screen.height} at {Screen.dpi:0} dpi, {Screen.currentResolution.refreshRateRatio.value:0} Hz\n" +
                   $"Graphics {GameSettings.GraphicsQuality}, {GameSettings.FrameRate} fps, textures {(LowMemory ? "half size" : "full size")}\n" +
                   $"Game {Application.version} ({Application.platform})";
        }
    }
}
