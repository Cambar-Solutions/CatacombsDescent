using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Recorded sounds in Resources/Audio/&lt;group&gt;/ (tools/fetch-sounds.ps1;
    /// credits in CREDITS.md). Callers fall back to the synthesised clips in
    /// <see cref="GameAudio"/> when a group is missing.
    /// </summary>
    public static class SoundBank
    {
        public const string StepsStone = "steps_stone", StepsDust = "steps_dust", Zombie = "zombie", Monster = "monster",
            Breath = "breath", Drip = "drip", BoneCrack = "bonecrack", Gate = "gate", Laugh = "laugh",
            AmbienceCave = "ambience_cave", AmbienceHell = "ambience_hell",
            // Scarlett's voice (female, made by the team): breathing lives in "breath".
            DeathCry = "deathcry",
            // Flooded gallery: wading steps, splashes (Ahogados rising) and a dripping basement bed.
            StepsWater = "steps_water", Splash = "splash", AmbienceWater = "ambience_water";

        static readonly Dictionary<string, AudioClip[]> _cache = new Dictionary<string, AudioClip[]>();

        public static AudioClip[] Get(string group)
        {
            if (!_cache.TryGetValue(group, out var clips))
                _cache[group] = clips = Resources.LoadAll<AudioClip>("Audio/" + group);
            return clips;
        }

        /// <summary>A random clip of the group, or null if it has none.</summary>
        public static AudioClip Pick(string group)
        {
            var c = Get(group);
            return c.Length == 0 ? null : c[Random.Range(0, c.Length)];
        }

        /// <summary>Play a random clip of the group at a world point (3D, with rolloff).</summary>
        public static bool PlayAt(string group, Vector3 pos, float volume = 1f)
        {
            var clip = Pick(group);
            if (clip == null) return false;
            AudioSource.PlayClipAtPoint(clip, pos, volume);
            return true;
        }
    }
}
