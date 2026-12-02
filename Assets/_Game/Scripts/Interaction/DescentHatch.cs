using System.Collections;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// The way down at the exit of every level (GDD §10: "hallar el
    /// mecanismo/símbolo para bajar al siguiente"). E drops the player into the
    /// next level's entrance behind a black fade. A hatch can be locked until a
    /// puzzle opens it. The DescentDirector then seals and mutates what was left
    /// behind, exactly as if the player had fallen down the shaft.
    /// </summary>
    public sealed class DescentHatch : Interactable
    {
        public CatacombsBuilder builder;
        public int fromLevel;
        public bool locked;
        public string lockedHint = "La trampilla está sellada con símbolos alquímicos.";

        bool _busy;

        public override string Prompt => locked ? "Examinar trampilla sellada" : "Descender (no hay vuelta atrás)";
        public override bool CanInteract => !_busy;

        public void Unlock() => locked = false;

        public override void Interact(PlayerInteractor who)
        {
            if (locked) { HudMessage.Show(lockedHint, 5f); return; }
            if (builder == null || fromLevel + 1 >= builder.Levels.Count) return;
            _busy = true;
            GoDown(builder, fromLevel, who.transform);
        }

        /// <summary>
        /// Finish <paramref name="fromLevel"/> and drop the player into the next
        /// one (also used by the ATAJOS demo shortcut in the pause menu).
        /// </summary>
        public static void GoDown(CatacombsBuilder builder, int fromLevel, Transform player)
        {
            var m = Missions.For(fromLevel);
            m.Progress(m.Descend);
            // Host the sequence on HudMessage: this hatch's level may regenerate
            // (and destroy it) as soon as the player lands below.
            HudMessage.Run(Descend(builder, fromLevel + 1, player));
        }

        static IEnumerator Descend(CatacombsBuilder builder, int toLevel, Transform player)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f) { HudMessage.Fade = t; yield return null; }
            HudMessage.Fade = 1f;

            var target = builder.Levels[toLevel];
            float cs = builder.cellSize;
            Vector3 dest = target.EntranceWorld + new Vector3(cs * 0.5f, 1.2f, cs * 0.5f);
            Teleport(player, dest);
            CameraFeel.Shake(0.6f); // hard landing
            GameAudio.Rumble(0.5f);

            yield return new WaitForSeconds(0.6f);
            // Checkpoint (GDD §26): every tunnel entrance autosaves, including the
            // ritual chamber so a death against El Reflejo retries the fight.
            SaveSystem.Checkpoint(builder, toLevel);
            HudMessage.Show("<size=16>progreso guardado</size>", 3f); // the level card comes from ObjectiveHud
            for (float t = 1f; t > 0f; t -= Time.deltaTime / 1.2f) { HudMessage.Fade = t; yield return null; }
            HudMessage.Fade = 0f;
        }

        /// <summary>Move a CharacterController-driven player without it snapping back.</summary>
        public static void Teleport(Transform player, Vector3 dest)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.position = dest;
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        /// <summary>Build a hatch on the exit cell of <paramref name="level"/>.</summary>
        public static DescentHatch Create(CatacombsBuilder builder, CatacombsBuilder.LevelRef level, int index)
        {
            float cs = builder.cellSize;
            var exit = level.Result.Exit;

            var root = new GameObject("DescentHatch");
            root.transform.SetParent(level.Go.transform, false);
            root.transform.localPosition = new Vector3((exit.x + 0.5f) * cs, 0.06f, (exit.y + 0.5f) * cs);

            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Slab";
            slab.transform.SetParent(root.transform, false);
            slab.transform.localScale = new Vector3(cs * 0.7f, 0.12f, cs * 0.7f);
            if (builder.rockMaterial != null) slab.GetComponent<MeshRenderer>().sharedMaterial = builder.rockMaterial;

            // Ring handle so it reads as a trapdoor, not a floor tile.
            var handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = "Handle";
            handle.transform.SetParent(root.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0.1f, cs * 0.2f);
            handle.transform.localScale = new Vector3(0.35f, 0.08f, 0.08f);
            if (builder.boneMaterial != null) handle.GetComponent<MeshRenderer>().sharedMaterial = builder.boneMaterial;

            // Alchemical motto carved on the lid, readable looking down.
            WorldText.Create(root.transform, "V.I.T.R.I.O.L.", new Vector3(0f, 0.07f, -cs * 0.1f),
                             Quaternion.LookRotation(Vector3.down, Vector3.forward), 0.03f,
                             new Color(0.86f, 0.74f, 0.42f, 0.8f));

            var hatch = root.AddComponent<DescentHatch>();
            hatch.builder = builder;
            hatch.fromLevel = index;
            return hatch;
        }
    }

    /// <summary>Display names of the GDD areas (§9).</summary>
    public static class LevelNames
    {
        public static string Get(Generation.ZoneKind zone)
        {
            switch (zone)
            {
                case Generation.ZoneKind.UpperCatacombs: return "Catacumbas superiores";
                case Generation.ZoneKind.FlamelChamber:  return "La Cámara de Flamel";
                case Generation.ZoneKind.NarrowPassage:  return "El pasaje estrecho";
                case Generation.ZoneKind.FloodedGallery: return "La galería inundada";
                case Generation.ZoneKind.InfernalLevels: return "Los niveles infernales";
                case Generation.ZoneKind.TheBottom:      return "El fondo";
                default: return zone.ToString();
            }
        }
    }
}
