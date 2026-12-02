using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>Difficulty modes from the GDD §20.</summary>
    public enum Difficulty
    {
        Explorador = 0, // more light, less lethal apparitions
        Normal = 1,
        Descenso = 2    // hardcore: scarce light, aggressive threats, optional permadeath
    }

    /// <summary>
    /// Player options (PlayerPrefs) and the difficulty of the current run.
    /// <see cref="Apply"/> pushes everything onto the live scene objects.
    /// </summary>
    public static class GameSettings
    {
        const string KVolume = "opt.volume", KSens = "opt.sensitivity", KPerma = "opt.permadeath", KRandom = "opt.randommap";

        /// <summary>The hand-tested layout used when the map is not random.</summary>
        public const int FixedSeed = 1337;

        /// <summary>New games get a fresh random seed (a new map) instead of <see cref="FixedSeed"/>.</summary>
        public static bool RandomMap
        {
            get => PlayerPrefs.GetInt(KRandom, 1) == 1;
            set => PlayerPrefs.SetInt(KRandom, value ? 1 : 0);
        }

        /// <summary>Seed for a new run: random if <see cref="RandomMap"/>, otherwise the fixed one.</summary>
        public static int NewRunSeed() => RandomMap ? new System.Random().Next(1, int.MaxValue) : FixedSeed;

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(KVolume, 0.8f);
            set { PlayerPrefs.SetFloat(KVolume, Mathf.Clamp01(value)); AudioListener.volume = Mathf.Clamp01(value); }
        }

        public static float MouseSensitivity
        {
            get => PlayerPrefs.GetFloat(KSens, 2.2f);
            set => PlayerPrefs.SetFloat(KSens, Mathf.Clamp(value, 0.3f, 6f));
        }

        /// <summary>In Descenso, dying erases the save slot.</summary>
        public static bool Permadeath
        {
            get => PlayerPrefs.GetInt(KPerma, 0) == 1;
            set => PlayerPrefs.SetInt(KPerma, value ? 1 : 0);
        }

        /// <summary>Difficulty of the run being played (from the save, or picked on New game).</summary>
        public static Difficulty Current { get; set; } = Difficulty.Normal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = Difficulty.Normal;

        public static string Label(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Explorador: return "EXPLORADOR";
                case Difficulty.Descenso:   return "DESCENSO (HARDCORE)";
                default:                    return "NORMAL";
            }
        }

        /// <summary>Multipliers per mode: oil drain, sanity drain, threat speed, threat damage.</summary>
        public static void Multipliers(Difficulty d, out float oil, out float sanity, out float speed, out float damage)
        {
            switch (d)
            {
                case Difficulty.Explorador: oil = 0.6f; sanity = 0.6f; speed = 0.8f;  damage = 0.5f; break;
                case Difficulty.Descenso:   oil = 1.5f; sanity = 1.3f; speed = 1.15f; damage = 1.4f; break;
                default:                    oil = 1f;   sanity = 1f;   speed = 1f;    damage = 1f;   break;
            }
        }

        /// <summary>Apply options and the current difficulty to the scene. Call once per scene load.</summary>
        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            foreach (var p in Object.FindObjectsByType<CreativePlayer>(FindObjectsSortMode.None))
                p.lookSensitivity = MouseSensitivity;

            Multipliers(Current, out float oil, out float sanity, out float speed, out float damage);
            foreach (var l in Object.FindObjectsByType<OilLamp>(FindObjectsSortMode.None)) l.drainPerSecond *= oil;
            foreach (var s in Object.FindObjectsByType<SanitySystem>(FindObjectsSortMode.None)) s.drainPerSecond *= sanity;
            foreach (var h in Object.FindObjectsByType<HangedOne>(FindObjectsSortMode.None))
            {
                h.sanityLoss = Mathf.Clamp01(h.sanityLoss * damage);
                if (Current == Difficulty.Descenso) h.dormantSeconds *= 0.8f; // tighter timing window
            }
            foreach (var b in Object.FindObjectsByType<ReflectionBoss>(FindObjectsSortMode.None))
            {
                b.chaseSpeed *= speed;
                b.visionSanityLoss = Mathf.Clamp01(b.visionSanityLoss * damage);
            }
        }
    }
}
