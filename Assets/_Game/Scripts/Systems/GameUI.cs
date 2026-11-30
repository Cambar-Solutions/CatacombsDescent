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

        enum MenuPage { Main, NewGameSlots, ContinueSlots }
        MenuPage _page = MenuPage.Main;

        void DrawMainMenu(GameManager gm)
        {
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
                    if (Button(cx, ref y, "SALIR")) Quit();
                    break;

                case MenuPage.NewGameSlots:
                case MenuPage.ContinueSlots:
                    bool isNew = _page == MenuPage.NewGameSlots;
                    GUI.Label(new Rect(cx - 460f, y - 50f, 920f, 40f),
                        isNew ? "Elige una ranura (se sobrescribe si ya tiene partida)" : "Elige la partida a continuar", _body);
                    for (int s = 0; s < SaveSystem.SlotCount; s++)
                    {
                        var data = SaveSystem.Load(s);
                        string label = data == null
                            ? $"RANURA {s + 1}: VACIA"
                            : $"RANURA {s + 1}: {data.zoneName}  ({data.savedAt})";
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

            float y = Screen.height * 0.50f;
            if (Button(cx, ref y, "REANUDAR")) gm.ResumeGame();
            if (Button(cx, ref y, "SALIR AL MENU")) RestartToMenu(gm);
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
            SaveSystem.ActiveSlot = slot;
            SaveSystem.Save(slot, new SaveData
            {
                level = 0,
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
