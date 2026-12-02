using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>What a checkpoint stores (GDD §26).</summary>
    [Serializable]
    public sealed class SaveData
    {
        public int level;
        public string zoneName;
        public float oil = 1f;
        public float sanity = 1f;
        public int difficulty = (int)Difficulty.Normal;
        public int seed;               // map of this run (0 = old save: the scene default)
        public List<string> noteTitles = new List<string>();
        public List<string> noteBodies = new List<string>();
        public string savedAt;
    }

    /// <summary>
    /// Three save slots as JSON files under persistentDataPath. Autosaves at
    /// checkpoints (arrival at every level entrance). <see cref="ActiveSlot"/> and
    /// <see cref="Pending"/> are static so they survive the scene reload that
    /// starts or resumes a run.
    /// </summary>
    public static class SaveSystem
    {
        public const int SlotCount = 3;

        /// <summary>Hidden fourth slot used by ATAJOS (demo runs), so the player's slots stay untouched.</summary>
        public const int DemoSlot = SlotCount;

        /// <summary>Slot used by the current run (0..2, or <see cref="DemoSlot"/>).</summary>
        public static int ActiveSlot { get; set; }

        public static bool IsDemo => ActiveSlot == DemoSlot;

        /// <summary>Save to apply when the reloaded scene starts, or null for a fresh run.</summary>
        public static SaveData Pending { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ActiveSlot = 0;
            Pending = null;
        }

        static string PathFor(int slot) => Path.Combine(Application.persistentDataPath, $"save_{slot + 1}.json");

        public static bool Exists(int slot) => File.Exists(PathFor(slot));

        public static SaveData Load(int slot)
        {
            try
            {
                if (!Exists(slot)) return null;
                return JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFor(slot)));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Slot {slot + 1} unreadable: {e.Message}");
                return null;
            }
        }

        public static void Save(int slot, SaveData data)
        {
            try
            {
                data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                string path = PathFor(slot);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path); // never leave a half-written save
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Could not save slot {slot + 1}: {e.Message}");
            }
        }

        public static void Delete(int slot)
        {
            try { if (Exists(slot)) File.Delete(PathFor(slot)); }
            catch (Exception e) { Debug.LogWarning($"[SaveSystem] Could not delete slot {slot + 1}: {e.Message}"); }
            CheckpointSystem.Clear(slot);
        }

        /// <summary>True if any slot has a save (enables "Continuar").</summary>
        public static bool AnyExists()
        {
            for (int i = 0; i < SlotCount; i++) if (Exists(i)) return true;
            return false;
        }

        /// <summary>Snapshot the live run as a checkpoint at <paramref name="level"/> and write it.</summary>
        public static void Checkpoint(CatacombsBuilder builder, int level)
        {
            var data = new SaveData { level = level, difficulty = (int)GameSettings.Current, seed = builder != null ? builder.seed : 0 };
            if (builder != null && level >= 0 && level < builder.Levels.Count)
                data.zoneName = LevelNames.Get(builder.Levels[level].Zone);

            var lamp = UnityEngine.Object.FindAnyObjectByType<OilLamp>();
            if (lamp != null) data.oil = lamp.Oil;
            var sanity = UnityEngine.Object.FindAnyObjectByType<SanitySystem>();
            if (sanity != null) data.sanity = sanity.Sanity;

            if (Journal.HasInstance)
                foreach (var n in Journal.Instance.Notes)
                {
                    data.noteTitles.Add(n.Title);
                    data.noteBodies.Add(n.Body);
                }

            Save(ActiveSlot, data);
        }
    }
}
