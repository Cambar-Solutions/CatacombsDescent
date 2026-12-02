using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Iron portcullis on a maze gate cell (gate k joins zone k and zone k+1).
    /// Closed, it blocks the corridor; <see cref="Open"/> raises it into the
    /// ceiling. Once the player has crossed into the next zone it slams shut
    /// behind them: inside a level there is no way back either.
    /// </summary>
    public sealed class IronGate : Interactable
    {
        public CatacombsBuilder builder;
        public int levelIndex;
        public int gateIndex;
        public Vector2Int cell;
        [TextArea] public string lockedHint = "Una reja de hierro oxidado. No cede.";

        public bool IsOpen { get; private set; }
        public bool Sealed { get; private set; }

        Transform _bars;
        NavMeshObstacle _block; // the dead cannot path through a closed gate either
        float _raise;
        Transform _player;
        DescentDirector _descent;
        float _poll;

        public override string Prompt => "Examinar reja";
        public override bool CanInteract => !IsOpen;
        public override void Interact(PlayerInteractor who) => HudMessage.Show(lockedHint, 5f);

        public void Open(bool instant = false)
        {
            if (IsOpen || Sealed) return;
            IsOpen = true;
            _block.enabled = false;
            if (instant) _bars.localPosition = Vector3.up * _raise;
            else
            {
                StartCoroutine(Move(_raise, 2.2f));
                GameAudio.At(SoundBank.Gate, transform.position + Vector3.up, 1f);
                CameraFeel.Shake(0.25f);
                GameAudio.Rumble(0.5f);
            }
        }

        void Slam()
        {
            Sealed = true;
            IsOpen = false;
            _block.enabled = true;
            Noise.Emit(transform.position, 18f);
            StartCoroutine(Move(0f, 0.18f));
            CameraFeel.Shake(0.7f);
            GameAudio.Rumble(1f);
            GameAudio.At(SoundBank.Gate, transform.position + Vector3.up, 1f);
            HudMessage.Show("La reja cae detrás de ti. No hay vuelta atrás.", 3.5f);
        }

        IEnumerator Move(float targetY, float seconds)
        {
            Vector3 from = _bars.localPosition, to = Vector3.up * targetY;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float k = targetY > from.y ? Mathf.SmoothStep(0f, 1f, t) : t * t; // lift slowly, fall hard
                _bars.localPosition = Vector3.Lerp(from, to, k);
                yield return null;
            }
            _bars.localPosition = to;
        }

        void Update()
        {
            if (!IsOpen || Sealed || builder == null) return;
            _poll -= Time.deltaTime;
            if (_poll > 0f) return;
            _poll = 0.25f;

            if (_player == null) { var p = GameObject.FindWithTag("Player"); if (p == null) return; _player = p.transform; _descent = p.GetComponent<DescentDirector>(); }
            if (_descent != null && _descent.CurrentLevel != levelIndex) return;
            var level = builder.Levels[levelIndex];
            var here = builder.WorldToCell(_player.position);
            bool crossed = MazeCarver.ZoneAt(level.Result, here) > gateIndex;
            bool clear = Mathf.Abs(here.x - cell.x) + Mathf.Abs(here.y - cell.y) >= 2;
            if (crossed && clear) Slam();
        }

        /// <summary>Build a closed portcullis across the corridor at the gate cell.</summary>
        public static IronGate Create(CatacombsBuilder builder, CatacombsBuilder.LevelRef level, int levelIndex, int gateIndex, Material iron)
        {
            var map = level.Result.Map;
            var c = level.Result.Gates[gateIndex];
            float cs = builder.cellSize, h = level.Ceil + builder.ceilJitter + 0.1f;
            bool alongX = map.IsWalkable(c.x - 1, c.y) && map.IsWalkable(c.x + 1, c.y);

            var root = new GameObject($"IronGate_{gateIndex}");
            root.transform.SetParent(level.Go.transform, false);
            root.transform.localPosition = new Vector3((c.x + 0.5f) * cs, 0f, (c.y + 0.5f) * cs);
            // Bars span local X; rotate so they cross the corridor.
            root.transform.localRotation = Quaternion.Euler(0f, alongX ? 90f : 0f, 0f);

            var bars = new GameObject("Bars").transform;
            bars.SetParent(root.transform, false);
            int count = 9;
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(-cs * 0.48f, cs * 0.48f, i / (count - 1f));
                RenderUtil.Part(PrimitiveType.Cylinder, bars, new Vector3(x, h * 0.5f, 0f), new Vector3(0.05f, h * 0.5f, 0.05f), iron);
            }
            foreach (float y in new[] { 0.35f, 1.3f, h - 0.3f })
                RenderUtil.Part(PrimitiveType.Cube, bars, new Vector3(0f, y, 0f), new Vector3(cs, 0.07f, 0.08f), iron);
            var box = bars.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, h * 0.5f, 0f);
            box.size = new Vector3(cs, h, 0.2f);
            var block = root.AddComponent<NavMeshObstacle>();
            block.shape = NavMeshObstacleShape.Box;
            block.size = new Vector3(cs, h, 0.4f);
            block.center = new Vector3(0f, h * 0.5f, 0f);
            block.carving = true;

            var gate = root.AddComponent<IronGate>();
            gate.builder = builder;
            gate.levelIndex = levelIndex;
            gate.gateIndex = gateIndex;
            gate.cell = c;
            gate._bars = bars;
            gate._block = block;
            gate._raise = h + 0.2f;
            level.Protected.Add(c);
            return gate;
        }
    }
}
