#if UNITY_EDITOR
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Headless smoke test for the MVP game loop. Enters Play mode on the real
    /// Catacombs scene, lets it run a few frames, and asserts that the core
    /// systems came up and the state machine behaves — all from the CLI, no
    /// manual play required:
    ///
    ///   - GameManager exists and starts in MainMenu (autoStart off).
    ///   - Player, camera, lamp, Pursuer, sanity, crouch all present.
    ///   - StartGame() moves to Playing and locks the cursor / runs time.
    ///   - TriggerGameOver() and TriggerVictory() reach their states.
    ///   - No exceptions are logged during the run.
    ///
    ///   unity run . -- -executeMethod CatacombsDescent.EditorTools.MvpSmokeTest.Run
    ///
    /// Exits 0 on pass, non-zero on any failure (so CI / scripts can gate on it).
    /// </summary>
    public static class MvpSmokeTest
    {
        const string ScenePath = "Assets/_Game/Scenes/Catacombs.unity";
        static int _errorCount;
        static readonly System.Text.StringBuilder _report = new System.Text.StringBuilder();

        public static void Run()
        {
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Pump;
            // Load the scene in the editor, then enter play mode.
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            _driver = Driver();
            EditorApplication.EnterPlaymode();
        }

        static IEnumerator _driver;
        static void Pump()
        {
            if (_driver == null) return;
            try
            {
                if (!_driver.MoveNext())
                {
                    _driver = null;
                    EditorApplication.update -= Pump;
                }
            }
            catch (System.Exception e)
            {
                Fail("driver exception: " + e);
                Finish();
            }
        }

        static IEnumerator Driver()
        {
            // Wait until we're actually in play mode.
            int guard = 0;
            while (!Application.isPlaying && guard++ < 1000) yield return null;
            if (!Application.isPlaying) { Fail("never entered play mode"); Finish(); yield break; }

            // Let Awake/Start run and DescentDirector rebuild the levels.
            for (int i = 0; i < 120; i++) yield return null;

            // --- Presence checks ---
            var gm = GameManager.Instance;
            Check(gm != null, "GameManager.Instance present");
            if (gm != null)
                Check(gm.State == GameState.MainMenu, $"starts in MainMenu (got {gm.State})");

            var player = GameObject.FindWithTag("Player");
            Check(player != null, "Player present");
            Check(Object.FindObjectOfType<OilLamp>() != null, "OilLamp present");
            Check(Object.FindObjectOfType<Pursuer>() != null, "Pursuer present");
            Check(Object.FindObjectOfType<SanitySystem>() != null, "SanitySystem present");
            Check(Object.FindObjectOfType<CrouchHide>() != null, "CrouchHide present");
            Check(Object.FindObjectOfType<VictoryTrigger>() != null, "VictoryTrigger present");
            Check(Object.FindObjectOfType<GameUI>() != null, "GameUI present");

            var builder = Object.FindObjectOfType<CatacombsBuilder>();
            Check(builder != null, "CatacombsBuilder present");
            if (builder != null)
                Check(builder.Levels != null && builder.Levels.Count > 0,
                      $"levels rebuilt at runtime (count={builder?.Levels?.Count})");

            // --- State machine ---
            if (gm != null)
            {
                gm.StartGame();
                yield return null;
                Check(gm.State == GameState.Playing, $"StartGame -> Playing (got {gm.State})");
                Check(Mathf.Approximately(Time.timeScale, 1f), "time runs while Playing");

                // Let the survival/threat systems tick a few frames while playing.
                for (int i = 0; i < 30; i++) yield return null;

                var sanity = Object.FindObjectOfType<SanitySystem>();
                Check(sanity == null || sanity.Sanity > 0f, "sanity still positive after a few frames");

                gm.PauseGame();
                yield return null;
                Check(gm.State == GameState.Paused, $"PauseGame -> Paused (got {gm.State})");
                Check(Mathf.Approximately(Time.timeScale, 0f), "time frozen while Paused");

                gm.ResumeGame();
                yield return null;
                Check(gm.State == GameState.Playing, "ResumeGame -> Playing");

                gm.TriggerGameOver("smoke-test");
                yield return null;
                Check(gm.State == GameState.GameOver, $"TriggerGameOver -> GameOver (got {gm.State})");
                Check(gm.LastReason == "smoke-test", "LastReason carries the message");

                // Restart to Playing, then win.
                gm.StartGame();
                yield return null;
                gm.TriggerVictory();
                yield return null;
                Check(gm.State == GameState.Victory, $"TriggerVictory -> Victory (got {gm.State})");
            }

            Finish();
        }

        static void Finish()
        {
            Check(_errorCount == 0, $"no exceptions during run (errors={_errorCount})");
            bool pass = _passFailOnly;
            Debug.Log("[MvpSmokeTest] REPORT\n" + _report);
            Debug.Log(pass ? "[MvpSmokeTest] RESULT PASS" : "[MvpSmokeTest] RESULT FAIL");
            Application.logMessageReceived -= OnLog;
            EditorApplication.update -= Pump;
            // Exit after a tick so logs flush.
            EditorApplication.delayCall += () => EditorApplication.Exit(pass ? 0 : 1);
        }

        static bool _passFailOnly = true;
        static void Check(bool cond, string label)
        {
            _report.AppendLine((cond ? "  [PASS] " : "  [FAIL] ") + label);
            if (!cond) _passFailOnly = false;
        }

        static void Fail(string msg)
        {
            _report.AppendLine("  [FAIL] " + msg);
            _passFailOnly = false;
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error)
            {
                // Ignore the benign "reason" game-over log line.
                _errorCount++;
                _report.AppendLine("  [LOG " + type + "] " + condition);
            }
        }
    }
}
#endif
