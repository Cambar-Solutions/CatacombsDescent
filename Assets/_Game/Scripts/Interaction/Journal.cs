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
    /// The diary (Tab): three pages, switched with the left/right arrows.
    ///   Objetivos: "Nivel 2 de 6", the level's mission list with ticks.
    ///   Objetos:   mission items carried and the lamp's oil.
    ///   Notas:     collected notes and relics (Up/Down to pick one).
    /// Picking up a note opens it straight away. Time keeps running while it is
    /// open, as in Amnesia: reading in the dark is a risk.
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
        readonly List<string> _items = new List<string>();
        public IReadOnlyList<NoteData> Notes => _notes;
        public IReadOnlyList<string> Items => _items;

        enum Page { Objectives, Items, Notes }
        static readonly string[] PageNames = { "Objetivos", "Objetos", "Notas" };
        Page _page = Page.Objectives;

        bool _open;
        int _selected;
        int _openedFrame = -1;
        OilLamp _lamp;
        CatacombsBuilder _builder;
        GUIStyle _title, _body, _item, _itemSel, _hint, _done;
        Texture2D _bg;

        /// <summary>Add a note and open it.</summary>
        public void Add(NoteData note)
        {
            _notes.Add(note);
            _selected = _notes.Count - 1;
            _page = Page.Notes;
            _open = true;
            _openedFrame = Time.frameCount;
        }

        /// <summary>Add a note without opening the page (restoring a save).</summary>
        public void AddSilently(NoteData note)
        {
            _notes.Add(note);
            _selected = _notes.Count - 1;
        }

        /// <summary>Carry a mission item (listed on the Objects page).</summary>
        public void AddItem(string name) => _items.Add(name);

        public static bool HasInstance => _instance != null;

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Update()
        {
            if (!GameManager.IsPlaying) { _open = false; return; }
            if (Time.frameCount == _openedFrame) return; // same E press that picked it up

            if (Input.GetKeyDown(toggleKey)) { _open = !_open; if (_open && _openedFrame != Time.frameCount) _page = Page.Objectives; }
            else if (_open && Input.GetKeyDown(KeyCode.E)) _open = false;
            if (!_open) return;

            if (Input.GetKeyDown(KeyCode.RightArrow)) _page = (Page)(((int)_page + 1) % 3);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) _page = (Page)(((int)_page + 2) % 3);
            if (_page == Page.Notes && _notes.Count > 0)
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
            _body = new GUIStyle { fontSize = 20, wordWrap = true, richText = true };
            _body.normal.textColor = pale;
            _item = new GUIStyle { fontSize = 18, wordWrap = true };
            _item.normal.textColor = new Color(0.6f, 0.58f, 0.52f, 1f);
            _itemSel = new GUIStyle(_item) { fontStyle = FontStyle.Bold };
            _itemSel.normal.textColor = gold;
            _done = new GUIStyle(_item) { fontStyle = FontStyle.Italic };
            _done.normal.textColor = new Color(0.45f, 0.43f, 0.38f, 1f);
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

            // Tabs.
            float tx = panel.x + 20f;
            for (int i = 0; i < PageNames.Length; i++)
            {
                GUI.Label(new Rect(tx, panel.y + 16f, 200f, 34f), PageNames[i], i == (int)_page ? _title : _item);
                tx += 200f;
            }
            var body = new Rect(panel.x + 20f, panel.y + 70f, w - 40f, h - 110f);
            switch (_page)
            {
                case Page.Objectives: DrawObjectives(body); break;
                case Page.Items: DrawItems(body); break;
                case Page.Notes: DrawNotes(body); break;
            }

            GUI.Label(new Rect(panel.x + 20f, panel.yMax - 32f, w - 40f, 24f),
                      "Tab / E: cerrar     ← →: cambiar página" + (_page == Page.Notes ? "     ↑ ↓: cambiar nota" : ""), _hint);
        }

        void DrawObjectives(Rect r)
        {
            if (_builder == null) _builder = FindAnyObjectByType<CatacombsBuilder>();
            int level = Missions.CurrentLevel;
            int total = _builder != null ? _builder.Levels.Count : 6;
            string zone = _builder != null && level < _builder.Levels.Count ? LevelNames.Get(_builder.Levels[level].Zone) : "";
            GUI.Label(new Rect(r.x, r.y, r.width, 30f), $"Nivel {level + 1} de {total}: {zone}", _itemSel);

            float y = r.y + 46f;
            var current = Missions.Current.Current;
            foreach (var o in Missions.Current.Objectives)
            {
                string mark = o.Done ? "[x]" : o == current ? "[>]" : "[ ]";
                GUI.Label(new Rect(r.x, y, r.width, 40f), $"{mark}  {o.Label}", o.Done ? _done : o == current ? _itemSel : _item);
                y += 34f;
            }
            if (Missions.Current.Objectives.Count == 0)
                GUI.Label(new Rect(r.x, y, r.width, 30f), "La única salida es hacia el fondo.", _item);
        }

        void DrawItems(Rect r)
        {
            if (_lamp == null) _lamp = FindAnyObjectByType<OilLamp>();
            float y = r.y;
            if (_lamp != null)
            {
                GUI.Label(new Rect(r.x, y, r.width, 26f), "Lámpara de aceite: " + Mathf.RoundToInt(_lamp.Oil * 100f) + "%", _itemSel);
                y += 40f;
            }
            if (_items.Count == 0) GUI.Label(new Rect(r.x, y, r.width, 26f), "(no llevas nada más)", _item);
            foreach (var it in _items)
            {
                GUI.Label(new Rect(r.x, y, r.width, 26f), "· " + it, _item);
                y += 30f;
            }
        }

        void DrawNotes(Rect r)
        {
            float listW = r.width * 0.34f, y = r.y;
            for (int i = 0; i < _notes.Count; i++)
            {
                GUI.Label(new Rect(r.x, y, listW - 10f, 44f), (i == _selected ? "> " : "  ") + _notes[i].Title,
                          i == _selected ? _itemSel : _item);
                y += 30f;
            }
            if (_notes.Count == 0) { GUI.Label(new Rect(r.x, y, listW - 10f, 44f), "(sin notas)", _item); return; }

            var n = _notes[Mathf.Clamp(_selected, 0, _notes.Count - 1)];
            var page = new Rect(r.x + listW + 10f, r.y, r.width - listW - 10f, r.height);
            GUI.Label(new Rect(page.x, page.y, page.width, 70f), n.Title, _title);
            GUI.Label(new Rect(page.x, page.y + 70f, page.width, page.height - 70f), n.Body, _body);
        }
    }
}
