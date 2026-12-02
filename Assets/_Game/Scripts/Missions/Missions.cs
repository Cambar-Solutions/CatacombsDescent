using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>One line of a level's mission list ("Gira las válvulas 2/3").</summary>
    public sealed class Objective
    {
        public string Text;
        public int Need = 1;
        public int Have;
        public bool Done => Have >= Need;
        /// <summary>Text with the counter when it counts more than one thing.</summary>
        public string Label => Need > 1 ? $"{Text} ({Mathf.Min(Have, Need)}/{Need})" : Text;
    }

    /// <summary>The ordered objectives of one level. The last one is always <see cref="Descend"/>.</summary>
    public sealed class LevelMissions
    {
        public readonly int Level;
        public readonly List<Objective> Objectives = new List<Objective>();
        public event Action<Objective> Completed;

        /// <summary>"Go down the hatch": completed by <see cref="DescentHatch"/>.</summary>
        public Objective Descend;

        public LevelMissions(int level) { Level = level; }

        public Objective Add(string text, int need = 1)
        {
            var o = new Objective { Text = text, Need = need };
            Objectives.Add(o);
            return o;
        }

        public void Progress(Objective o, int amount = 1)
        {
            if (o == null || o.Done) return;
            o.Have = Mathf.Min(o.Need, o.Have + amount);
            if (!o.Done) { HudMessage.Show($"{o.Label}", 2.5f); return; }
            Completed?.Invoke(o);
            var next = Current;
            HudMessage.Show(next != null ? $"Objetivo cumplido.\nSiguiente: {next.Label}" : "Objetivo cumplido.", 4f);
        }

        /// <summary>First objective not done yet, or null when the level is complete.</summary>
        public Objective Current
        {
            get { foreach (var o in Objectives) if (!o.Done) return o; return null; }
        }

        /// <summary>
        /// Put back the progress saved at a checkpoint. Objectives that become
        /// done raise <see cref="Completed"/> again, so their gates and the hatch open.
        /// </summary>
        public void Restore(int[] have)
        {
            if (have == null) return;
            for (int i = 0; i < Objectives.Count && i < have.Length; i++)
            {
                var o = Objectives[i];
                bool wasDone = o.Done;
                o.Have = Mathf.Clamp(have[i], 0, o.Need);
                if (!wasDone && o.Done) Completed?.Invoke(o);
            }
        }
    }

    /// <summary>Registry of every level's missions for the current run.</summary>
    public static class Missions
    {
        static readonly Dictionary<int, LevelMissions> _byLevel = new Dictionary<int, LevelMissions>();
        static DescentDirector _descent;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Clear();

        public static LevelMissions For(int level)
        {
            if (!_byLevel.TryGetValue(level, out var m)) _byLevel[level] = m = new LevelMissions(level);
            return m;
        }

        /// <summary>Forget every level (new scene / new run).</summary>
        public static void Clear() { _byLevel.Clear(); _descent = null; }

        /// <summary>Level the player is in right now (0 before the scene is ready).</summary>
        public static int CurrentLevel
        {
            get
            {
                if (_descent == null) { var p = GameObject.FindWithTag("Player"); if (p != null) _descent = p.GetComponent<DescentDirector>(); }
                return _descent != null ? Mathf.Max(0, _descent.CurrentLevel) : 0;
            }
        }

        public static LevelMissions Current => For(CurrentLevel);
    }
}
