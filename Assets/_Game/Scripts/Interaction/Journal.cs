using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>A note or inscription the player has collected.</summary>
    public sealed class NoteData
    {
        public string Title;
        public string Body;
        public NoteData(string title, string body) { Title = title; Body = body; }
    }

    /// <summary>
    /// The player's inventory screen (GDD §16, §18): collected Flamel notes and
    /// story fragments plus the lamp's oil. Tab opens the list, Up/Down pick a
    /// note; picking a note up opens it straight away. Time keeps running while
    /// it is open, as in Amnesia: reading in the dark is a risk.
    /// </summary>
    [DefaultExecutionOrder(1400)]
    public sealed class Journal : MonoBehaviour
    {
        static Journal _instance;

        public static Journal Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new GameObject("Journal").AddComponent<Journal>();
                return _instance;
            }
        }

        /// <summary>True while the inventory or a note page is on screen.</summary>
        public static bool IsOpen => _instance != null && _instance._open;

        public KeyCode toggleKey = KeyCode.Tab;

        readonly List<NoteData> _notes = new List<NoteData>();
        public IReadOnlyList<NoteData> Notes => _notes;

        bool _open;
        int _selected;
        int _openedFrame = -1;
        OilLamp _lamp;
        GUIStyle _title, _body, _item, _itemSel, _hint;
        Texture2D _bg;

        /// <summary>Add a note and open it.</summary>
        public void Add(NoteData note)
        {
            _notes.Add(note);
            _selected = _notes.Count - 1;
            _open = true;
            _openedFrame = Time.frameCount;
        }

        /// <summary>Add a note without opening the page (restoring a save).</summary>
        public void AddSilently(NoteData note)
        {
            _notes.Add(note);
            _selected = _notes.Count - 1;
        }

        public static bool HasInstance => _instance != null;

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Update()
        {
            if (!GameManager.IsPlaying) { _open = false; return; }
            if (Time.frameCount == _openedFrame) return; // same E press that picked it up

            if (Input.GetKeyDown(toggleKey)) _open = !_open;
            else if (_open && Input.GetKeyDown(KeyCode.E)) _open = false;

            if (_open && _notes.Count > 0)
            {
                if (Input.GetKeyDown(KeyCode.UpArrow)) _selected = Mathf.Max(0, _selected - 1);
                if (Input.GetKeyDown(KeyCode.DownArrow)) _selected = Mathf.Min(_notes.Count - 1, _selected + 1);
            }
        }

        void Styles()
        {
            if (_title != null) return;
            _bg = new Texture2D(1, 1);
            _bg.SetPixel(0, 0, new Color(0.05f, 0.04f, 0.03f, 0.93f));
            _bg.Apply();
            var gold = new Color(0.86f, 0.74f, 0.42f, 1f);
            var pale = new Color(0.88f, 0.86f, 0.80f, 1f);
            _title = new GUIStyle { fontSize = 28, fontStyle = FontStyle.Bold, wordWrap = true };
            _title.normal.textColor = gold;
            _body = new GUIStyle { fontSize = 20, wordWrap = true };
            _body.normal.textColor = pale;
            _item = new GUIStyle { fontSize = 18, wordWrap = true };
            _item.normal.textColor = new Color(0.6f, 0.58f, 0.52f, 1f);
            _itemSel = new GUIStyle(_item) { fontStyle = FontStyle.Bold };
            _itemSel.normal.textColor = gold;
            _hint = new GUIStyle { fontSize = 15, fontStyle = FontStyle.Italic };
            _hint.normal.textColor = new Color(0.6f, 0.58f, 0.52f, 1f);
        }

        void OnGUI()
        {
            if (!_open || !GameManager.IsPlaying) return;
            Styles();

            float w = Mathf.Min(1000f, Screen.width * 0.85f), h = Mathf.Min(620f, Screen.height * 0.8f);
            var panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.DrawTexture(panel, _bg);

            float listW = w * 0.32f;
            GUI.Label(new Rect(panel.x + 20f, panel.y + 16f, listW, 34f), "Inventario", _title);

            if (_lamp == null) _lamp = FindAnyObjectByType<OilLamp>();
            float y = panel.y + 60f;
            if (_lamp != null)
            {
                GUI.Label(new Rect(panel.x + 20f, y, listW, 24f), "Aceite de la lámpara: " + Mathf.RoundToInt(_lamp.Oil * 100f) + "%", _item);
                y += 34f;
            }

            for (int i = 0; i < _notes.Count; i++)
            {
                GUI.Label(new Rect(panel.x + 20f, y, listW - 10f, 44f), (i == _selected ? "> " : "  ") + _notes[i].Title,
                          i == _selected ? _itemSel : _item);
                y += 30f;
            }
            if (_notes.Count == 0)
                GUI.Label(new Rect(panel.x + 20f, y, listW - 10f, 44f), "(sin notas)", _item);

            var page = new Rect(panel.x + listW + 30f, panel.y + 16f, w - listW - 50f, h - 60f);
            if (_notes.Count > 0)
            {
                var n = _notes[Mathf.Clamp(_selected, 0, _notes.Count - 1)];
                GUI.Label(new Rect(page.x, page.y, page.width, 70f), n.Title, _title);
                GUI.Label(new Rect(page.x, page.y + 70f, page.width, page.height - 70f), n.Body, _body);
            }

            GUI.Label(new Rect(panel.x + 20f, panel.yMax - 32f, w - 40f, 24f),
                      "Tab / E: cerrar     Flechas: cambiar nota", _hint);
        }
    }
}
