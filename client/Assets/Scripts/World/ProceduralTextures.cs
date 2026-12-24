using System;
using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    /// <summary>Generates all surface detail at runtime, so the project is self-contained and needs no imported art.</summary>
    public static class ProceduralTextures
    {
        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static void Reset()
        {
            cache.Clear();
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFF) / 16777215f;
            }
        }

        private static float Smooth(float t) { return t * t * (3f - 2f * t); }

        private static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float fx = Smooth(x - xi);
            float fy = Smooth(y - yi);
            float a = Hash(xi, yi, seed);
            float b = Hash(xi + 1, yi, seed);
            float c = Hash(xi, yi + 1, seed);
            float d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static Texture2D Make(string key, int width, int height, Func<int, int, Color> pixel, bool repeat = true)
        {
            Texture2D cached;
            if (cache.TryGetValue(key, out cached) && cached != null) return cached;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.name = key;
            tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            var data = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    data[y * width + x] = pixel(x, y);
                }
            }
            tex.SetPixels(data);
            tex.Apply(true, true);
            cache[key] = tex;
            return tex;
        }

        /// <summary>Glossy modular deck tiles with inset seams, corner brackets and a fine brushed grain.</summary>
        public static Texture2D Floor(string key, Color baseColor, Color seamColor, Color accent, int cells = 4, int seed = 1)
        {
            return Make("floor_" + key, 512, 512, (x, y) =>
            {
                float u = (x + 0.5f) / 512f * cells;
                float v = (y + 0.5f) / 512f * cells;
                float fu = u - Mathf.Floor(u);
                float fv = v - Mathf.Floor(v);
                float du = Mathf.Min(fu, 1f - fu);
                float dv = Mathf.Min(fv, 1f - fv);
                float edge = Mathf.Min(du, dv) * 512f / cells;
                float n = ValueNoise(x * 0.035f, y * 0.11f, seed) * 0.5f + ValueNoise(x * 0.16f, y * 0.16f, seed + 3) * 0.5f;
                float grain = Hash(x, y / 2, seed + 9) * 0.025f;
                Color c = baseColor * (0.80f + n * 0.30f + grain);
                float seam = Mathf.Clamp01(1f - edge / 2.2f);
                c = Color.Lerp(c, seamColor * 0.42f, seam * 0.80f);
                // Recessed inner bevel gives each plate physical thickness under point lights.
                float inner = Mathf.Clamp01((edge - 4f) / 9f);
                c *= Mathf.Lerp(1.13f, 1f, inner);
                // Corner brackets, repeated per plate for a technical deck look.
                float cornerX = Mathf.Min(fu, 1f - fu);
                float cornerY = Mathf.Min(fv, 1f - fv);
                if (cornerX > 0.075f && cornerX < 0.105f && cornerY < 0.045f) c += accent * 0.55f;
                if (cornerY > 0.075f && cornerY < 0.105f && cornerX < 0.045f) c += accent * 0.55f;
                // Occasional tiny status pips.
                if (cornerX > 0.5f && cornerX < 0.512f && cornerY > 0.06f && cornerY < 0.072f) c += accent * 0.55f;
                c.a = 1f;
                return c;
            });
        }

        public static Texture2D Wall(string key, Color baseColor, Color seamColor, Color highlight, int seed = 5)
        {
            return Make("wall_" + key, 512, 512, (x, y) =>
            {
                float u = (x + 0.5f) / 512f * 2f;
                float v = (y + 0.5f) / 512f * 2f;
                float fu = u - Mathf.Floor(u);
                float fv = v - Mathf.Floor(v);
                float du = Mathf.Min(fu, 1f - fu) * 256f;
                float dv = Mathf.Min(fv, 1f - fv) * 256f;
                float brush = ValueNoise(x * 0.045f, y * 0.60f, seed) * 0.55f + ValueNoise(x * 0.20f, y * 1.4f, seed + 7) * 0.45f;
                Color c = baseColor * (0.78f + brush * 0.38f);
                float seam = Mathf.Clamp01(1f - Mathf.Min(du, dv) / 2.6f);
                c = Color.Lerp(c, seamColor, seam * 0.86f);
                if (du > 5f && du < 7f && fv > 0.15f && fv < 0.82f) c += highlight * 0.15f;
                if (dv > 5f && dv < 7f && fu > 0.12f && fu < 0.72f) c += highlight * 0.10f;
                // little rivet / diagnostic dot near each panel corner
                Vector2 a = new Vector2(fx(u) - 0.08f, fy(v) - 0.08f);
                if (a.sqrMagnitude < 0.00035f) c += highlight * 0.55f;
                c.a = 1f;
                return c;
            });
        }

        private static float fx(float u) { return u - Mathf.Floor(u); }
        private static float fy(float v) { return v - Mathf.Floor(v); }

        public static Texture2D Ceiling(string key, Color baseColor, Color seamColor, Color accent)
        {
            return Make("ceiling_" + key, 512, 512, (x, y) =>
            {
                float u = (x + 0.5f) / 512f * 4f;
                float v = (y + 0.5f) / 512f * 4f;
                float fu = u - Mathf.Floor(u);
                float fv = v - Mathf.Floor(v);
                float du = Mathf.Min(fu, 1f - fu) * 128f;
                float dv = Mathf.Min(fv, 1f - fv) * 128f;
                float d = Mathf.Min(du, dv);
                float n = ValueNoise(x * 0.05f, y * 0.05f, 14);
                Color c = baseColor * (0.76f + n * 0.28f);
                c = Color.Lerp(c, seamColor, Mathf.Clamp01(1f - d / 2.2f) * 0.88f);
                float dx = (fu - 0.5f) * 128f;
                float dy = (fv - 0.5f) * 128f;
                float ring = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 11f);
                if (ring < 1.4f) c += accent * 0.20f;
                c.a = 1f;
                return c;
            });
        }

        /// <summary>Wide orbital desktop wallpaper for the dual monitors.</summary>
        public static Texture2D Wallpaper(int variant, Color accentA, Color accentB)
        {
            int w = 1024, h = 576;
            return Make("wallpaper_" + variant, w, h, (x, y) =>
            {
                float u = (x + 0.5f) / w;
                float v = (y + 0.5f) / h;
                float horizon = 0.38f;
                Color top = new Color(0.009f, 0.018f, 0.048f);
                Color low = new Color(0.022f, 0.048f, 0.105f);
                Color c = Color.Lerp(low, top, Mathf.SmoothStep(0.18f, 0.95f, v));
                // faint horizon glow band
                c += accentB * 0.075f * Mathf.Exp(-Mathf.Pow((v - horizon) * 11f, 2f));
                // stars
                float starSeed = Hash(x / 2, y / 2, 847 + variant);
                if (starSeed > 0.9972f && v > horizon) c += Color.white * (0.4f + starSeed * 20f);
                // giant banded orb below the horizon: synthwave sunset, but cool and spatial
                float cx = variant == 0 ? 0.68f : 0.33f;
                float cy = variant == 0 ? 0.56f : 0.57f;
                float rr = variant == 0 ? 0.26f : 0.21f;
                float dx = (u - cx) * (w / (float)h);
                float dy = v - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist < rr)
                {
                    float g = Mathf.Clamp01(1f - dist / rr);
                    Color orb = Color.Lerp(accentB * 0.65f, accentA * 1.25f, Mathf.Pow(g, 1.5f));
                    float bands = Mathf.Sin((v - cy) * 310f + Mathf.Sin(u * 8f) * 1.5f);
                    float cut = Mathf.SmoothStep(0.44f, 0.72f, -dy / rr + 0.38f);
                    float scan = Mathf.Sin((v - cy) * 420f) * 0.5f + 0.5f;
                    float slice = scan > 0.73f ? 0f : 1f;
                    float alpha = Mathf.Clamp01((rr - dist) * 70f) * Mathf.Lerp(1f, slice, cut);
                    orb *= 0.78f + 0.22f * bands;
                    c = Color.Lerp(c, orb, alpha * (1f - cut * 0.26f));
                }
                // glowing rim around orb
                float rim = Mathf.Exp(-Mathf.Pow((dist - rr) * 46f, 2f));
                c += accentA * rim * 0.30f;
                // perspective grid floor
                if (v < horizon)
                {
                    float t = (horizon - v) / horizon;
                    float depth = 1f / Mathf.Max(0.055f, t + 0.045f);
                    float lineX = Mathf.Abs(Mathf.Repeat(((u - 0.5f) * depth * 2.8f) + 0.5f, 1f) - 0.5f);
                    float lineD = Mathf.Abs(Mathf.Repeat(depth * 0.95f, 1f) - 0.5f);
                    float glowX = Mathf.Clamp01(1f - lineX / 0.035f);
                    float glowD = Mathf.Clamp01(1f - lineD / 0.070f);
                    float fade = Mathf.SmoothStep(0f, 0.5f, t) * Mathf.Clamp01(t * 5f);
                    Color gridCol = Color.Lerp(accentA, accentB, u);
                    c += gridCol * Mathf.Max(glowX, glowD * 0.72f) * fade * (0.38f + (1f - t) * 0.28f);
                    c += accentB * 0.14f * (1f - t) * (1f - t);
                }
                // scanlines
                c *= 0.94f + 0.06f * Mathf.Sin(y * Mathf.PI);
                // subtle vignette
                float vig = Mathf.Clamp01(1f - 1.35f * ((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)));
                c *= Mathf.Lerp(0.72f, 1f, vig);
                c.a = 1f;
                return c;
            }, false);
        }

        public static Texture2D Planet(string key, Color dark, Color mid, Color light, Color glow, int seed)
        {
            int w = 512, h = 256;
            return Make("planet_" + key, w, h, (x, y) =>
            {
                float u = (x + 0.5f) / w;
                float v = (y + 0.5f) / h;
                float lat = (v - 0.5f) * 2f;
                float warped = v + 0.055f * Mathf.Sin(u * Mathf.PI * 2f * 3f + Mathf.Sin(v * 14f + seed)) + 0.018f * (ValueNoise(u * 12f, v * 24f, seed) - 0.5f);
                float bands = 0.5f + 0.5f * Mathf.Sin(warped * 62f + seed * 1.37f) * Mathf.Sin(warped * 27f + 1.4f);
                float fine = ValueNoise(u * 52f + Mathf.Sin(warped * 11f) * 2.5f, warped * 95f, seed + 8);
                float cloud = Mathf.SmoothStep(0.51f, 0.74f, ValueNoise(u * 15f + warped * 6f, warped * 44f, seed + 13));
                Color c = Color.Lerp(dark, mid, Mathf.Clamp01(bands * 0.78f + fine * 0.28f));
                c = Color.Lerp(c, light, cloud * 0.28f + Mathf.Clamp01((bands - 0.66f) * 1.2f) * 0.35f);
                // glowing storm / city-lights porthole
                Vector2 spot = new Vector2((u - 0.64f) * 2f, (v - 0.56f));
                float spotD = spot.x * spot.x + spot.y * spot.y;
                c += glow * Mathf.Exp(-spotD * 26f) * 0.65f * (0.7f + 0.3f * fine);
                // soft terminator, darker near the lower-left
                float shade = Mathf.Clamp01(0.32f + 0.86f * (1f - Mathf.Abs(lat)) * (0.64f + 0.36f * Mathf.Sin((u + 0.1f) * Mathf.PI)));
                c *= shade;
                c.a = 1f;
                return c;
            }, false);
        }

        public static Texture2D Terminal(string key, Color ink, Color accent, Color secondary)
        {
            int w = 512, h = 512;
            return Make("terminal_" + key, w, h, (x, y) =>
            {
                float u = (x + 0.5f) / w;
                float v = (y + 0.5f) / h;
                Color c = ink * (0.8f + 0.2f * v);
                float gx = Mathf.Abs(Mathf.Repeat(u * 8f, 1f) - 0.5f);
                float gy = Mathf.Abs(Mathf.Repeat(v * 8f, 1f) - 0.5f);
                if (Mathf.Min(gx, gy) < 0.018f) c += accent * 0.10f;
                // horizontal telemetry bars
                for (int i = 0; i < 8; i++)
                {
                    float yy = 0.16f + i * 0.072f;
                    float len = 0.22f + 0.46f * Hash(i, 7, 19);
                    if (Mathf.Abs(v - yy) < 0.016f && u > 0.12f && u < 0.12f + len)
                    {
                        c = Color.Lerp(accent, secondary, i % 3 == 0 ? 0.7f : 0.15f) * (0.72f + 0.25f * Mathf.Sin(u * 28f));
                    }
                }
                // ring chart in the lower third
                float dx = (u - 0.5f) * (w / (float)h);
                float dy = v - 0.74f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < 0.20f && d > 0.155f)
                {
                    float ang = Mathf.Atan2(dy, dx);
                    if (ang > 0.6f && Mathf.Sin(y * 6f) > -0.1f) c = accent * 0.85f;
                    else c = Color.Lerp(c, accent, 0.22f);
                }
                c *= 0.94f + 0.06f * Mathf.Sin(y * Mathf.PI);
                c.a = 1f;
                return c;
            }, false);
        }

        /// <summary>Real PCB look: solder-mask base, fine copper traces, pads and vias. Used on hardware models instead of flat plastic colours.</summary>
        public static Texture2D Pcb(string key, Color baseColor, Color traceColor, Color padColor, int seed = 1)
        {
            return Make("pcb_" + key, 256, 256, (x, y) =>
            {
                float n = ValueNoise(x * 0.05f, y * 0.05f, seed) * 0.5f + ValueNoise(x * 0.28f, y * 0.28f, seed + 2) * 0.5f;
                Color c = baseColor * (0.80f + n * 0.30f);
                int cellX = x / 32;
                int cellY = y / 32;
                int lx = x % 32;
                int ly = y % 32;
                float h = Hash(cellX, cellY, seed + 11);
                float h2 = Hash(cellX, cellY, seed + 19);
                // Parallel buses with occasional 45-degree elbows and termination pads.
                bool track = false;
                if (h > 0.28f && (ly == 8 || ly == 10 || ly == 19)) track = true;
                if (h2 > 0.34f && (lx == 7 || lx == 9 || lx == 22)) track = true;
                if (track)
                {
                    float shimmer = 0.62f + 0.30f * Mathf.Sin((x + y) * 0.11f + cellX * 0.7f);
                    c = Color.Lerp(c, traceColor, 0.62f * shimmer);
                }
                else if ((lx == 12 || lx == 13) && (ly == 12 || ly == 13) || (lx == 25 && ly == 4) || (lx == 4 && ly == 23))
                {
                    c = Color.Lerp(c, padColor, 0.72f);
                }
                // Satin solder-mask speckle.
                c += new Color(1f, 1f, 1f) * (Hash(x, y, seed + 5) - 0.5f) * 0.012f;
                c.a = 1f;
                return c;
            });
        }

        /// <summary>Directional brushed-metal grain for IHS lids, heatspreaders and SSD shells.</summary>
        public static Texture2D Metal(string key, Color baseColor, int seed = 3, float contrast = 0.22f)
        {
            return Make("metal_" + key, 256, 256, (x, y) =>
            {
                float streak = Hash(x / 3, y, seed) * 0.55f + Hash(x, y / 2, seed + 7) * 0.25f + Hash(x / 11, y, seed + 3) * 0.20f;
                float fine = Hash(x, y, seed + 9);
                Color c = baseColor * (0.86f + contrast * (streak - 0.5f) * 2f + 0.035f * (fine - 0.5f));
                c.a = 1f;
                return c;
            });
        }

        /// <summary>Familiar Chinese Windows-style startup stages: black startup screen, blue starting screen, welcome and a normal desktop.</summary>
        public static Texture2D BootDisplay(int stage)
        {
            const float A = 1.18f / 0.535f; // horizontal world extent / vertical extent: keeps UI tiles square on the ultra-wide quad
            return Make("boot_display_stage_" + stage, 512, 256, (x, y) =>
            {
                float u = (x + 0.5f) / 512f;
                float v = (y + 0.5f) / 256f;
                Color c;
                if (stage == 0)
                {
                    // Plain black startup screen with a faint centered glow; the Chinese brand / loading text is an editable TextMesh overlay.
                    float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) * 2.2f + (v - 0.57f) * (v - 0.57f));
                    c = new Color(0.004f, 0.006f, 0.011f) + new Color(0.010f, 0.018f, 0.030f) * Mathf.Exp(-d * d * 7f);
                }
                else if (stage == 1)
                {
                    // Normal blue "starting" screen: white four-pane window emblem, soft glow and circular loader.
                    float g = Mathf.Clamp01(v * 0.76f + Mathf.Exp(-((u - 0.5f) * (u - 0.5f) * 1.5f + (v - 0.55f) * (v - 0.55f)) * 3.2f) * 0.32f);
                    c = Color.Lerp(new Color(0.012f, 0.26f, 0.60f), new Color(0.035f, 0.56f, 0.94f), g);
                    float dx = (u - 0.5f) * A;
                    float dy = v - 0.59f;
                    bool pane = Mathf.Abs(dx) > 0.006f && Mathf.Abs(dx) < 0.056f && Mathf.Abs(dy) > 0.006f && Mathf.Abs(dy) < 0.056f;
                    if (pane) c = Color.Lerp(c, new Color(0.96f, 0.99f, 1f), 0.985f);
                    float sy = v - 0.385f;
                    float ring = Mathf.Sqrt(dx * dx + sy * sy);
                    if (ring > 0.022f && ring < 0.028f) c = Color.Lerp(c, new Color(0.90f, 0.98f, 1f), 0.82f);
                }
                else if (stage == 2)
                {
                    // Blue welcome / login screen with a centered generic user avatar.
                    float wave = 0.5f + 0.5f * Mathf.Sin(u * 5.5f + v * 4.2f + Mathf.Sin(v * 8f) * 0.7f);
                    c = Color.Lerp(new Color(0.018f, 0.15f, 0.36f), new Color(0.075f, 0.48f, 0.86f), Mathf.Clamp01(v * 0.45f + wave * 0.46f + 0.09f));
                    c += new Color(0.02f, 0.08f, 0.13f) * Mathf.Exp(-((u - 0.57f) * (u - 0.57f) * 2f + (v - 0.55f) * (v - 0.55f) * 3f) * 7f);
                    float ax = (u - 0.5f) * A;
                    float ay = v - 0.615f;
                    float ar = Mathf.Sqrt(ax * ax + ay * ay);
                    if (ar < 0.061f) c = new Color(0.88f, 0.95f, 1f);
                    if (ar < 0.055f) c = new Color(0.79f, 0.90f, 0.985f);
                    Color userInk = new Color(0.08f, 0.30f, 0.57f);
                    if (ay > 0.003f && Mathf.Sqrt(ax * ax + (ay - 0.014f) * (ay - 0.014f)) < 0.024f) c = userInk;
                    float ex = ax / 0.048f;
                    float ey = (ay + 0.040f) / 0.038f;
                    if (ar < 0.055f && ex * ex + ey * ey < 1f) c = userInk;
                }
                else
                {
                    // Desktop: bright blue folded-ribbon wallpaper, six familiar desktop icons and a Windows-style taskbar.
                    float w1 = Mathf.Sin((u * 2.0f + v * 2.8f) * 5.3f + Mathf.Sin(v * 7.5f + 1.2f) * 0.7f);
                    float w2 = Mathf.Sin((u * 4.1f - v * 1.9f) * 4.4f + 1.1f);
                    float bands = 0.5f + 0.28f * w1 + 0.22f * w2;
                    c = Color.Lerp(new Color(0.018f, 0.16f, 0.43f), new Color(0.055f, 0.48f, 0.87f), Mathf.Clamp01(bands));
                    float hi = Mathf.Pow(Mathf.Max(0f, Mathf.Sin((u * 1.65f + v * 2.9f) * 4.8f + Mathf.Sin(v * 6.2f) * 0.8f)), 10f);
                    c += new Color(0.14f, 0.29f, 0.44f) * hi;
                    c += new Color(0.020f, 0.085f, 0.14f) * Mathf.Exp(-(Mathf.Pow((u - 0.58f) * A, 2f) * 2f + (v - 0.55f) * (v - 0.55f) * 2.4f) * 5f);

                    // Six desktop shortcuts in a two-column grid (labels are upright Chinese TextMesh objects).
                    float[] iconU = { 0.072f, 0.155f };
                    float[] iconV = { 0.805f, 0.625f, 0.445f };
                    for (int col = 0; col < 2; col++)
                    {
                        for (int row = 0; row < 3; row++)
                        {
                            float dx = (u - iconU[col]) * A;
                            float dy = v - iconV[row];
                            float corner = Mathf.Max(Mathf.Abs(dx) - 0.035f, 0f) + Mathf.Max(Mathf.Abs(dy) - 0.035f, 0f);
                            if (Mathf.Abs(dx) >= 0.045f || Mathf.Abs(dy) >= 0.045f || corner > 0.010f) continue;
                            Color tile = new Color(0.88f, 0.94f, 0.985f);
                            if (col == 1 && row == 1) tile = new Color(0.80f, 0.93f, 0.98f);
                            if (col == 1 && row == 2) tile = new Color(0.86f, 0.91f, 0.97f);
                            c = Color.Lerp(c, tile, 0.94f);
                            Color ink = new Color(0.08f, 0.31f, 0.68f);
                            if (col == 0 && row == 0)
                            {
                                // 此电脑 — monitor and stand
                                if (Mathf.Abs(dx) < 0.028f && dy > -0.013f && dy < 0.022f) c = ink;
                                if (Mathf.Abs(dx) < 0.021f && dy > -0.006f && dy < 0.015f) c = new Color(0.43f, 0.75f, 1f);
                                if (Mathf.Abs(dx) < 0.010f && dy <= -0.018f && dy > -0.030f) c = ink;
                                if (Mathf.Abs(dx) < 0.030f && Mathf.Abs(dy + 0.032f) < 0.004f) c = ink;
                            }
                            else if (col == 0 && row == 1)
                            {
                                // 回收站 — translucent blue bin with lid
                                if (Mathf.Abs(dx) < 0.023f && dy > -0.032f && dy < 0.017f) c = new Color(0.35f, 0.51f, 0.66f);
                                if (Mathf.Abs(dx) < 0.029f && dy > 0.017f && dy < 0.026f) c = new Color(0.25f, 0.42f, 0.58f);
                                if (Mathf.Abs(dx) < 0.004f && dy > -0.023f && dy < 0.007f) c = new Color(0.82f, 0.93f, 1f);
                                if (Mathf.Abs(Mathf.Abs(dx) - 0.011f) < 0.003f && dy > -0.023f && dy < 0.007f) c = new Color(0.65f, 0.82f, 0.95f);
                            }
                            else if (col == 0 && row == 2)
                            {
                                // 浏览器 — blue swirl browser icon
                                float rr = Mathf.Sqrt(dx * dx + dy * dy);
                                if (rr < 0.033f) c = new Color(0.05f, 0.48f, 0.94f);
                                if (rr < 0.024f && rr > 0.014f) c = new Color(0.15f, 0.79f, 0.98f);
                                if (rr < 0.014f) c = new Color(0.90f, 0.98f, 1f);
                            }
                            else if (col == 1 && row == 0)
                            {
                                // 文档 — white sheet with blue rule lines and a folded corner
                                if (Mathf.Abs(dx) < 0.026f && dy > -0.031f && dy < 0.028f) c = new Color(0.12f, 0.34f, 0.62f);
                                if (Mathf.Abs(dx) < 0.022f && dy > -0.027f && dy < 0.023f) c = Color.white;
                                if (Mathf.Abs(dx) < 0.015f && dy > -0.015f && dy < -0.011f) c = new Color(0.26f, 0.53f, 0.80f);
                                if (Mathf.Abs(dx) < 0.015f && dy > -0.004f && dy < 0.0f) c = new Color(0.26f, 0.53f, 0.80f);
                                if (Mathf.Abs(dx) < 0.015f && dy > 0.007f && dy < 0.011f) c = new Color(0.26f, 0.53f, 0.80f);
                            }
                            else if (col == 1 && row == 1)
                            {
                                // 图片 — framed landscape with sun
                                if (Mathf.Abs(dx) < 0.033f && Mathf.Abs(dy) < 0.027f) c = new Color(0.08f, 0.40f, 0.71f);
                                if (Mathf.Abs(dx) < 0.029f && Mathf.Abs(dy) < 0.023f) c = new Color(0.26f, 0.68f, 0.92f);
                                if (Mathf.Sqrt((dx + 0.016f) * (dx + 0.016f) + (dy - 0.010f) * (dy - 0.010f)) < 0.0065f) c = new Color(1f, 0.83f, 0.30f);
                                if (dy < 0.020f + dx * 0.75f && dy > -0.022f && dy < 0f && dx > -0.028f && dx < 0.012f) c = new Color(0.12f, 0.55f, 0.45f);
                                if (dy < 0.010f - dx * 0.65f && dy > -0.022f && dx > -0.004f && dx < 0.030f) c = new Color(0.06f, 0.38f, 0.48f);
                            }
                            else
                            {
                                // 设置 — gear
                                float rr = Mathf.Sqrt(dx * dx + dy * dy);
                                float ang = Mathf.Atan2(dy, dx);
                                Color gear = new Color(0.22f, 0.42f, 0.62f);
                                if (rr < 0.032f && rr > 0.026f && Mathf.Cos(ang * 8f) > 0.15f) c = gear;
                                if (rr < 0.026f && rr > 0.011f) c = gear;
                                if (rr <= 0.011f) c = new Color(0.30f, 0.69f, 0.96f);
                            }
                        }
                    }

                    // Taskbar across the bottom: start, search pill, pinned app tiles and system tray.
                    if (v < 0.112f)
                    {
                        c = Color.Lerp(new Color(0.022f, 0.075f, 0.14f), new Color(0.035f, 0.12f, 0.21f), v / 0.112f);
                        if (v > 0.108f) c = new Color(0.15f, 0.37f, 0.58f);
                        float sy = v - 0.058f;
                        float startX = (u - 0.046f) * A;
                        if (Mathf.Abs(startX) > 0.002f && Mathf.Abs(startX) < 0.019f && Mathf.Abs(sy) > 0.002f && Mathf.Abs(sy) < 0.019f)
                            c = Color.Lerp(c, new Color(0.24f, 0.82f, 1f), 0.96f);
                        if (u > 0.075f && u < 0.278f && v > 0.027f && v < 0.091f)
                        {
                            c = new Color(0.10f, 0.22f, 0.37f);
                            if (v > 0.085f) c = new Color(0.20f, 0.41f, 0.60f);
                            float mx = (u - 0.101f) * A;
                            float my = v - 0.064f;
                            float mr = Mathf.Sqrt(mx * mx + my * my);
                            if (mr < 0.011f && mr > 0.007f) c = new Color(0.70f, 0.84f, 0.96f);
                            if (mx > 0.007f && mx < 0.017f && Mathf.Abs(my + (mx - 0.008f)) < 0.0025f) c = new Color(0.70f, 0.84f, 0.96f);
                        }
                        float[] appU = { 0.313f, 0.356f, 0.399f, 0.442f, 0.485f };
                        for (int i = 0; i < appU.Length; i++)
                        {
                            float adx = (u - appU[i]) * A;
                            if (Mathf.Abs(adx) > 0.025f || Mathf.Abs(sy) > 0.026f) continue;
                            if (i == 0) { c = new Color(0.94f, 0.72f, 0.24f); if (sy > 0.006f && Mathf.Abs(adx) < 0.016f) c = new Color(1f, 0.86f, 0.42f); }
                            else if (i == 1) { c = new Color(0.06f, 0.48f, 0.93f); if (Mathf.Sqrt(adx * adx + sy * sy) < 0.013f) c = new Color(0.25f, 0.80f, 0.98f); }
                            else if (i == 2) { c = new Color(0.08f, 0.66f, 0.45f); if (Mathf.Abs(adx) < 0.012f && Mathf.Abs(sy) < 0.008f) c = new Color(0.82f, 0.99f, 0.90f); }
                            else if (i == 3) { c = new Color(0.55f, 0.34f, 0.78f); if (Mathf.Abs(adx) < 0.010f && Mathf.Abs(sy) < 0.010f) c = new Color(0.94f, 0.90f, 1f); }
                            else { c = new Color(0.20f, 0.58f, 0.72f); if (Mathf.Abs(adx) < 0.014f && Mathf.Abs(sy) < 0.004f) c = new Color(0.88f, 0.98f, 1f); }
                        }
                        for (int i = 0; i < 3; i++)
                        {
                            float tx = (u - (0.855f + i * 0.024f)) * A;
                            if (tx * tx + sy * sy < 0.007f * 0.007f) c = new Color(0.60f, 0.78f, 0.92f);
                        }
                    }
                }
                c.a = 1f;
                return c;
            }, false);
        }

        /// <summary>Portrait secondary monitor: matching blue lock-screen wallpaper with the Chinese date/time as editable TextMesh overlays.</summary>
        public static Texture2D PortraitDesktop()
        {
            return Make("monitor_portrait_desktop", 240, 344, (x, y) =>
            {
                float u = (x + 0.5f) / 240f;
                float v = (y + 0.5f) / 344f;
                float wave = Mathf.Sin((u * 2.2f + v * 2.8f) * 4.5f + Mathf.Sin(v * 7f) * 0.8f);
                float bands = 0.5f + 0.28f * wave + 0.22f * Mathf.Sin((u * 3.4f - v * 1.8f) * 4.2f + 1.1f);
                Color c = Color.Lerp(new Color(0.018f, 0.15f, 0.41f), new Color(0.06f, 0.48f, 0.88f), Mathf.Clamp01(bands));
                c += new Color(0.12f, 0.25f, 0.39f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin((u * 1.5f + v * 3f) * 5.2f + 0.6f)), 9f);
                float glow = Mathf.Exp(-((u - 0.50f) * (u - 0.50f) * 2.2f + (v - 0.55f) * (v - 0.55f) * 1.8f) * 6f);
                c += new Color(0.06f, 0.18f, 0.26f) * glow;
                c.a = 1f;
                return c;
            }, false);
        }

        /// <summary>Vertical fade used on glass and UI backdrops.</summary>
        public static Texture2D Gradient(string key, Color bottom, Color top, bool horizontal = false)
        {
            return Make("gradient_" + key, 64, 64, (x, y) =>
            {
                float t = horizontal ? (x + 0.5f) / 64f : (y + 0.5f) / 64f;
                return Color.Lerp(bottom, top, t);
            }, false);
        }

        public static Texture2D Scanlines()
        {
            return Make("scanlines", 4, 4, (x, y) =>
            {
                float a = y == 0 ? 0.16f : (y == 2 ? 0.05f : 0f);
                return new Color(0f, 0.02f, 0.05f, a);
            }, true);
        }

        public static Texture2D Vignette()
        {
            return Make("vignette", 128, 128, (x, y) =>
            {
                float dx = ((x + 0.5f) / 128f - 0.5f) * 1.8f;
                float dy = ((y + 0.5f) / 128f - 0.5f) * 1.8f;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) - 0.45f);
                return new Color(0f, 0.01f, 0.035f, d * d * 0.78f);
            }, false);
        }

        /// <summary>Tileable diagonal over-under nylon braid used to sleeve the PSU power leads.</summary>
        public static Texture2D BraidedSleeve()
        {
            return Make("cable_braid", 128, 128, (x, y) =>
            {
                float u = (x + 0.5f) / 128f;
                float v = (y + 0.5f) / 128f;
                const float strands = 6f;
                float a = (u + v) * strands;
                float b = (u - v) * strands;
                int ia = Mathf.FloorToInt(a);
                int ib = Mathf.FloorToInt(b);
                float ridgeA = Mathf.Sin((a - ia) * Mathf.PI);
                float ridgeB = Mathf.Sin((b - ib) * Mathf.PI);
                bool aOver = ((ia + ib) & 1) == 0;
                float over = aOver ? ridgeA : ridgeB;
                float under = aOver ? ridgeB : ridgeA;
                // Micro fibre grain running along each diagonal strand.
                float grain = 0.90f + 0.10f * Mathf.Sin((u + v) * 190f + Hash(x, y, 17) * 2.2f);
                float lit = 0.50f + 0.64f * over * (0.62f + 0.38f * under);
                Color baseCol = new Color(0.105f, 0.116f, 0.140f);
                Color c = baseCol * (lit * grain) + new Color(0.036f, 0.044f, 0.058f) * Mathf.Pow(over, 5f) * (aOver ? 1f : 0.72f);
                // Dark grooves where strands dip under one another.
                c *= Mathf.Lerp(0.62f, 1f, Mathf.Clamp01(over * 3.4f));
                c.a = 1f;
                return c;
            });
        }
    }
}
