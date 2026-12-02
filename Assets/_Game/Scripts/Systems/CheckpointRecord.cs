using System;

namespace CatacombsDescent
{
    /// <summary>
    /// Mid-level checkpoint, saved next to the slot save as
    /// <c>save_N.checkpoint.json</c>. It only applies when <see cref="savedAt"/>
    /// matches the slot save, so arriving at a new level (which rewrites the save)
    /// automatically falls back to that level's entrance.
    /// </summary>
    [Serializable]
    public sealed class CheckpointRecord
    {
        public int version = 1;
        public int level;
        public float x, y, z;          // exact respawn point
        public int difficulty;
        public int seed;               // the level layout the point belongs to
        public int marker;
        public string savedAt;
        public string zoneName;
        public int[] objectiveHave;    // progress of each objective of the level
        public string[] itemNames;     // diary objects collected so far
    }
}
