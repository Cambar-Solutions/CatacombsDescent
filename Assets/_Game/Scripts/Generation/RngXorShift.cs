using System;

namespace CatacombsDescent.Generation
{
    /// <summary>
    /// Deterministic, allocation-free pseudo-random generator (xorshift128).
    /// Used everywhere in procedural generation so a given seed always yields the
    /// same catacombs. Independent from UnityEngine.Random so generation is stable
    /// regardless of engine state or frame.
    /// </summary>
    public sealed class RngXorShift
    {
        uint _x, _y, _z, _w;

        public RngXorShift(int seed)
        {
            // SplitMix-style seeding to avoid weak initial states.
            uint s = unchecked((uint)seed);
            _x = Mix(ref s);
            _y = Mix(ref s);
            _z = Mix(ref s);
            _w = Mix(ref s);
            if ((_x | _y | _z | _w) == 0u) _x = 0x9E3779B9u; // never all-zero
        }

        static uint Mix(ref uint s)
        {
            s += 0x9E3779B9u;
            uint z = s;
            z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
            z = (z ^ (z >> 13)) * 0xC2B2AE35u;
            return z ^ (z >> 16);
        }

        public uint NextUInt()
        {
            uint t = _x ^ (_x << 11);
            _x = _y; _y = _z; _z = _w;
            _w = _w ^ (_w >> 19) ^ (t ^ (t >> 8));
            return _w;
        }

        /// <summary>Float in [0,1).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1.0f / 16777216.0f);

        /// <summary>Float in [min,max).</summary>
        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Int in [minInclusive, maxExclusive).</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            uint span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt() % span);
        }

        /// <summary>True with the given probability [0,1].</summary>
        public bool Chance(float p) => NextFloat() < p;
    }
}
