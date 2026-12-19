using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using UnityEngine;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// The owner's tools in the one build that goes to Google Play (README, Appendix H). Hidden: Settings, About, tap the
    /// version line seven times and type the developer code (Tools/DEVELOPER_CODE.txt on the build machine; the game holds
    /// only a salted PBKDF2 hash of it). Unlocked, a Developer tab appears in Settings. It is remembered on this phone only.
    ///
    /// The tools play on a separate developer profile (player_dev.json, its own analytics file) so the real one stays
    /// clean, with the admin wallet and everything owned. That profile carries the same name and tag as the real one,
    /// and nothing about developer mode is sent in a match: other players cannot tell.
    /// </summary>
    public static class DevMode
    {
        const string Salt = "koQDynLO9TlRPipnTmmmSA==";
        const string Hash = "tXYkh5V9VAnbcPbN0aK1SJ9AUYCyw5d4dLvNuQ2YTqE=";
        const int Rounds = 60000;
        const string PrefOn = "dev.on", PrefProfile = "dev.profile", PrefOverlay = "dev.overlay", PrefTries = "dev.tries", PrefLockUntil = "dev.lockUntil", PrefClock = "dev.clockDays";
        public const string ProfileFile = "player_dev.json", EventsFile = "events_dev.jsonl";

        static string Token
        {
            get
            {
                using var sha = SHA256.Create();
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(SystemInfo.deviceUniqueIdentifier + "|" + Hash + "|ironclash-dev")));
            }
        }

        static int _on = -1;

        /// <summary>The tools are unlocked on this phone.</summary>
        public static bool On
        {
            get
            {
                if (_on < 0) _on = PlayerPrefs.GetString(PrefOn, "") == Token ? 1 : 0;
                return _on == 1;
            }
        }

        /// <summary>Playing on the developer profile: admin wallet, everything owned.</summary>
        public static bool Unlimited => On && PlayerPrefs.GetInt(PrefProfile, 1) == 1;

        /// <summary>Seconds before another try is allowed (after five wrong codes, ten minutes).</summary>
        public static int LockedFor => Mathf.Max(0, (int)(long.Parse(PlayerPrefs.GetString(PrefLockUntil, "0")) - DateTimeOffset.UtcNow.ToUnixTimeSeconds()));

        /// <summary>Checks a typed code (dashes, spaces and letter case do not matter). True when it unlocked the tools.</summary>
        public static bool TryUnlock(string typed)
        {
            if (LockedFor > 0 || string.IsNullOrEmpty(typed)) return false;
            var clean = new StringBuilder();
            foreach (char c in typed) if (char.IsLetterOrDigit(c)) clean.Append(char.ToUpperInvariant(c));
            byte[] got;
            using (var kdf = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(clean.ToString()), Convert.FromBase64String(Salt), Rounds, HashAlgorithmName.SHA256))
                got = kdf.GetBytes(32);
            var want = Convert.FromBase64String(Hash);
            int diff = got.Length ^ want.Length;
            for (int i = 0; i < Math.Min(got.Length, want.Length); i++) diff |= got[i] ^ want[i];
            if (diff != 0)
            {
                int tries = PlayerPrefs.GetInt(PrefTries, 0) + 1;
                PlayerPrefs.SetInt(PrefTries, tries >= 5 ? 0 : tries);
                if (tries >= 5) PlayerPrefs.SetString(PrefLockUntil, (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 600).ToString());
                PlayerPrefs.Save();
                return false;
            }
            PlayerPrefs.SetInt(PrefTries, 0);
            PlayerPrefs.SetString(PrefOn, Token);
            PlayerPrefs.SetInt(PrefProfile, 1);
            PlayerPrefs.Save();
            _on = 1;
            SwitchProfile();
            return true;
        }

        /// <summary>Hides the tools again and goes back to the real profile.</summary>
        public static void Lock()
        {
            PlayerPrefs.DeleteKey(PrefOn);
            PlayerPrefs.DeleteKey(PrefOverlay);
            PlayerPrefs.DeleteKey(PrefClock);
            PlayerPrefs.Save();
            _on = 0;
            PerfOverlay.Show(false);
            SwitchProfile();
        }

        /// <summary>Plays on the developer profile (true) or the real one.</summary>
        public static void UseDevProfile(bool dev)
        {
            PlayerPrefs.SetInt(PrefProfile, dev ? 1 : 0);
            PlayerPrefs.Save();
            SwitchProfile();
        }

        /// <summary>At start-up (and after any change): the profile and analytics file that go with the mode.</summary>
        public static void SwitchProfile()
        {
            if (AutoPlay.Requested) return; // autoplay has its own files
            if (Unlimited)
            {
                // Same name and tag as the real profile: nobody can tell it apart
                var real = LocalPlayer.Data;
                string name = real.Name;
                int disc = real.Discriminator;
                bool fresh = LocalPlayer.FileName != ProfileFile;
                LocalPlayer.UseFile(ProfileFile, fresh: false);
                Stats.UseFile(EventsFile, fresh: false);
                if (fresh || string.IsNullOrEmpty(LocalPlayer.Data.Name))
                {
                    LocalPlayer.Data.Name = name;
                    LocalPlayer.Data.Discriminator = disc;
                    LocalPlayer.Save();
                }
            }
            else
            {
                LocalPlayer.UseFile("player.json", fresh: false);
                Stats.UseFile("events.jsonl", fresh: false);
            }
            // The developer clock runs ahead on the developer profile only: the real profile keeps the true date
            LocalPlayer.ClockShift = Unlimited ? ClockDays * IronClash.Core.Economy.DailyRewards.SecondsPerDay : 0;
            LocalPlayer.Save(); // tops the wallet up and tells every screen
            PerfOverlay.Show(On && Overlay);
        }

        /// <summary>Days the developer profile's clock runs ahead (0 to <see cref="MaxClockDays"/>).</summary>
        public static int ClockDays => Mathf.Clamp(PlayerPrefs.GetInt(PrefClock, 0), 0, MaxClockDays);

        public const int MaxClockDays = 28;

        /// <summary>Moves the developer profile's clock a day on (to try a weekend event or tomorrow's rewards), or back to today.</summary>
        public static void SetClockDays(int days)
        {
            if (!Unlimited) return;
            PlayerPrefs.SetInt(PrefClock, Mathf.Clamp(days, 0, MaxClockDays));
            PlayerPrefs.Save();
            LocalPlayer.ClockShift = ClockDays * IronClash.Core.Economy.DailyRewards.SecondsPerDay;
            LocalPlayer.Save();
        }

        public static bool Overlay
        {
            get => PlayerPrefs.GetInt(PrefOverlay, 0) == 1;
            set { PlayerPrefs.SetInt(PrefOverlay, value ? 1 : 0); PlayerPrefs.Save(); PerfOverlay.Show(On && value); }
        }

        // The tools themselves (developer profile only)

        public static void FillWallet()
        {
            var b = LocalPlayer.Data.Balances;
            for (int i = 0; i < b.Length; i++) b[i] = Math.Max(b[i], i == (int)Currency.Coins ? 10_000_000 : 1_000_000);
            LocalPlayer.Save();
        }

        public static void OwnEverything()
        {
            var s = LocalPlayer.Data;
            foreach (var r in GameData.Robots)
                if (!LocalPlayer.Owns(r.Id)) LocalPlayer.GiveRobot(r.Id);
            s.NewRobots.Clear(); // no parade of "new robot" screens
            foreach (Tier t in Enum.GetValues(typeof(Tier)))
                foreach (var a in GameData.AllAddOns(t))
                    if (!s.AddOns.Exists(x => x.DefId == a.Id)) s.AddOns.Add(new AddOnInstance { InstanceId = "a_" + a.Id + "_" + s.NextItemId++, DefId = a.Id });
            LocalPlayer.Save();
        }

        public static void MaxUpgrades()
        {
            var s = LocalPlayer.Data;
            foreach (var r in s.Robots) r.Level = Upgrades.MaxLevel(r.Def.Tier);
            foreach (var a in s.AddOns)
            {
                try { a.Level = Upgrades.MaxLevel(GameData.AddOnById(a.DefId).Tier); }
                catch (KeyNotFoundException) { }
            }
            LocalPlayer.Save();
        }

        public static void RepairAll()
        {
            var s = LocalPlayer.Data;
            foreach (var r in s.Robots) r.Condition = 1f;
            foreach (var p in s.Parts) p.Wear = 0f;
            s.Repairs.Clear();
            LocalPlayer.Save();
        }

        // What went wrong: the last warnings, errors and exceptions, kept from start-up so they can be read once unlocked

        public struct LogLine { public string Time, Type, Text, Stack; }
        static readonly List<LogLine> _log = new List<LogLine>();
        public static IReadOnlyList<LogLine> Log => _log;
        public static int Errors { get; private set; }

        public static void StartLog()
        {
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        static void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            if (type != LogType.Warning) Errors++;
            if (_log.Count >= 60) _log.RemoveAt(0);
            _log.Add(new LogLine { Time = DateTime.Now.ToString("HH:mm:ss"), Type = type.ToString(), Text = text, Stack = type == LogType.Warning ? "" : stack });
        }

        public static string LogText()
        {
            var sb = new StringBuilder();
            sb.AppendLine(DeviceCheck.Report());
            foreach (var l in _log) sb.AppendLine($"[{l.Time}] {l.Type}: {l.Text}\n{l.Stack}");
            return sb.ToString();
        }
    }

    /// <summary>Frames a second, frame time and memory in the corner (developer tools).</summary>
    public sealed class PerfOverlay : MonoBehaviour
    {
        static PerfOverlay _it;
        float _fps, _worst, _resetIn;
        GUIStyle _style;

        public static void Show(bool on)
        {
            if (on && _it == null)
            {
                var go = new GameObject("PerfOverlay");
                DontDestroyOnLoad(go);
                _it = go.AddComponent<PerfOverlay>();
            }
            else if (!on && _it != null) { Destroy(_it.gameObject); _it = null; }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(dt, 1e-4f), 0.1f);
            _worst = Mathf.Max(_worst, dt);
            _resetIn -= dt;
            if (_resetIn <= 0f) { _resetIn = 2f; _worst = dt; }
        }

        void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { wordWrap = false, fontSize = Mathf.Max(14, Screen.height / 45), normal = { textColor = new Color(0.6f, 1f, 0.6f) } };
            long mem = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            string text = $"{_fps:0} fps  worst {_worst * 1000f:0} ms  {mem} MB  {GameSettings.GraphicsQuality}";
            var size = _style.CalcSize(new GUIContent(text));
            var r = new Rect(Screen.width * 0.5f - size.x * 0.5f, Screen.height - size.y - 6f, size.x + 12f, size.y + 4f);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 6f, r.y + 2f, size.x, size.y), text, _style);
        }
    }
}
