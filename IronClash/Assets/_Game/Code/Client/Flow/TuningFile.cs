using System.IO;
using IronClash.Core.Data;
using UnityEngine;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// Balance numbers from tuning.txt beside the profile, read once when the game starts. Development builds only: it
    /// stands in for Remote Config, which will hand the same text to Tuning.Apply.
    /// </summary>
    public static class TuningFile
    {
        /// <summary>What is wrong with the file, or null. The built-in numbers are used then.</summary>
        public static string Problem { get; private set; }

        public static void Load(string path = null)
        {
            if (!Debug.isDebugBuild) return;
            path ??= Path.Combine(Application.persistentDataPath, "tuning.txt");
            if (!File.Exists(path)) return;
            try
            {
                Tuning.Apply(File.ReadAllText(path), out string problem);
                Problem = problem;
            }
            catch (IOException e) { Problem = e.Message; }
            if (Problem != null) Debug.LogWarning($"[Tuning] {path} ignored: {Problem}");
            else Debug.Log($"[Tuning] {Tuning.Changed} numbers changed, fights {Tuning.Fingerprint:x8}");
        }
    }
}
