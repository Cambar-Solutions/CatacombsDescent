namespace CatacombsDescent.Generation
{
    /// <summary>
    /// Seeded 2D value noise with fractal Brownian motion (fBm).
    /// Independent from UnityEngine.Mathf.PerlinNoise so it stays deterministic
    /// across platforms and seeds. Used to vary ceiling height (crawl vs. tall
    /// chambers) and to drive the per-cell descent slope of the tunnels.
    /// </summary>
    public sealed class ValueNoise
    {
        readonly int _seed;

        public ValueNoise(int seed) { _seed = seed; }

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f); // smootherstep
        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        float Hash(int x, int y)
        {
            // Integer hash -> [0,1). Cheap, deterministic, decent distribution.
            uint h = (uint)(x * 374761393 + y * 668265263 + _seed * 362437);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }

        /// <summary>Single-octave value noise at (x,y). Returns [0,1].</summary>
        public float Sample(float x, float y)
        {
            int xi = FloorToInt(x), yi = FloorToInt(y);
            float xf = x - xi, yf = y - yi;

            float v00 = Hash(xi, yi);
            float v10 = Hash(xi + 1, yi);
            float v01 = Hash(xi, yi + 1);
            float v11 = Hash(xi + 1, yi + 1);

            float u = Fade(xf), v = Fade(yf);
            return Lerp(Lerp(v00, v10, u), Lerp(v01, v11, u), v);
        }

        /// <summary>Fractal Brownian motion: sum of octaves. Returns roughly [0,1].</summary>
        public float FBm(float x, float y, int octaves = 4, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Sample(x * freq, y * freq);
                norm += amp;
                amp *= gain;
                freq *= lacunarity;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        static int FloorToInt(float v)
        {
            int i = (int)v;
            return (v < i) ? i - 1 : i;
        }
    }
}
