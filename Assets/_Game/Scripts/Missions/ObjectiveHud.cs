using System.Collections;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Minimal HUD for the missions (GDD §16): the current objective in small,
    /// faded type at the top left, and a level card ("Nivel 2 de 6 · ...") with
    /// the first objective whenever the player arrives in a new level. On the
    /// first level it also runs the tutorial: the entrance caves in, then the
    /// controls are shown one at a time.
    /// </summary>
    [DefaultExecutionOrder(2050)]
    public sealed class ObjectiveHud : MonoBehaviour
    {
        CatacombsBuilder _builder;
        int _shownLevel = -1;
        float _cardUntil;
        string _card;
        GUIStyle _small, _cardStyle;

        void Update()
        {
            if (!GameManager.IsPlaying) return;
            int level = Missions.CurrentLevel;
            if (level == _shownLevel) return;
            _shownLevel = level;
            if (_builder == null) _builder = FindAnyObjectByType<CatacombsBuilder>();
            if (_builder == null || level >= _builder.Levels.Count) return;

            var first = Missions.For(level).Current;
            _card = $"Nivel {level + 1} de {_builder.Levels.Count}\n<size=34><b>{LevelNames.Get(_builder.Levels[level].Zone)}</b></size>"
                    + (first != null ? $"\n\n{first.Label}" : "");
            _cardUntil = Time.time + 6f;
            if (level == 0) StartCoroutine(Tutorial());
        }

        IEnumerator Tutorial()
        {
            yield return new WaitForSeconds(1.2f);
            CameraFeel.Shake(0.9f);
            GameAudio.Rumble(1f);
            HudMessage.Show("Un estruendo detrás de ti. El túnel por donde entraste ya no existe.", 4f);
            string[] tips =
            {
                "F: encender o apagar la lámpara. El aceite se agota.",
                "E: examinar y recoger. Tab: diario con tus objetivos.",
                "Shift: correr (gasta aliento). C: agacharte y esconderte. Ctrl: gatear.",
                "La única salida es hacia el fondo.",
            };
            yield return new WaitForSeconds(6.5f);
            foreach (var tip in tips)
            {
                HudMessage.Show(tip, 4.5f);
                yield return new WaitForSeconds(5f);
            }
        }

        void OnGUI()
        {
            if (!GameManager.IsPlaying || Journal.IsOpen) return;
            if (_small == null)
            {
                _small = new GUIStyle { fontSize = 16, fontStyle = FontStyle.Italic, wordWrap = true };
                _small.normal.textColor = new Color(0.86f, 0.74f, 0.42f, 0.55f);
                _cardStyle = new GUIStyle { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
                _cardStyle.normal.textColor = new Color(0.88f, 0.86f, 0.8f, 1f);
            }

            var current = Missions.Current.Current;
            if (current != null) GUI.Label(new Rect(24f, 20f, 520f, 50f), "› " + current.Label, _small);

            if (Time.time < _cardUntil && _card != null)
            {
                float a = Mathf.Clamp01(_cardUntil - Time.time) * Mathf.Clamp01((6f - (_cardUntil - Time.time)) * 2f);
                var c = _cardStyle.normal.textColor;
                _cardStyle.normal.textColor = new Color(c.r, c.g, c.b, a);
                GUI.Label(new Rect(Screen.width * 0.2f, Screen.height * 0.18f, Screen.width * 0.6f, 200f), _card, _cardStyle);
                _cardStyle.normal.textColor = new Color(c.r, c.g, c.b, 1f);
            }
        }
    }
}
