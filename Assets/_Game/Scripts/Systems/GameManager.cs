using System;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>The high-level states the run can be in.</summary>
    public enum GameState
    {
        MainMenu,
        Playing,
        Paused,
        GameOver,
        Victory
    }

    /// <summary>
    /// Owns the overall game loop for the descent: a single always-present
    /// singleton that tracks the current <see cref="GameState"/>, raises
    /// <see cref="OnStateChanged"/> when it moves between states, and enforces the
    /// side effects each state needs — the cursor is locked and time runs while
    /// Playing, and frozen/unlocked while Paused, GameOver or Victory.
    ///
    /// Decoupled from the rest of the scene: other systems reach it through
    /// <see cref="Instance"/> and call <see cref="TriggerGameOver(string)"/> /
    /// <see cref="TriggerVictory"/> rather than being wired up in the inspector.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        /// <summary>The live singleton, or null before one has awoken.</summary>
        public static GameManager Instance { get; private set; }

        /// <summary>
        /// True only while a run is actively being played. Other systems (player
        /// controller, enemy, sanity) gate their per-frame logic on this so they
        /// stay inert on menus, pause, game-over and victory. Safe before the
        /// singleton exists (returns false).
        /// </summary>
        public static bool IsPlaying => Instance != null && Instance.State == GameState.Playing;

        /// <summary>
        /// Raised every time the state changes, carrying the new state. Listeners
        /// (HUD, menus, audio) subscribe to react without polling.
        /// </summary>
        public static event Action<GameState> OnStateChanged;

        [Header("Startup")]
        [Tooltip("Begin in Playing immediately instead of waiting on a menu. " +
                 "The MVP scene has no main menu, so this defaults to true.")]
        public bool autoStart = true;

        /// <summary>The current game state.</summary>
        public GameState State { get; private set; } = GameState.MainMenu;

        /// <summary>Human-readable reason the last game-over fired (for UI).</summary>
        public string LastGameOverReason { get; private set; } = string.Empty;

        /// <summary>Alias of <see cref="LastGameOverReason"/> used by the UI.</summary>
        public string LastReason => LastGameOverReason;

        void Awake()
        {
            // Enforce a single instance; a second one (e.g. from an additive scene
            // reload) removes itself so Instance always points at the original.
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Start()
        {
            if (StartRequested || autoStart) { StartRequested = false; StartGame(); }
            else SetState(GameState.MainMenu);
        }

        /// <summary>
        /// Set before reloading the scene to begin Playing as soon as the new
        /// GameManager starts (New game / Continue / Retry). Static because the
        /// instance that sets it is destroyed by the reload.
        /// </summary>
        public static bool StartRequested { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => StartRequested = false;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Toggle pause with Escape while Playing/Paused. Kept here so pause works
        /// even if no menu UI is listening. Uses legacy input per project style.
        /// </summary>
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (State == GameState.Playing) PauseGame();
                else if (State == GameState.Paused) ResumeGame();
            }
        }

        // -------------------------------------------------------------------
        // Public API
        // -------------------------------------------------------------------

        /// <summary>Begin (or restart) active play: time runs, cursor is locked.</summary>
        public void StartGame() => SetState(GameState.Playing);

        /// <summary>Freeze the game and free the cursor. No-op unless Playing.</summary>
        public void PauseGame()
        {
            if (State != GameState.Playing) return;
            SetState(GameState.Paused);
        }

        /// <summary>Resume from a pause. No-op unless currently Paused.</summary>
        public void ResumeGame()
        {
            if (State != GameState.Paused) return;
            SetState(GameState.Playing);
        }

        /// <summary>
        /// End the run in failure. <paramref name="reason"/> is stored for the UI
        /// to show (e.g. "The dark took you."). Idempotent once over.
        /// </summary>
        public void TriggerGameOver(string reason)
        {
            if (State == GameState.GameOver) return;
            LastGameOverReason = reason ?? string.Empty;
            Debug.Log("[GameManager] Game over: " + LastGameOverReason);
            SetState(GameState.GameOver);
        }

        /// <summary>
        /// End the run in success — the player reached the bottom. Idempotent;
        /// also wins out over a pause but is ignored if already over.
        /// </summary>
        public void TriggerVictory()
        {
            if (State == GameState.Victory || State == GameState.GameOver) return;
            Debug.Log("[GameManager] Victory — you reached the bottom.");
            SetState(GameState.Victory);
        }

        // -------------------------------------------------------------------
        // State machine
        // -------------------------------------------------------------------

        void SetState(GameState next)
        {
            State = next;
            ApplySideEffects(next);
            OnStateChanged?.Invoke(next);
        }

        /// <summary>
        /// Apply the time scale and cursor rules for a state. Playing is the only
        /// state that runs time and captures the cursor; every terminal/paused
        /// state freezes time and frees the cursor so menus are usable.
        /// </summary>
        static void ApplySideEffects(GameState state)
        {
            bool running = state == GameState.Playing;

            Time.timeScale = running ? 1f : 0f;
            Cursor.lockState = running ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !running;
        }
    }
}
