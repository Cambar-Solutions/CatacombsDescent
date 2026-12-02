using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Flamel's athanor, the alchemist's furnace, in the chamber around the
    /// level-2 hatch (GDD §9 Cámara de Flamel). Four ingredients hidden in the
    /// labyrinth fill four vessels beside it; they must go into the fire in the
    /// order of the Great Work: black (Nigredo), white (Albedo), yellow
    /// (Citrinitas), red (Rubedo). The inscription on the furnace says so.
    ///
    /// Each right ingredient turns the flame its colour. A wrong one makes it
    /// burst: the lamp goes out, sanity drops and the bang draws every zombie
    /// nearby; the sequence starts over (the ingredients are not lost).
    /// </summary>
    public sealed class Athanor : MonoBehaviour
    {
        public struct Stage
        {
            public string ingredient, stageName, pickupText;
            public Color color;
        }

        public static readonly Stage[] Stages =
        {
            new Stage { ingredient = "Hueso calcinado", stageName = "Nigredo", color = new Color(0.35f, 0.2f, 0.45f),
                        pickupText = "Hueso calcinado, negro como la primera noche de la Obra." },
            new Stage { ingredient = "Sal de lágrimas", stageName = "Albedo", color = new Color(0.9f, 0.92f, 1f),
                        pickupText = "Sal blanca, cristalizada de las lágrimas de los muertos." },
            new Stage { ingredient = "Azufre", stageName = "Citrinitas", color = new Color(1f, 0.85f, 0.2f),
                        pickupText = "Azufre amarillo. Huele a infierno." },
            new Stage { ingredient = "Cinabrio", stageName = "Rubedo", color = new Color(0.95f, 0.12f, 0.08f),
                        pickupText = "Cinabrio rojo como la sangre. La última etapa." },
        };

        public const string Inscription = "Del negro nace el blanco,\ndel blanco el oro,\ndel oro la sangre.";

        public bool Solved { get; private set; }
        public int Next { get; private set; }
        public event System.Action SolvedEvent;

        readonly List<AthanorVessel> _vessels = new List<AthanorVessel>();
        Light _fire;
        float _fireBase;
        Material _flameMat;
        Transform _flame;
        float _cooldownUntil;

        public AthanorVessel VesselFor(int stage) => _vessels.Find(v => v.stage == stage);

        /// <summary>An ingredient was picked up in the labyrinth: its vessel fills.</summary>
        public void Fill(int stage) => VesselFor(stage)?.SetFilled(true);

        public bool CanPour => !Solved && Time.time >= _cooldownUntil;

        public void Pour(AthanorVessel vessel)
        {
            if (!CanPour || !vessel.Filled) return;
            if (vessel.stage == Next) Advance(vessel);
            else Burst();
        }

        void Advance(AthanorVessel vessel)
        {
            vessel.SetPoured(true);
            var st = Stages[Next];
            Next++;
            SetFire(st.color, 1.2f + Next * 0.7f, 0.14f + Next * 0.05f);
            GameAudio.Rumble(0.35f);
            CameraFeel.Shake(0.15f);
            if (Next < Stages.Length)
            {
                HudMessage.Show($"{st.stageName}. La llama del atanor se vuelve {ColorWord(Next - 1)}.", 4f);
                return;
            }
            Solved = true;
            CameraFeel.Shake(0.5f);
            GameAudio.Sting(0.7f);
            HudMessage.Show("Rubedo. El atanor ruge en rojo y bajo la trampilla algo cede con un crujido.", 6f);
            SolvedEvent?.Invoke();
        }

        void Burst()
        {
            _cooldownUntil = Time.time + 2.5f;
            Next = 0;
            foreach (var v in _vessels) v.SetPoured(false);

            var lamp = FindAnyObjectByType<OilLamp>();
            if (lamp != null) lamp.Snuff(6f);
            var sanity = FindAnyObjectByType<SanitySystem>();
            if (sanity != null) sanity.sanity = Mathf.Max(0.05f, sanity.sanity - 0.15f);
            Noise.Emit(transform.position, 30f); // every corpse in the chamber heard that
            GameAudio.Sting(1f);
            GameAudio.Rumble(0.8f);
            CameraFeel.Shake(0.9f);
            HudMessage.Run(BurstFlash());
            HudMessage.Show("¡El atanor revienta en una llamarada negra! Algo en la oscuridad lo ha oído.", 5f);
        }

        System.Collections.IEnumerator BurstFlash()
        {
            SetFire(new Color(1f, 0.45f, 0.15f), 9f, 0.7f);
            yield return new WaitForSeconds(0.25f);
            SetFire(new Color(0.6f, 0.1f, 0.05f), 0.8f, 0.12f); // back to embers
        }

        void SetFire(Color c, float intensity, float flameSize)
        {
            if (_fire != null) { _fire.color = c; _fireBase = intensity; }
            if (_flameMat != null) _flameMat.SetColor("_BaseColor", c);
            if (_flame != null) _flame.localScale = new Vector3(flameSize, flameSize * 1.6f, flameSize);
        }

        void Update()
        {
            if (_fire == null) return;
            float n = Mathf.PerlinNoise(Time.time * 6f, 0.3f);
            _fire.intensity = _fireBase * Mathf.Lerp(0.75f, 1.15f, n);
        }

        static string ColorWord(int stage) => stage switch { 0 => "negra", 1 => "blanca", 2 => "dorada", _ => "roja" };

        // ------------------------------------------------------------------ building

        /// <summary>
        /// Build the athanor two cells from the exit, inside the hatch chamber,
        /// with a stone table of four vessels facing the hatch. Null if no room.
        /// </summary>
        public static Athanor Create(CatacombsBuilder builder, CatacombsBuilder.LevelRef level, int seed)
        {
            var map = level.Result.Map;
            var exit = level.Result.Exit;
            Vector2Int spot = default, dir = default;
            bool found = false;
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.right, Vector2Int.left })
            {
                var c = exit + d * 2;
                var mid = exit + d;
                if (IsOpen(map, c) && IsOpen(map, mid)) { spot = c; dir = -d; found = true; break; }
            }
            if (!found) { Debug.LogWarning("[Athanor] No room beside the exit."); return null; }

            float cs = builder.cellSize;
            var root = new GameObject("Athanor");
            root.transform.SetParent(level.Go.transform, false);
            root.transform.localPosition = new Vector3((spot.x + 0.5f) * cs, 0f, (spot.y + 0.5f) * cs);
            var toHatch = new Vector3(dir.x, 0f, dir.y);
            root.transform.localRotation = Quaternion.LookRotation(toHatch); // +Z faces the hatch
            level.Protected.Add(spot);
            level.Protected.Add(spot + dir);

            var athanor = root.AddComponent<Athanor>();
            athanor.BuildFurnace(builder);
            athanor.BuildVessels(builder, seed);
            return athanor;
        }

        static bool IsOpen(GridMap map, Vector2Int c)
        {
            var cell = map.Get(c.x, c.y);
            return cell == Cell.Floor || cell == Cell.Chamber;
        }

        void BuildFurnace(CatacombsBuilder builder)
        {
            var t = transform;
            var stone = builder.rockMaterial;
            // Squat brick tower with a domed top and a chimney, pushed to the back of the cell.
            var body = RenderUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.65f, -0.35f), new Vector3(1.1f, 0.65f, 1.1f), stone, keepCollider: true);
            RenderUtil.Part(PrimitiveType.Sphere, t, new Vector3(0f, 1.3f, -0.35f), new Vector3(1.1f, 0.6f, 1.1f), stone);
            RenderUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.85f, -0.35f), new Vector3(0.28f, 0.35f, 0.28f), stone);
            // Iron mouth and grate.
            RenderUtil.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.95f, 0.2f), new Vector3(0.5f, 0.4f, 0.04f), builder.ironMaterial);
            var obstacle = body.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule;
            obstacle.carving = true;

            // The fire inside, visible through the mouth: embers until fed.
            var flameSrc = Resources.Load<Material>("Mat_Flame");
            _flameMat = flameSrc != null ? new Material(flameSrc) : null;
            _flame = RenderUtil.Part(PrimitiveType.Sphere, t, new Vector3(0f, 0.95f, 0.23f), Vector3.one * 0.2f, _flameMat);
            _flame.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _fire = RenderUtil.Glow(t, new Vector3(0f, 1.05f, 0.6f), new Color(0.6f, 0.1f, 0.05f), 5f, 0.8f);
            SetFire(new Color(0.6f, 0.1f, 0.05f), 0.8f, 0.12f);

            // The order, carved on the front of the stone table.
            WorldText.Create(t, Inscription, new Vector3(0f, 0.3f, 1.0f), Quaternion.LookRotation(Vector3.back), 0.018f,
                             new Color(0.86f, 0.74f, 0.42f, 0.9f));
        }

        void BuildVessels(CatacombsBuilder builder, int seed)
        {
            var t = transform;
            RenderUtil.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.3f, 0.78f), new Vector3(1.6f, 0.6f, 0.42f), builder.rockMaterial, keepCollider: true);
            // The vessels sit in a shuffled order: their position is no clue.
            var order = new List<int> { 0, 1, 2, 3 };
            var rng = new System.Random(seed * 17 + 5);
            for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            for (int k = 0; k < order.Count; k++)
            {
                var pos = new Vector3(-0.6f + k * 0.4f, 0.6f, 0.78f);
                _vessels.Add(AthanorVessel.Create(t, pos, this, order[k], builder.candleMaterial));
            }
        }
    }
}
