using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace IronClash.EditorTools
{
    /// <summary>
    /// Command-line builds:
    ///   Unity.exe -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidDevApk
    /// The dev APK is signed with Unity's debug key, which is fine for installing on your own phones.
    /// The release bundle (AAB) is signed with the same key for now: Google Play takes it only once it is signed with the
    /// upload key created in Phase 10. Tools/play_check.py checks it against Play's technical rules.
    /// </summary>
    public static class BuildScript
    {
        [MenuItem("Iron Clash/Build/Android Dev APK")]
        public static void AndroidDevApk()
        {
            // Left in place, the last APK is updated rather than written anew, and every changed file leaves a hole in it
            // (50 of 118 MB were empty space)
            const string last = "Library/Bee/Android/Prj/IL2CPP/Gradle/launcher/build/outputs";
            if (Directory.Exists(last)) Directory.Delete(last, true);
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, "Builds/Android/IronClash-dev.apk", BuildOptions.Development);
        }

        /// <summary>
        /// The APK to hand to friends (Builds/Android/IronClash-Friends.apk): built like the store version, so no
        /// "Development Build" mark, no on-screen error console, no development log, no autoplay or test screens, but a new
        /// player starts rich (250,000 coins, 5,000 Special Cash, plenty of materials) to buy and try everything.
        /// Signed with Unity's debug key, so it installs straight from the file. Not for Google Play.
        /// </summary>
        [MenuItem("Iron Clash/Build/Android Friends APK (playtest)")]
        public static void AndroidFriendsApk() => PlaytestApk("Builds/Android/IronClash-Friends.apk", "IRONCLASH_PLAYTEST");

        /// <summary>
        /// The owner's own APK (Builds/Android/IronClash-Admin.apk): the friends build plus every robot and add-on owned, a
        /// wallet that refills itself, Start over in Settings and the local match screen.
        /// </summary>
        [MenuItem("Iron Clash/Build/Android Admin APK")]
        public static void AndroidAdminApk() => PlaytestApk("Builds/Android/IronClash-Admin.apk", "IRONCLASH_PLAYTEST;IRONCLASH_ADMIN");

        static void PlaytestApk(string path, string defines)
        {
            const string last = "Library/Bee/Android/Prj/IL2CPP/Gradle/launcher/build/outputs";
            if (Directory.Exists(last)) Directory.Delete(last, true);
            EditorUserBuildSettings.buildAppBundle = false;
            var target = UnityEditor.Build.NamedBuildTarget.Android;
            string before = PlayerSettings.GetScriptingDefineSymbols(target);
            try
            {
                PlayerSettings.SetScriptingDefineSymbols(target, string.IsNullOrEmpty(before) ? defines : before + ";" + defines);
                Build(BuildTarget.Android, path, BuildOptions.None);
            }
            finally { PlayerSettings.SetScriptingDefineSymbols(target, before); } // the store build never carries them
        }

        /// <summary>What Google Play gets: no development tools, optimised code.</summary>
        [MenuItem("Iron Clash/Build/Android Release Bundle")]
        public static void AndroidRelease()
        {
            EditorUserBuildSettings.buildAppBundle = true;
            Build(BuildTarget.Android, "Builds/Android/IronClash-release.aab", BuildOptions.None);
            EditorUserBuildSettings.buildAppBundle = false;
        }

        /// <summary>The game as players get it, to try on this computer (store screenshots are captured from it).</summary>
        [MenuItem("Iron Clash/Build/Windows Release")]
        public static void WindowsRelease() =>
            Build(BuildTarget.StandaloneWindows64, "Builds/WindowsRelease/IronClash.exe", BuildOptions.None);

        [MenuItem("Iron Clash/Build/Windows Dev")]
        public static void WindowsDev() =>
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/IronClash.exe", BuildOptions.Development);

        static void Build(BuildTarget target, string path, BuildOptions options)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(EditorBuildSettings.scenes, s => s.path),
                locationPathName = path,
                target = target,
                options = options,
            });
            var summary = report.summary;
            Debug.Log($"[IronClash] Build {summary.result}: {path}, {summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime}");
            if (Application.isBatchMode && summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
