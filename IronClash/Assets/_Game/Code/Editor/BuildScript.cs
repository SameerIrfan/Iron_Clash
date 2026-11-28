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
    /// Release bundles (AAB) need the upload key created in Phase 10.
    /// </summary>
    public static class BuildScript
    {
        [MenuItem("Iron Clash/Build/Android Dev APK")]
        public static void AndroidDevApk()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, "Builds/Android/IronClash-dev.apk", BuildOptions.Development);
        }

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
