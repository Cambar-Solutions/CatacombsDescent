using System.Collections;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Scene-lifetime helper for short on-screen messages and full-screen fades.
    /// Created on first use, so nothing has to be wired in the scene. It also
    /// hosts coroutines that must outlive the object that started them (a hatch
    /// can be destroyed when the level it sits in regenerates mid-descent).
    /// </summary>
    [DefaultExecutionOrder(2100)]
    public sealed class HudMessage : MonoBehaviour
    {
        static HudMessage _instance;

        static HudMessage Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new GameObject("HudMessage").AddComponent<HudMessage>();
                return _instance;
            }
        }

        string _text;
        float _until;
        float _fade;
        Texture2D _black;
        GUIStyle _style;

        /// <summary>Show <paramref name="text"/> at the bottom of the screen.</summary>
        public static void Show(string text, float seconds = 4f)
        {
            var i = Instance;
            i._text = text;
            i._until = Time.unscaledTime + seconds;
        }

        /// <summary>0 = clear, 1 = fully black.</summary>
        public static float Fade
        {
            get => _instance != null ? _instance._fade : 0f;
            set => Instance._fade = Mathf.Clamp01(value);
        }

        /// <summary>Run a coroutine on this persistent host.</summary>
        public static Coroutine Run(IEnumerator routine) => Instance.StartCoroutine(routine);

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void OnGUI()
        {
            if (_fade > 0.001f)
            {
                if (_black == null)
                {
                    _black = new Texture2D(1, 1);
                    _black.SetPixel(0, 0, Color.black);
                    _black.Apply();
                }
                var prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, _fade);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _black);
                GUI.color = prev;
            }

            if (string.IsNullOrEmpty(_text) || Time.unscaledTime > _until) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;
            if (_style == null)
            {
                _style = new GUIStyle { fontSize = 22, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
                _style.normal.textColor = new Color(0.88f, 0.86f, 0.80f, 1f);
            }
            float a = Mathf.Clamp01(_until - Time.unscaledTime); // fade out in the last second
            var c = _style.normal.textColor;
            _style.normal.textColor = new Color(c.r, c.g, c.b, a);
            GUI.Label(new Rect(Screen.width * 0.15f, Screen.height * 0.78f, Screen.width * 0.7f, 80f), _text, _style);
            _style.normal.textColor = new Color(c.r, c.g, c.b, 1f);
        }
    }
}
