#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Builds a standalone Windows player of the game from the CLI, so the game
    /// can be played without the editor:
    ///
    ///   unity run . -- -executeMethod CatacombsDescent.EditorTools.GameBuilder.BuildWindows
    ///
    /// Output goes to Build/Windows/CatacombsDescent.exe. Exits non-zero if the
    /// build fails so scripts can gate on it.
    /// </summary>
    public static class GameBuilder
    {
        public static void BuildWindows()
        {
            string[] scenes = { "Assets/_Game/Scenes/Catacombs.unity" };
            const string outDir = "Build/Windows";
            const string exe = outDir + "/CatacombsDescent.exe";

            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            var summary = report.summary;

            Debug.Log($"[GameBuilder] result={summary.result} " +
                      $"size={summary.totalSize} bytes errors={summary.totalErrors} " +
                      $"time={summary.totalTime}");

            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
#endif
