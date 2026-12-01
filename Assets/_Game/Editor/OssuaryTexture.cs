#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Bakes the Paris-ossuary wall texture: rows of stacked femur ends with a
    /// band of skulls, as in the real catacombs. One tile covers 1 m x 1 m (wall
    /// UVs are in metres) and wraps seamlessly. Writes Color / NormalGL /
    /// AmbientOcclusion PNGs to Assets/_Game/Textures/Ossuary, which
    /// CatacombsSceneGenerator.BuildMaterial loads like any other PBR set.
    /// Called by the scene generator when the PNGs are missing.
    /// </summary>
    public static class OssuaryTexture
    {
        const int N = 1024;            // pixels per metre
        const string Dir = "Assets/_Game/Textures/Ossuary";

        public static bool Exists => File.Exists($"{Dir}/Ossuary_Color.png");

        [MenuItem("Catacombs/Bake Ossuary Texture")]
        public static void Bake()
        {
            Directory.CreateDirectory(Dir);
            var height = new float[N * N];
            var tone = new float[N * N];
            var rng = new System.Random(1785); // the year the ossuary was founded

            // Background: dark packed earth between bones.
            for (int i = 0; i < height.Length; i++) { height[i] = 0f; tone[i] = -1f; }

            // Skull band occupies 0.42-0.62 of the tile height; bones fill the rest.
            int bandLo = (int)(N * 0.42f), bandHi = (int)(N * 0.62f);

            // Femur ends: hexagonal packing with jitter, ~22 per metre.
            float r = N / 46f;
            float rowH = r * 1.75f;
            int rows = Mathf.RoundToInt(N / rowH);
            rowH = N / (float)rows; // exact wrap vertically
            int perRow = Mathf.RoundToInt(N / (r * 2.05f));
            float colW = N / (float)perRow;
            for (int row = 0; row < rows; row++)
            {
                float cy = (row + 0.5f) * rowH;
                if (cy > bandLo - r * 0.3f && cy < bandHi + r * 0.3f) continue;
                for (int col = 0; col < perRow; col++)
                {
                    float cx = (col + (row % 2) * 0.5f + 0.5f) * colW + (float)(rng.NextDouble() - 0.5) * r * 0.5f;
                    float rr = r * (0.75f + (float)rng.NextDouble() * 0.35f);
                    float shade = (float)rng.NextDouble();
                    // Femur head: a dome with a slightly flattened, porous cap.
                    Stamp(height, tone, cx, cy + (float)(rng.NextDouble() - 0.5) * r * 0.4f, rr, rr * 0.92f, shade,
                          (dx, dy, d) => Mathf.Sqrt(1f - d * d) * (0.85f + 0.15f * Mathf.PerlinNoise(dx * 0.4f + cx, dy * 0.4f)));
                }
            }

            // Skull row: ~6 skulls per metre, looking out of the wall.
            int skulls = 6;
            float sw = N / (float)skulls;
            float scy = (bandLo + bandHi) * 0.5f;
            for (int s = 0; s < skulls; s++)
            {
                float cx = (s + 0.5f) * sw + (float)(rng.NextDouble() - 0.5) * sw * 0.12f;
                float rx = sw * 0.42f, ry = (bandHi - bandLo) * 0.47f;
                float shade = (float)rng.NextDouble();
                Stamp(height, tone, cx, scy, rx, ry, shade, (dx, dy, d) =>
                {
                    // Cranium dome, narrowing toward a pointed jaw.
                    float taper = dy > 0.2f ? 1f - (dy - 0.2f) * 0.9f : 1f;
                    if (Mathf.Abs(dx) > taper) return 0f;
                    float h = Mathf.Sqrt(Mathf.Max(0f, 1f - d * d));
                    // Deep eye sockets, a triangular nasal cavity and a dark row of teeth gaps.
                    h -= Hole(dx, dy, -0.33f, -0.02f, 0.27f, 0.25f) + Hole(dx, dy, 0.33f, -0.02f, 0.27f, 0.25f);
                    if (dy > 0.18f && dy < 0.45f && Mathf.Abs(dx) < (0.45f - dy) * 0.45f) h -= 0.8f;
                    if (dy > 0.62f && dy < 0.7f) h -= 0.5f;
                    if (dy > 0.7f && Mathf.Repeat(dx * 7f, 1f) < 0.18f) h -= 0.45f;
                    // Brow ridge.
                    if (dy > -0.32f && dy < -0.24f) h += 0.08f;
                    return Mathf.Max(0f, h);
                });
            }

            Write(height, tone);
            AssetDatabase.Refresh();
            Debug.Log("[OssuaryTexture] baked " + Dir);
        }

        static float Hole(float dx, float dy, float hx, float hy, float rx, float ry)
        {
            float u = (dx - hx) / rx, v = (dy - hy) / ry;
            float d = u * u + v * v;
            return d < 1f ? (1f - d) * 1.3f : 0f;
        }

        /// <summary>Stamp an ellipse into the height field (wrapping), keeping the highest surface.</summary>
        static void Stamp(float[] height, float[] tone, float cx, float cy, float rx, float ry, float shade,
                          System.Func<float, float, float, float> profile)
        {
            int x0 = Mathf.FloorToInt(cx - rx), x1 = Mathf.CeilToInt(cx + rx);
            int y0 = Mathf.FloorToInt(cy - ry), y1 = Mathf.CeilToInt(cy + ry);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = (x - cx) / rx, dy = (y - cy) / ry;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d >= 1f) continue;
                float h = profile(dx, dy, d);
                int i = Wrap(y) * N + Wrap(x);
                if (h > height[i]) { height[i] = h; tone[i] = shade; }
            }
        }

        static int Wrap(int v) => ((v % N) + N) % N;

        static void Write(float[] height, float[] tone)
        {
            var color = new Texture2D(N, N, TextureFormat.RGB24, false);
            var normal = new Texture2D(N, N, TextureFormat.RGB24, false);
            var ao = new Texture2D(N, N, TextureFormat.RGB24, false);
            var dirt = new Color(0.07f, 0.055f, 0.04f);
            var boneLight = new Color(0.78f, 0.7f, 0.55f);
            var boneDark = new Color(0.45f, 0.36f, 0.25f);

            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int i = y * N + x;
                float h = height[i];
                float grime = Mathf.PerlinNoise(x * 0.01f, y * 0.01f) * 0.6f + Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.4f;
                // Vertical seepage stains: centuries of water running down the bones.
                float streak = Mathf.PerlinNoise(x * 0.035f, y * 0.0025f);
                float stain = Mathf.Clamp01((streak - 0.45f) * 2.2f);

                Color c;
                if (tone[i] < 0f) c = dirt * (0.7f + grime * 0.6f);
                else if (h < 0.3f) c = dirt * 0.5f; // sockets, cavities and gaps hold black dirt
                else c = Color.Lerp(boneDark, boneLight, tone[i] * 0.5f + h * 0.5f) * (0.7f + 0.3f * (1f - grime));
                c = Color.Lerp(c, c * new Color(0.45f, 0.4f, 0.32f), stain);
                color.SetPixel(x, N - 1 - y, c);

                // Normal from the height gradient (wrapping), OpenGL convention (+Y up).
                float hl = height[y * N + Wrap(x - 1)], hr = height[y * N + Wrap(x + 1)];
                float hu = height[Wrap(y - 1) * N + x], hd = height[Wrap(y + 1) * N + x];
                var n = new Vector3((hl - hr) * 6f, (hd - hu) * 6f, 1f).normalized;
                normal.SetPixel(x, N - 1 - y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f));

                float occ = Mathf.Clamp01(0.25f + h * 0.9f);
                ao.SetPixel(x, N - 1 - y, new Color(occ, occ, occ));
            }

            File.WriteAllBytes($"{Dir}/Ossuary_Color.png", color.EncodeToPNG());
            File.WriteAllBytes($"{Dir}/Ossuary_NormalGL.png", normal.EncodeToPNG());
            File.WriteAllBytes($"{Dir}/Ossuary_AmbientOcclusion.png", ao.EncodeToPNG());
            Object.DestroyImmediate(color);
            Object.DestroyImmediate(normal);
            Object.DestroyImmediate(ao);
        }
    }
}
#endif
