using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatacombsDescent
{
    /// <summary>
    /// IMGUI front-end for the game's meta screens — Main Menu, Pause, Game Over
    /// and Victory. Draws straight from <see cref="GameManager.Instance"/>.State
    /// via OnGUI so it needs no Canvas, matching the project's IMGUI HUD style.
    /// Horror palette: a near-black veil, pale/gold lettering and big centered
    /// buttons. Degrades gracefully (draws nothing) when there is no GameManager.
    /// </summary>
    [DefaultExecutionOrder(2000)]
    public sealed class GameUI : MonoBehaviour
    {
        // Palette.
        static readonly Color VeilColor = new Color(0f, 0f, 0f, 0.82f);
        static readonly Color GoldColor = new Color(0.86f, 0.74f, 0.42f, 1f);
        static readonly Color PaleColor = new Color(0.88f, 0.86f, 0.80f, 1f);
        static readonly Color BloodColor = new Color(0.72f, 0.16f, 0.12f, 1f);
        static readonly Color ButtonBg = new Color(0.09f, 0.07f, 0.06f, 0.95f);
        static readonly Color ButtonHover = new Color(0.18f, 0.14f, 0.10f, 0.98f);

        Texture2D _veil, _btn, _btnHover;
        GUIStyle _title, _subtitle, _reason, _body, _button;
        bool _stylesReady;

        void Awake()
        {
            _veil = Solid(VeilColor);
            _btn = Solid(ButtonBg);
            _btnHover = Solid(ButtonHover);
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        void BuildStyles()
        {
            _title = new GUIStyle
            {
                fontSize = 54,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _title.normal.textColor = GoldColor;

            _subtitle = new GUIStyle
            {
                fontSize = 22,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _subtitle.normal.textColor = PaleColor;

            _reason = new GUIStyle
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _reason.normal.textColor = BloodColor;

            _body = new GUIStyle
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _body.normal.textColor = PaleColor;

            _button = new GUIStyle
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _button.normal.background = _btn;
            _button.normal.textColor = GoldColor;
            _button.hover.background = _btnHover;
            _button.hover.textColor = Color.white;
            _button.active.background = _btnHover;
            _button.active.textColor = Color.white;

            _stylesReady = true;
        }

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            // Only overlay on meta states; stay out of the way while playing.
            var state = gm.State;
            if (state == GameState.Playing) return;

            if (!_stylesReady) BuildStyles();

            // Full-screen darkening veil behind every menu.
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _veil);

            switch (state)
            {
                case GameState.MainMenu: DrawMainMenu(gm); break;
                case GameState.Paused:   DrawPaused(gm);   break;
                case GameState.GameOver: DrawGameOver(gm); break;
                case GameState.Victory:  DrawVictory(gm);  break;
            }
        }

        enum MenuPage { Main, NewGameSlots, ContinueSlots, Options, Shortcuts }
        MenuPage _page = MenuPage.Main;
        MenuPage _optionsReturn = MenuPage.Main;

        // Splash (GDD §17): shown once per session before the main menu.
        static bool _splashDone;
        float _splashStart = -1f;
        const float SplashSeconds = 4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSplash() => _splashDone = false;

        /// <summary>True while the splash screen is up (exposed for tests).</summary>
        public static bool SplashShowing { get; private set; }

        bool DrawSplash()
        {
            if (_splashDone) { SplashShowing = false; return false; }
            if (_splashStart < 0f) _splashStart = Time.unscaledTime;
            float t = Time.unscaledTime - _splashStart;
            var e = Event.current;
            if (t > SplashSeconds || (t > 0.5f && e != null && (e.type == EventType.KeyDown || e.type == EventType.MouseDown)))
            {
                _splashDone = true;
                SplashShowing = false;
                return false;
            }
            SplashShowing = true;
            float a = Mathf.Clamp01(Mathf.Min(t / 1f, (SplashSeconds - t) / 1f));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _veil);
            var prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            float cx = Screen.width * 0.5f;
            GUI.Label(new Rect(cx - 460f, Screen.height * 0.36f, 920f, 40f), "Cambar Solutions presenta", _subtitle);
            GUI.Label(new Rect(cx - 460f, Screen.height * 0.42f, 920f, 120f), "As Above, So Below", _title);
            GUI.Label(new Rect(cx - 460f, Screen.height * 0.58f, 920f, 40f), "La única forma de salir es hacia el fondo.", _subtitle);
            GUI.color = prev;
            return true;
        }

        void DrawOptions()
        {
            float cx = Screen.width * 0.5f;
            float y = Screen.height * 0.40f;
            const float w = 520f;

            GUI.Label(new Rect(cx - w * 0.5f, y, w, 30f), "Volumen: " + Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%", _body);
            y += 36f;
            float vol = GUI.HorizontalSlider(new Rect(cx - w * 0.5f, y, w, 20f), GameSettings.MasterVolume, 0f, 1f);
            if (!Mathf.Approximately(vol, GameSettings.MasterVolume)) GameSettings.MasterVolume = vol;
            y += 40f;

            GUI.Label(new Rect(cx - w * 0.5f, y, w, 30f), "Sensibilidad del ratón: " + GameSettings.MouseSensitivity.ToString("0.0"), _body);
            y += 36f;
            float sens = GUI.HorizontalSlider(new Rect(cx - w * 0.5f, y, w, 20f), GameSettings.MouseSensitivity, 0.3f, 6f);
            if (!Mathf.Approximately(sens, GameSettings.MouseSensitivity))
            {
                GameSettings.MouseSensitivity = sens;
                foreach (var p in FindObjectsByType<CreativePlayer>(FindObjectsSortMode.None)) p.lookSensitivity = sens;
            }
            y += 50f;

            if (WideButton(cx, ref y, "MUERTE PERMANENTE EN DESCENSO: " + (GameSettings.Permadeath ? "SÍ" : "NO")))
                GameSettings.Permadeath = !GameSettings.Permadeath;
            if (Button(cx, ref y, "VOLVER")) { PlayerPrefs.Save(); _page = _optionsReturn; }
        }

        void DrawMainMenu(GameManager gm)
        {
            if (DrawSplash()) return;
            float cx = Screen.width * 0.5f;

            GUI.Label(new Rect(cx - 460f, Screen.height * 0.18f, 920f, 160f),
                "As Above, So Below: Descenso", _title);
            GUI.Label(new Rect(cx - 460f, Screen.height * 0.18f + 150f, 920f, 40f),
                "lo que esta arriba es como lo que esta abajo", _subtitle);

            float y = Screen.height * 0.50f;
            switch (_page)
            {
                case MenuPage.Main:
                    if (Button(cx, ref y, "NUEVA PARTIDA")) _page = MenuPage.NewGameSlots;
                    if (SaveSystem.AnyExists() && Button(cx, ref y, "CONTINUAR")) _page = MenuPage.ContinueSlots;
                    if (Button(cx, ref y, "ATAJOS")) _page = MenuPage.Shortcuts;
                    if (Button(cx, ref y, "OPCIONES")) { _optionsReturn = MenuPage.Main; _page = MenuPage.Options; }
                    if (Button(cx, ref y, "SALIR")) Quit();
                    break;

                case MenuPage.Shortcuts:
                    DrawShortcuts(cx);
                    break;

                case MenuPage.Options:
                    DrawOptions();
                    break;

                case MenuPage.NewGameSlots:
                case MenuPage.ContinueSlots:
                    bool isNew = _page == MenuPage.NewGameSlots;
                    if (isNew)
                    {
                        y -= 60f;
                        if (WideButton(cx, ref y, "DIFICULTAD: " + GameSettings.Label(GameSettings.Current)))
                            GameSettings.Current = (Difficulty)(((int)GameSettings.Current + 1) % 3);
                        if (WideButton(cx, ref y, GameSettings.RandomMap ? "MAPA: ALEATORIO (NUEVO EN CADA PARTIDA)" : $"MAPA: FIJO (SEMILLA {GameSettings.FixedSeed})"))
                            GameSettings.RandomMap = !GameSettings.RandomMap;
                        y += 50f;
                    }
                    GUI.Label(new Rect(cx - 460f, y - 50f, 920f, 40f),
                        isNew ? "Elige una ranura (se sobrescribe si ya tiene partida)" : "Elige la partida a continuar", _body);
                    for (int s = 0; s < SaveSystem.SlotCount; s++)
                    {
                        var data = SaveSystem.Load(s);
                        string label = data == null
                            ? $"RANURA {s + 1}: VACIA"
                            : $"RANURA {s + 1}: {data.zoneName}  [{GameSettings.Label((Difficulty)data.difficulty)}]  ({data.savedAt})";
                        bool enabled = isNew || data != null;
                        GUI.enabled = enabled;
                        if (WideButton(cx, ref y, label) && enabled)
                        {
                            if (isNew) StartNewGame(s);
                            else ContinueFrom(s, data);
                        }
                        GUI.enabled = true;
                    }
                    if (Button(cx, ref y, "VOLVER")) _page = MenuPage.Main;
                    break;
            }
        }

        /// <summary>
        /// ATAJOS: start directly at any level (for demos and the project defence).
        /// Runs in a hidden slot so real saves are never overwritten; in these runs
        /// the pause menu offers SALTAR NIVEL.
        /// </summary>
        void DrawShortcuts(float cx)
        {
            var builder = FindAnyObjectByType<CatacombsBuilder>();
            int count = builder != null ? builder.Levels.Count : 0;
            float y = Screen.height * 0.37f;
            for (int i = 0; i < count; i++)
                if (WideButton(cx, ref y, $"NIVEL {i + 1}: {LevelNames.Get(builder.Levels[i].Zone).ToUpper()}"))
                    StartAtLevel(builder, i);
            if (Button(cx, ref y, "VOLVER")) _page = MenuPage.Main;
            GUI.Label(new Rect(cx - 460f, y, 920f, 40f),
                "Modo demostración: no toca tus partidas. En pausa podrás saltar al siguiente nivel.", _body);
        }

        static void StartAtLevel(CatacombsBuilder builder, int level)
        {
            var data = new SaveData
            {
                level = level,
                difficulty = (int)GameSettings.Current,
                seed = GameSettings.NewRunSeed(),
                zoneName = LevelNames.Get(builder.Levels[level].Zone)
            };
            SaveSystem.Save(SaveSystem.DemoSlot, data);
            CheckpointSystem.Clear(SaveSystem.DemoSlot);
            ContinueFrom(SaveSystem.DemoSlot, data);
        }

        /// <summary>Demo shortcut: finish this level and go down, or end the game on the last one.</summary>
        static void SkipLevel(GameManager gm)
        {
            var builder = FindAnyObjectByType<CatacombsBuilder>();
            var player = GameObject.FindWithTag("Player");
            if (builder == null || player == null) return;
            int level = Missions.CurrentLevel;
            gm.ResumeGame();
            if (level + 1 < builder.Levels.Count) DescentHatch.GoDown(builder, level, player.transform);
            else gm.TriggerVictory();
        }

        bool WideButton(float centerX, ref float y, string label)
        {
            const float w = 640f, h = 56f, gap = 14f;
            var rect = new Rect(centerX - w * 0.5f, y, w, h);
            y += h + gap;
            return GUI.Button(rect, label, _button);
        }

        void DrawPaused(GameManager gm)
        {
            float cx = Screen.width * 0.5f;

            GUI.Label(new Rect(cx - 460f, Screen.height * 0.26f, 920f, 120f), "PAUSA", _title);
            var seedOf = FindAnyObjectByType<CatacombsBuilder>();
            if (seedOf != null)
                GUI.Label(new Rect(cx - 460f, Screen.height * 0.26f + 110f, 920f, 30f), "Semilla del mapa: " + seedOf.seed, _body);

            float y = Screen.height * 0.50f;
            if (_page == MenuPage.Options) { DrawOptions(); return; }
            if (Button(cx, ref y, "REANUDAR")) gm.ResumeGame();
            if (SaveSystem.IsDemo && Button(cx, ref y, IsLastLevel() ? "IR AL FINAL" : "SALTAR NIVEL")) SkipLevel(gm);
            if (Button(cx, ref y, "REINICIAR NIVEL"))
            {
                if (SaveSystem.Exists(SaveSystem.ActiveSlot)) ContinueFrom(SaveSystem.ActiveSlot, SaveSystem.Load(SaveSystem.ActiveSlot));
                else StartNewGame(SaveSystem.ActiveSlot);
            }
            if (Button(cx, ref y, "OPCIONES")) { _optionsReturn = MenuPage.Main; _page = MenuPage.Options; }
            if (Button(cx, ref y, "SALIR AL MENU")) RestartToMenu(gm);
        }

        static bool IsLastLevel()
        {
            var builder = FindAnyObjectByType<CatacombsBuilder>();
            return builder != null && Missions.CurrentLevel >= builder.Levels.Count - 1;
        }

        void DrawGameOver(GameManager gm)
        {
            float cx = Screen.width * 0.5f;

            GUI.Label(new Rect(cx - 460f, Screen.height * 0.22f, 920f, 120f), "HAS CAIDO", _title);

            string reason = string.IsNullOrEmpty(gm.LastReason)
                ? "La oscuridad te reclamo."
                : gm.LastReason;
            GUI.Label(new Rect(cx - 460f, Screen.height * 0.38f, 920f, 100f), reason, _reason);

            float y = Screen.height * 0.58f;
            if (SaveSystem.Exists(SaveSystem.ActiveSlot))
            {
                if (Button(cx, ref y, "VOLVER AL CHECKPOINT"))
                    ContinueFrom(SaveSystem.ActiveSlot, SaveSystem.Load(SaveSystem.ActiveSlot));
            }
            else if (Button(cx, ref y, "REINTENTAR")) StartNewGame(SaveSystem.ActiveSlot);
            if (Button(cx, ref y, "MENU")) RestartToMenu(gm);
        }

        void DrawVictory(GameManager gm)
        {
            float cx = Screen.width * 0.5f;

            GUI.Label(new Rect(cx - 460f, Screen.height * 0.20f, 920f, 120f), "LA PIEDRA", _title);
            GUI.Label(new Rect(cx - 460f, Screen.height * 0.36f, 920f, 160f),
                "Miraste tu reflejo y aceptaste lo que viste.\n" +
                "La Piedra no era oro: era perdon.\n" +
                "Por primera vez, el camino lleva hacia arriba.", _body);

            float y = Screen.height * 0.62f;
            if (Button(cx, ref y, "MENU")) RestartToMenu(gm);
        }

        /// <summary>Draws a big centered button and advances the running Y cursor.</summary>
        bool Button(float centerX, ref float y, string label)
        {
            const float w = 360f, h = 64f, gap = 20f;
            var rect = new Rect(centerX - w * 0.5f, y, w, h);
            y += h + gap;
            return GUI.Button(rect, label, _button);
        }

        /// <summary>Fresh run in <paramref name="slot"/>: writes the level-0 checkpoint, reloads, plays.</summary>
        static void StartNewGame(int slot)
        {
            CheckpointSystem.Clear(slot);
            SaveSystem.ActiveSlot = slot;
            int seed = GameSettings.NewRunSeed();
            CatacombsBuilder.NextRunSeed = seed;
            SaveSystem.Save(slot, new SaveData
            {
                level = 0,
                difficulty = (int)GameSettings.Current,
                seed = seed,
                zoneName = LevelNames.Get(Generation.ZoneKind.UpperCatacombs)
            });
            SaveSystem.Pending = null;
            ReloadAndPlay();
        }

        /// <summary>Resume <paramref name="slot"/> from its checkpoint.</summary>
        static void ContinueFrom(int slot, SaveData data)
        {
            SaveSystem.ActiveSlot = slot;
            SaveSystem.Pending = data;
            ReloadAndPlay();
        }

        /// <summary>Reload the scene; the new GameManager starts Playing.</summary>
        static void ReloadAndPlay()
        {
            GameManager.StartRequested = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Reload the active scene and leave the player on the main menu.</summary>
        static void RestartToMenu(GameManager gm)
        {
            int activeScene = SceneManager.GetActiveScene().buildIndex;
            SceneManager.LoadScene(activeScene);
            // A freshly loaded scene defaults its GameManager to MainMenu, so no
            // extra call is needed here.
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
