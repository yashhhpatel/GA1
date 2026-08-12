using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PuzzleGame.Editor.Setup
{
    /// <summary>
    /// Player builds driven from the command line, so "does it build" has an answer that does not depend
    /// on anyone's local editor state.
    /// <para>
    /// A compile pass proves the scripts are valid; a player build additionally proves the scenes are
    /// registered, the assets they reference resolve, and nothing in the project fails the stricter
    /// checks the build pipeline applies. Those are different failures, and only the second kind reaches
    /// a device.
    /// </para>
    /// </summary>
    public static class BuildTools
    {
        private const string DefaultWindowsOutput = "Builds/Windows/PuzzleGame.exe";
        private const string DefaultAndroidOutput = "Builds/Android/PuzzleGame.apk";

        /// <summary>
        /// Builds a Windows player. Used as the fast verification build — it needs no mobile SDK and no
        /// IL2CPP toolchain, so it can run anywhere the editor runs.
        /// </summary>
        [MenuItem("Tools/PuzzleGame/Build/Windows", priority = 40)]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, DefaultWindowsOutput);

        /// <summary>Builds an Android APK using the shipping settings applied by the setup wizard.</summary>
        [MenuItem("Tools/PuzzleGame/Build/Android", priority = 41)]
        public static void BuildAndroid() => Build(BuildTarget.Android, DefaultAndroidOutput);

        private static void Build(BuildTarget target, string outputPath)
        {
            string[] scenes = EnabledScenePaths();

            if (scenes.Length == 0)
            {
                Debug.LogError("[Build] No enabled scenes in Build Settings. " +
                               "Run Tools > PuzzleGame > Project Setup Wizard first.");
                EditorApplication.Exit(1);
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = target,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Build] {target} succeeded: {summary.totalSize / 1024 / 1024} MB in " +
                          $"{summary.totalTime.TotalSeconds:F1}s -> {outputPath}");
                return;
            }

            // Surface the actual errors. A bare "build failed" in CI output costs more time than the
            // build itself.
            foreach (string message in ErrorMessages(report))
            {
                Debug.LogError($"[Build] {message}");
            }

            Debug.LogError($"[Build] {target} failed with {summary.totalErrors} error(s).");

            // Non-zero exit so a command-line invocation fails loudly rather than reporting success.
            EditorApplication.Exit(1);
        }

        private static string[] EnabledScenePaths()
            => EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

        private static IEnumerable<string> ErrorMessages(BuildReport report)
        {
            foreach (BuildStep step in report.steps)
            {
                foreach (BuildStepMessage message in step.messages)
                {
                    if (message.type is LogType.Error or LogType.Exception or LogType.Assert)
                    {
                        yield return $"{step.name}: {message.content}";
                    }
                }
            }
        }
    }
}
