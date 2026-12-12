using System;
using System.IO;
using IronClash.Core.Analytics;
using UnityEngine;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// Records the analytics events (Core EventSchema) to a file on this device, for playtests: one JSON line each in
    /// events.jsonl beside the profile. Development builds only, and nothing is sent anywhere; a released game records
    /// nothing until the analytics service and the player's consent are in place. DotNet/StatsReport turns the files into
    /// a dashboard.
    /// </summary>
    public static class Stats
    {
        const long MaxBytes = 4 * 1024 * 1024;
        const long NewSessionAfter = 30 * 60;

        static string _file = "events.jsonl";
        static EventLog _log;
        static long _awaySince;

        static string FilePath => Path.Combine(Application.persistentDataPath, _file);

        /// <summary>Another file (autoplay runs never add to a tester's events).</summary>
        public static void UseFile(string file, bool fresh)
        {
            _file = file;
            if (fresh) Try(() => File.Delete(FilePath));
        }

        /// <summary>The game started, or came back after half an hour away.</summary>
        public static void BeginSession()
        {
            if (!Debug.isDebugBuild) return;
            bool first = !File.Exists(FilePath);
            _log = new EventLog(LocalPlayer.Now, () => LocalPlayer.Now, Write);
            _log.Refused += why => Debug.LogError("[Stats] Refused: " + why);
            Track("session_start", ("version", Application.version), ("quality", GameSettings.GraphicsQuality));
            if (first && !LocalPlayer.Data.TutorialDone) Track("first_open");
        }

        public static void Track(string name, params (string field, object value)[] data) => _log?.Track(name, data);

        public static void Away(bool away)
        {
            if (away) _awaySince = LocalPlayer.Now;
            else if (_awaySince > 0 && LocalPlayer.Now - _awaySince > NewSessionAfter) BeginSession();
        }

        /// <summary>Test builds, Start over: the old player's events are kept beside the new ones, as another player.</summary>
        public static void NewPlayer()
        {
            if (_log == null) return;
            Try(() => { if (File.Exists(FilePath)) File.Move(FilePath, Path.Combine(Application.persistentDataPath, $"{Path.GetFileNameWithoutExtension(_file)}-{LocalPlayer.Now}.jsonl")); });
            BeginSession();
        }

        /// <summary>Delete account: nothing recorded stays on the device.</summary>
        public static void Erase()
        {
            foreach (var f in Directory.GetFiles(Application.persistentDataPath, Path.GetFileNameWithoutExtension(_file) + "*.jsonl")) Try(() => File.Delete(f));
            if (_log != null) BeginSession();
        }

        static void Write(string line) => Try(() =>
        {
            var f = new FileInfo(FilePath);
            if (f.Exists && f.Length > MaxBytes) return;
            File.AppendAllText(FilePath, line + "\n");
        });

        static void Try(Action a)
        {
            try { a(); }
            catch (Exception e) { Debug.LogWarning("[Stats] " + e.Message); }
        }
    }
}
