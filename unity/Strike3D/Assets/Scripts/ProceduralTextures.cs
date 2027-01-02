using System;
using UnityEngine;

namespace Strike3D
{
    public class PbrTextureSet
    {
        public Texture2D Albedo;
        public Texture2D Normal;
        public Texture2D Mask;
        public Texture2D Emission;
    }

    /// <summary>
    /// Generates all world/robot textures at runtime. Nothing is imported from disk, so
    /// the project stays self contained and opens in any Unity 2022.3 installation.
    /// </summary>
    public static class ProceduralTextures
    {
        public const int DefaultSize = 512;

        // ------------------------------------------------------------------ helpers
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float TileNoise(float u, float v, int freq, int seed)
        {
            float x = u * freq;
            float y = v * freq;
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % freq) + freq) % freq;
            int ya = ((y0 % freq) + freq) % freq;
            int xb = (xa + 1) % freq;
            int yb = (ya + 1) % freq;
            float a = Hash(xa, ya, seed);
            float b = Hash(xb, ya, seed);
            float c = Hash(xa, yb, seed);
            float d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int baseFreq, int seed, int octaves = 4)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            int freq = baseFreq;
            for (int i = 0; i < octaves; i++)
            {
                sum += TileNoise(u, v, freq, seed + i * 17) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2;
            }
            return sum / norm;
        }

        static float Frac(float v) { return v - Mathf.Floor(v); }

        static float LineMask(float value, float center, float halfWidth)
        {
            float d = Mathf.Abs(Frac(value - center + 0.5f) - 0.5f);
            return 1f - Mathf.SmoothStep(halfWidth * 0.4f, halfWidth, d);
        }

        static float Band(float v, float center, float halfWidth)
        {
            return 1f - Mathf.SmoothStep(halfWidth * 0.5f, halfWidth, Mathf.Abs(v - center));
        }

        static Color Mix(Color a, Color b, float t)
        {
            return Color.Lerp(a, b, Mathf.Clamp01(t));
        }

        static float WrapDelta(float a, float b)
        {
            float d = a - b;
            if (d > 0.5f) d -= 1f;
            if (d < -0.5f) d += 1f;
            return d;
        }

        // ------------------------------------------------------------------ core set builder
        static PbrTextureSet BuildSet(
            int size,
            Func<float, float, Color> colorFn,
            Func<float, float, float> heightFn,
            Func<float, float, float> smoothFn,
            float metallic,
            float normalStrength,
            Func<float, float, Color> emissionFn = null)
        {
            int n = size;
            var heights = new float[n * n];
            var colors = new Color[n * n];
            var masks = new Color[n * n];
            var emissions = emissionFn != null ? new Color[n * n] : null;

            for (int y = 0; y < n; y++)
            {
                float v = (y + 0.5f) / n;
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n;
                    int i = y * n + x;
                    float h = Mathf.Clamp01(heightFn(u, v));
                    heights[i] = h;
                    colors[i] = colorFn(u, v);
                    float s = smoothFn != null ? Mathf.Clamp01(smoothFn(u, v)) : 0.5f;
                    masks[i] = new Color(metallic, 1f, h, s);
                    if (emissionFn != null) emissions[i] = emissionFn(u, v);
                }
            }

            var albedo = NewTex(n, false, "Albedo");
            albedo.SetPixels(colors);
            albedo.Apply(true, false);

            var normal = NewTex(n, true, "Normal");
            var nrm = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                int yu = (y + 1) % n;
                int yd = (y - 1 + n) % n;
                for (int x = 0; x < n; x++)
                {
                    int xr = (x + 1) % n;
                    int xl = (x - 1 + n) % n;
                    float dx = (heights[y * n + xr] - heights[y * n + xl]) * normalStrength;
                    float dy = (heights[yu * n + x] - heights[yd * n + x]) * normalStrength;
                    Vector3 vn = new Vector3(-dx, -dy, 1f).normalized;
                    // Desktop URP unpacks RGorAG as (alpha * red, green). With alpha = 1
                    // the usual RGB tangent-space encoding works for every graphics API,
                    // including platforms that fall back to plain RGB normals.
                    nrm[y * n + x] = new Color(vn.x * 0.5f + 0.5f, vn.y * 0.5f + 0.5f, vn.z * 0.5f + 0.5f, 1f);
                }
            }
            normal.SetPixels(nrm);
            normal.Apply(true, false);

            var mask = NewTex(n, true, "Mask");
            mask.SetPixels(masks);
            mask.Apply(true, false);

            Texture2D emissionTex = null;
            if (emissionFn != null)
            {
                emissionTex = NewTex(n, false, "Emission");
                emissionTex.SetPixels(emissions);
                emissionTex.Apply(true, false);
            }

            return new PbrTextureSet { Albedo = albedo, Normal = normal, Mask = mask, Emission = emissionTex };
        }

        static Texture2D NewTex(int size, bool linear, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, linear);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            return tex;
        }

        // ------------------------------------------------------------------ surface patterns
        public static PbrTextureSet Floor()
        {
            const int tiles = 4;
            return BuildSet(DefaultSize,
                (u, v) =>
                {
                    float tu = u * tiles, tv = v * tiles;
                    int ix = Mathf.FloorToInt(tu), iy = Mathf.FloorToInt(tv);
                    float fx = Frac(tu), fy = Frac(tv);
                    float groove = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
                    float grout = Mathf.SmoothStep(0.015f, 0.055f, groove);
                    float tileShade = 0.85f + Hash(ix, iy, 5) * 0.3f;
                    float n = Fbm(u, v, 8, 10, 4);
                    float fine = Fbm(u, v, 64, 21, 2);
                    Color baseCol = new Color(0.25f, 0.285f, 0.31f) * (0.72f + 0.35f * n) * tileShade;
                    Color grimeCol = new Color(0.09f, 0.085f, 0.075f);
                    Color rust = new Color(0.34f, 0.2f, 0.11f);
                    float rustMask = Mathf.SmoothStep(0.62f, 0.84f, Fbm(u, v, 5, 44, 4)) * 0.35f;
                    Color c = Mix(grimeCol, baseCol, grout);
                    c = Mix(c, rust, rustMask * grout);
                    c *= 0.9f + fine * 0.2f;
                    c.a = 1f;
                    return c;
                },
                (u, v) =>
                {
                    float tu = u * tiles, tv = v * tiles;
                    float fx = Frac(tu), fy = Frac(tv);
                    float groove = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
                    float grout = Mathf.SmoothStep(0.015f, 0.06f, groove);
                    float rivet = 0f;
                    float rx = Mathf.Min(fx, 1f - fx), ry = Mathf.Min(fy, 1f - fy);
                    float dx = rx - 0.12f, dy = ry - 0.12f;
                    float rd = Mathf.Sqrt(dx * dx + dy * dy);
                    rivet = 1f - Mathf.SmoothStep(0.012f, 0.024f, rd);
                    float n = Fbm(u, v, 16, 10, 3);
                    float h = 0.3f + grout * (0.42f + n * 0.16f) + rivet * 0.16f;
                    float crack = Mathf.Abs(Fbm(u, v, 10, 77, 2) - 0.5f);
                    h -= (1f - Mathf.SmoothStep(0f, 0.018f, crack)) * 0.06f * grout;
                    return h;
                },
                (u, v) =>
                {
                    float n = Fbm(u, v, 12, 10, 3);
                    float tu = u * tiles, tv = v * tiles;
                    float fx = Frac(tu), fy = Frac(tv);
                    float groove = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
                    float grout = Mathf.SmoothStep(0.015f, 0.06f, groove);
                    return Mathf.Lerp(0.16f, 0.5f + n * 0.3f, grout);
                },
                0.35f, 2.4f);
        }

        public static PbrTextureSet WallSteel()
        {
            return BuildSet(DefaultSize,
                (u, v) =>
                {
                    float seamV = LineMask(u, 0.5f, 0.012f);
                    float seamH = LineMask(v, 0.5f, 0.01f);
                    float seam = Mathf.Max(seamV, seamH);
                    float n = Fbm(u, v, 8, 31, 4);
                    float streak = Fbm(u, v, 4, 9, 2);
                    float brushed = TileNoise(u * 0.15f, v, 96, 17) * 0.5f + TileNoise(u, v, 48, 61) * 0.5f;
                    Color steel = new Color(0.2f, 0.29f, 0.38f);
                    Color dark = new Color(0.07f, 0.1f, 0.14f);
                    Color rust = new Color(0.3f, 0.19f, 0.11f);
                    Color c = steel * (0.72f + 0.35f * n) * (0.9f + 0.18f * brushed);
                    c = Mix(c, dark, seam * 0.8f);
                    float rustMask = Mathf.SmoothStep(0.6f, 0.85f, streak) * 0.45f;
                    c = Mix(c, rust, rustMask * (1f - seam));
                    float topEdge = Band(v, 0f, 0.012f);
                    c = Mix(c, new Color(0.1f, 0.13f, 0.17f), topEdge);
                    c.a = 1f;
                    return c;
                },
                (u, v) =>
                {
                    float seam = Mathf.Max(LineMask(u, 0.5f, 0.012f), LineMask(v, 0.5f, 0.01f));
                    float h = 0.62f - seam * 0.34f;
                    // panel rivets
                    for (int sy = 0; sy < 2; sy++)
                    {
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float pu = sx + 0.5f, pv = sy + 0.5f;
                            float du = WrapDelta(Frac(u), Frac(pu * 0.5f)) * 0.5f;
                            float dv = WrapDelta(v, pv * 0.5f);
                            float[] ox = { -0.18f, 0.18f };
                            float[] oy = { -0.17f, 0.17f };
                            for (int a = 0; a < 2; a++)
                                for (int b = 0; b < 2; b++)
                                {
                                    float ddx = u - ((sx * 0.5f) + 0.5f + ox[a]);
                                    float ddy = v - ((sy * 0.5f) + 0.5f + oy[b]);
                                    float d = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                                    h += (1f - Mathf.SmoothStep(0.006f, 0.014f, d)) * 0.1f;
                                }
                        }
                    }
                    h += Fbm(u, v, 32, 12, 2) * 0.06f;
                    return h;
                },
                (u, v) =>
                {
                    float n = Fbm(u, v, 12, 31, 3);
                    float seam = Mathf.Max(LineMask(u, 0.5f, 0.012f), LineMask(v, 0.5f, 0.01f));
                    return Mathf.Lerp(0.52f + n * 0.3f, 0.2f, seam);
                },
                0.85f, 2.8f);
        }

        public static PbrTextureSet WallEnergy()
        {
            Func<float, float, float> circuit = (u, v) =>
            {
                float m = 0f;
                // main grid lines
                m = Mathf.Max(m, LineMask(u, 0.25f, 0.012f));
                m = Mathf.Max(m, LineMask(u, 0.75f, 0.012f));
                m = Mathf.Max(m, LineMask(v, 0.5f, 0.01f));
                // secondary traces
                m = Mathf.Max(m, LineMask(u, 0.5f, 0.006f) * Band(v, 0.25f, 0.14f));
                m = Mathf.Max(m, LineMask(v, 0.2f, 0.008f) * Band(u, 0.25f, 0.2f));
                m = Mathf.Max(m, LineMask(v, 0.8f, 0.008f) * Band(u, 0.75f, 0.2f));
                // diagonal braces
                float d1 = Mathf.Abs(Frac(u + v) - 0.5f);
                m = Mathf.Max(m, (1f - Mathf.SmoothStep(0.004f, 0.014f, d1)) * 0.55f * (v > 0.55f && v < 0.9f ? 1f : 0f));
                // nodes
                float[] nx = { 0.25f, 0.75f, 0.5f };
                float[] ny = { 0.25f, 0.75f, 0.5f };
                for (int i = 0; i < 3; i++)
                {
                    float dx = WrapDelta(u, nx[i]);
                    float dy = WrapDelta(v, ny[i]);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    m = Mathf.Max(m, 1f - Mathf.SmoothStep(0.015f, 0.03f, d));
                }
                return Mathf.Clamp01(m);
            };

            return BuildSet(DefaultSize,
                (u, v) =>
                {
                    float c = circuit(u, v);
                    float n = Fbm(u, v, 8, 51, 4);
                    Color dark = new Color(0.08f, 0.06f, 0.15f) * (0.75f + 0.5f * n);
                    Color line = new Color(0.33f, 0.2f, 0.55f);
                    Color col = Mix(dark, line, c);
                    col.a = 1f;
                    return col;
                },
                (u, v) =>
                {
                    float c = circuit(u, v);
                    float n = Fbm(u, v, 16, 8, 2);
                    return 0.42f + n * 0.12f + c * 0.18f - Fbm(u, v, 5, 92, 2) * 0.06f;
                },
                (u, v) => 0.52f + Fbm(u, v, 12, 3, 2) * 0.28f,
                0.8f, 2.2f,
                (u, v) =>
                {
                    float c = circuit(u, v);
                    float glow = Mathf.Pow(c, 1.4f);
                    Color a = new Color(0.62f, 0.32f, 1f);
                    Color b = new Color(0.35f, 0.85f, 1f);
                    Color e = Mix(a, b, Mathf.Clamp01(circuit(u * 0.5f + 0.2f, v * 0.5f) * 1.5f));
                    return new Color(e.r * glow, e.g * glow, e.b * glow, 1f);
                });
        }

        public static PbrTextureSet WallIndustrial()
        {
            Func<float, float, float> stripe = (u, v) =>
            {
                if (v > 0.2f) return 0f;
                float s = Frac((u + v) * 6f);
                return s < 0.5f ? 1f : 0f;
            };
            return BuildSet(DefaultSize,
                (u, v) =>
                {
                    float n = Fbm(u, v, 8, 12, 4);
                    float scratches = Fbm(u, v, 40, 3, 2);
                    bool stripeZone = v < 0.2f;
                    Color amber = new Color(0.3f, 0.21f, 0.1f) * (0.72f + 0.4f * n);
                    Color seamCol = new Color(0.07f, 0.055f, 0.035f);
                    Color c;
                    if (stripeZone)
                    {
                        bool yellow = stripe(u, v) > 0.5f;
                        Color y = new Color(0.86f, 0.65f, 0.12f) * (0.75f + 0.3f * scratches);
                        Color k = new Color(0.05f, 0.05f, 0.055f);
                        c = yellow ? y : k;
                        float edge = Mathf.Abs(v - 0.2f);
                        c = Mix(c, seamCol, 1f - Mathf.SmoothStep(0.0f, 0.014f, edge));
                    }
                    else
                    {
                        c = amber;
                        float seam = Mathf.Max(LineMask(u, 0.5f, 0.01f), LineMask(v, 0.5f, 0.01f) * (v > 0.23f ? 1f : 0f));
                        c = Mix(c, seamCol, seam * 0.75f);
                        float wear = Mathf.SmoothStep(0.62f, 0.82f, n);
                        c = Mix(c, new Color(0.5f, 0.37f, 0.2f), wear * 0.3f);
                    }
                    float grime = Mathf.SmoothStep(0.5f, 0.8f, Fbm(u, v, 16, 31, 3));
                    c = Mix(c, c * 0.55f, grime * 0.5f);
                    c.a = 1f;
                    return c;
                },
                (u, v) =>
                {
                    if (v < 0.2f)
                    {
                        return 0.42f + (stripe(u, v) > 0.5f ? 0.03f : 0f) + Fbm(u, v, 48, 5, 2) * 0.08f;
                    }
                    float seam = Mathf.Max(LineMask(u, 0.5f, 0.01f), LineMask(v, 0.5f, 0.01f));
                    float h = 0.6f - seam * 0.3f;
                    // vents
                    float vent = Band(u, 0.25f, 0.14f) * Band(v, 0.38f, 0.1f) * (Frac(v * 48f) < 0.45f ? 1f : 0f);
                    h -= vent * 0.22f;
                    h += Fbm(u, v, 24, 7, 2) * 0.08f;
                    return h;
                },
                (u, v) =>
                {
                    float n = Fbm(u, v, 12, 12, 3);
                    float seam = Mathf.Max(LineMask(u, 0.5f, 0.01f), LineMask(v, 0.5f, 0.01f));
                    float baseS = v < 0.2f ? 0.42f + n * 0.16f : 0.4f + n * 0.28f;
                    return Mathf.Lerp(baseS, 0.14f, seam * 0.7f);
                },
                0.65f, 2.6f);
        }

        public static PbrTextureSet Ceiling()
        {
            return BuildSet(DefaultSize,
                (u, v) =>
                {
                    float n = Fbm(u, v, 6, 82, 4);
                    float fine = Fbm(u, v, 48, 3, 2);
                    float seam = Mathf.Max(LineMask(u, 0.5f, 0.012f), LineMask(v, 0.5f, 0.012f));
                    float border = Mathf.Max(LineMask(u, 0f, 0.014f), LineMask(v, 0f, 0.014f));
                    Color baseCol = new Color(0.11f, 0.13f, 0.16f) * (0.7f + 0.55f * n) * (0.9f + 0.2f * fine);
                    Color dark = new Color(0.035f, 0.045f, 0.055f);
                    Color c = Mix(baseCol, dark, Mathf.Max(seam, border) * 0.8f);
                    // perforated dots
                    float px = Frac(u * 24f) - 0.5f, py = Frac(v * 24f) - 0.5f;
                    float dot = 1f - Mathf.SmoothStep(0.14f, 0.26f, Mathf.Sqrt(px * px + py * py));
                    if (u > 0.12f && u < 0.88f && v > 0.12f && v < 0.88f) c = Mix(c, dark, dot * 0.45f);
                    c.a = 1f;
                    return c;
                },
                (u, v) =>
                {
                    float seam = Mathf.Max(LineMask(u, 0.5f, 0.012f), LineMask(v, 0.5f, 0.012f));
                    float border = Mathf.Max(LineMask(u, 0f, 0.014f), LineMask(v, 0f, 0.014f));
                    float h = 0.55f - Mathf.Max(seam, border) * 0.42f;
                    float px = Frac(u * 24f) - 0.5f, py = Frac(v * 24f) - 0.5f;
                    float dot = 1f - Mathf.SmoothStep(0.14f, 0.26f, Mathf.Sqrt(px * px + py * py));
                    if (u > 0.12f && u < 0.88f && v > 0.12f && v < 0.88f) h -= dot * 0.12f;
                    h += Fbm(u, v, 24, 9, 2) * 0.05f;
                    return h;
                },
                (u, v) => 0.24f + Fbm(u, v, 12, 82, 2) * 0.2f,
                0.7f, 2.2f);
        }

        public static PbrTextureSet HazardStripes()
        {
            return BuildSet(256,
                (u, v) =>
                {
                    float s = Frac((u + v) * 5f);
                    bool yellow = s < 0.5f;
                    float n = Fbm(u, v, 12, 7, 4);
                    float scratch = Mathf.SmoothStep(0.58f, 0.82f, Fbm(u, v, 36, 19, 2));
                    Color y = new Color(0.88f, 0.66f, 0.1f) * (0.8f + 0.25f * n);
                    Color k = new Color(0.055f, 0.055f, 0.06f) * (0.8f + 0.4f * n);
                    Color c = yellow ? y : k;
                    c = Mix(c, new Color(0.22f, 0.2f, 0.18f), scratch * 0.35f);
                    c.a = 1f;
                    return c;
                },
                (u, v) =>
                {
                    float s = Frac((u + v) * 5f);
                    float edge = Mathf.Min(Mathf.Min(s, 1f - s), Mathf.Abs(s - 0.5f));
                    return 0.42f + Fbm(u, v, 20, 11, 2) * 0.08f - (edge < 0.05f ? 0.05f : 0f);
                },
                (u, v) => 0.3f + Fbm(u, v, 12, 7, 2) * 0.25f,
                0.3f, 1.6f);
        }

        public static PbrTextureSet BrushedMetal(Color baseCol, float metallic, float smoothness, int seed)
        {
            return BuildSet(256,
                (u, v) =>
                {
                    float brushed = TileNoise(u * 0.1f, v, 128, seed) * 0.55f + TileNoise(u, v, 32, seed + 5) * 0.45f;
                    float n = Fbm(u, v, 8, seed + 2, 3);
                    float scratches = Mathf.SmoothStep(0.7f, 0.88f, Fbm(u, v, 48, seed + 9, 2));
                    Color c = baseCol * (0.65f + 0.45f * n) * (0.82f + 0.3f * brushed);
                    c = Mix(c, baseCol * 1.45f, scratches * 0.35f);
                    c.a = 1f;
                    return c;
                },
                (u, v) =>
                {
                    float brushed = TileNoise(u * 0.1f, v, 128, seed) * 0.5f + TileNoise(u, v, 32, seed + 5) * 0.5f;
                    return 0.45f + brushed * 0.12f + Fbm(u, v, 12, seed, 2) * 0.08f;
                },
                (u, v) =>
                {
                    float brushed = TileNoise(u * 0.1f, v, 128, seed) * 0.5f + TileNoise(u, v, 32, seed + 5) * 0.5f;
                    return Mathf.Clamp01(smoothness - 0.12f + brushed * 0.25f);
                },
                metallic, 1.4f);
        }

        public static PbrTextureSet Armor(Color baseCol, int seed)
        {
            return BuildSet(256,
                (u, v) =>
                {
                    float n = Fbm(u, v, 10, seed, 4);
                    float scratches = Mathf.SmoothStep(0.68f, 0.86f, Fbm(u, v, 40, seed + 7, 2));
                    float seam = Mathf.Max(LineMask(u, 0.5f, 0.016f), LineMask(v, 0.5f, 0.016f));
                    Color c = baseCol * (0.7f + 0.45f * n);
                    c = Mix(c, baseCol * 0.4f, seam * 0.75f);
                    c = Mix(c, baseCol * 1.5f + new Color(0.08f, 0.08f, 0.08f), scratches * 0.4f);
                    // painted stripe accent
                    float stripe = (u > 0.08f && u < 0.2f) ? 0.8f : 0f;
                    c = Mix(c, new Color(0.9f, 0.55f, 0.12f), stripe * (0.6f + 0.3f * n));
                    c.a = 1f;
                    return c;
                },
                (u, v) =>
                {
                    float seam = Mathf.Max(LineMask(u, 0.5f, 0.016f), LineMask(v, 0.5f, 0.016f));
                    return 0.52f - seam * 0.28f + Fbm(u, v, 28, seed + 1, 2) * 0.07f;
                },
                (u, v) =>
                {
                    float n = Fbm(u, v, 12, seed, 3);
                    return 0.45f + n * 0.25f;
                },
                0.65f, 2.0f);
        }

        public static PbrTextureSet Crate()
        {
            return BuildSet(256,
                (u, v) =>
                {
                    float n = Fbm(u, v, 8, 63, 4);
                    float frame = Mathf.Max(
                        1f - Mathf.SmoothStep(0.02f, 0.07f, Mathf.Min(u, 1f - u)),
                        1f - Mathf.SmoothStep(0.02f, 0.07f, Mathf.Min(v, 1f - v)));
                    float cross = Mathf.Min(
                        Mathf.Abs(Frac(u + v) - 0.5f),
                        Mathf.Abs(Frac(u - v) - 0.5f));
                    float brace = 1f - Mathf.SmoothStep(0.025f, 0.06f, cross);
                    Color body = new Color(0.23f, 0.25f, 0.24f) * (0.7f + 0.45f * n);
                    Color frameCol = new Color(0.42f, 0.31f, 0.12f) * (0.7f + 0.35f * n);
                    Color c = Mix(body, frameCol, Mathf.Clamp01(frame + brace * 0.85f));
                    c.a = 1f;
                    return c;
                },
                (u, v) =>
                {
                    float frame = Mathf.Max(
                        1f - Mathf.SmoothStep(0.02f, 0.07f, Mathf.Min(u, 1f - u)),
                        1f - Mathf.SmoothStep(0.02f, 0.07f, Mathf.Min(v, 1f - v)));
                    float cross = Mathf.Min(Mathf.Abs(Frac(u + v) - 0.5f), Mathf.Abs(Frac(u - v) - 0.5f));
                    float brace = 1f - Mathf.SmoothStep(0.025f, 0.06f, cross);
                    float h = 0.4f + (frame + brace * 0.8f) * 0.2f + Fbm(u, v, 24, 63, 2) * 0.07f;
                    // rivets
                    float[] r = { 0.12f, 0.88f };
                    foreach (float rx in r)
                        foreach (float ry in r)
                        {
                            float d = Mathf.Sqrt((u - rx) * (u - rx) + (v - ry) * (v - ry));
                            h += (1f - Mathf.SmoothStep(0.012f, 0.026f, d)) * 0.12f;
                        }
                    return h;
                },
                (u, v) => 0.4f + Fbm(u, v, 12, 63, 2) * 0.25f,
                0.55f, 2.2f);
        }

        // ------------------------------------------------------------------ utility textures
        public static Texture2D SoftCircle(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D BulletCrack(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float spikes = 0.45f + 0.22f * Mathf.Sin(ang * 5f + 0.7f) + 0.12f * Mathf.Sin(ang * 11f);
                    float mask = Mathf.Clamp01((spikes - d) * 6f);
                    float core = Mathf.Clamp01((0.28f - d) * 9f);
                    float a = Mathf.Clamp01(mask * 0.85f + core);
                    px[y * size + x] = new Color(core > 0.3f ? 0.05f : 0.02f, 0.02f, 0.015f, a);
                }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }
    }
}
