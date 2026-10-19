using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>Doku dosyası olmadan, çalışma anında üretilen dokular ve UI sprite'ları.</summary>
    public static class ProcTex
    {
        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

        static Texture2D New(int w, int h, bool mips = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mips)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            return t;
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        static float ValueNoise(float x, float y, int seed, int period)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int X0 = ((x0 % period) + period) % period, Y0 = ((y0 % period) + period) % period;
            int X1 = (X0 + 1) % period, Y1 = (Y0 + 1) % period;
            float a = Hash(X0, Y0, seed), b = Hash(X1, Y0, seed), c = Hash(X0, Y1, seed), d = Hash(X1, Y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Dikişsiz tekrarlanan iki renk arası gürültü (çim, asfalt, toprak).</summary>
        public static Texture2D Noise(string key, int size, Color a, Color b, int cells, int seed)
        {
            if (texCache.TryGetValue(key, out var cached)) return cached;
            var t = New(size, size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size * cells, v = (float)y / size * cells;
                float n = ValueNoise(u, v, seed, cells) * 0.6f + ValueNoise(u * 2, v * 2, seed + 7, cells * 2) * 0.3f +
                          Hash(x, y, seed + 3) * 0.1f;
                px[y * size + x] = Color.Lerp(a, b, n);
            }
            t.SetPixels32(px);
            t.Apply(true);
            texCache[key] = t;
            return t;
        }

        public static Texture2D Grass() => Noise("grass", 128, Mats.Hex("4f8a3a"), Mats.Hex("6aa64a"), 8, 11);
        public static Texture2D Dirt() => Noise("dirt", 64, Mats.Hex("8a7356"), Mats.Hex("a08a6a"), 4, 5);

        /// <summary>
        /// Cadde dokusu: u yol boyunca (1 doku = 8 m), v yol enine (0..1 = tüm genişlik).
        /// Ortada kesik beyaz şerit, kenarlarda düz şerit.
        /// </summary>
        public static Texture2D Road()
        {
            const string key = "road";
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int w = 128, h = 256;
            var t = New(w, h);
            var px = new Color32[w * h];
            Color asphaltA = Mats.Hex("3b3e44"), asphaltB = Mats.Hex("474a50");
            Color paint = Mats.Hex("e8e6dc");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w, v = (float)y / h;
                float n = ValueNoise(u * 8, v * 16, 21, 8) * 0.5f + Hash(x, y, 4) * 0.5f;
                Color c = Color.Lerp(asphaltA, asphaltB, n);
                bool center = Mathf.Abs(v - 0.5f) < 0.012f && u < 0.55f;
                bool edge = Mathf.Abs(v - 0.07f) < 0.008f || Mathf.Abs(v - 0.93f) < 0.008f;
                if (center || edge) c = Color.Lerp(paint, c, Hash(x, y, 9) * 0.25f);
                px[y * w + x] = c;
            }
            t.SetPixels32(px);
            t.Apply(true);
            texCache[key] = t;
            return t;
        }

        public static Texture2D Asphalt() => Noise("asphalt", 128, Mats.Hex("3b3e44"), Mats.Hex("4a4d53"), 8, 21);

        /// <summary>Yaya geçidi çizgileri (u enine 0..1, v boyuna).</summary>
        public static Texture2D Zebra()
        {
            const string key = "zebra";
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int w = 128, h = 32;
            var t = New(w, h);
            var px = new Color32[w * h];
            Color asphalt = Mats.Hex("3f4248"), paint = Mats.Hex("e8e6dc");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool stripe = (x / 8) % 2 == 0 && x > 4 && x < w - 4;
                px[y * w + x] = stripe ? (Color32)Color.Lerp(paint, asphalt, Hash(x, y, 2) * 0.2f) : (Color32)asphalt;
            }
            t.SetPixels32(px);
            t.Apply(true);
            texCache[key] = t;
            return t;
        }

        /// <summary>Kaldırım taşları: 1 doku = 2x2 m.</summary>
        public static Texture2D Sidewalk(Color baseColor, string key)
        {
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int s = 64;
            var t = New(s, s);
            var px = new Color32[s * s];
            Color grout = baseColor * 0.72f;
            grout.a = 1;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool line = x % 32 == 0 || y % 32 == 0;
                Color c = line ? grout : baseColor * (0.93f + Hash(x / 32, y / 32, 6) * 0.1f + Hash(x, y, 1) * 0.04f);
                c.a = 1;
                px[y * s + x] = c;
            }
            t.SetPixels32(px);
            t.Apply(true);
            texCache[key] = t;
            return t;
        }

        /// <summary>
        /// Bina cephesi: 4x4 pencere hücresi (1 hücre = 3 m genişlik x 3.2 m kat). Duvarlar beyaz
        /// (malzeme rengiyle boyanır), camlar koyu.
        /// </summary>
        public static Texture2D Facade(int style)
        {
            string key = "facade" + style;
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int cell = 64, s = cell * 4;
            var t = New(s, s);
            var px = new Color32[s * s];
            Color wall = Color.white;
            Color glass = style == 2 ? Mats.Hex("33475e") : Mats.Hex("2a3a4f");
            Color frame = Mats.Hex("d9d4cc");
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int cx = x % cell, cy = y % cell;
                float wx0 = style == 1 ? 0.18f : 0.25f, wx1 = style == 1 ? 0.82f : 0.75f;
                float wy0 = 0.28f, wy1 = style == 2 ? 0.92f : 0.82f;
                float fx = (float)cx / cell, fy = (float)cy / cell;
                Color c = wall * (0.94f + Hash(x, y, 3) * 0.06f);
                bool inWin = fx > wx0 && fx < wx1 && fy > wy0 && fy < wy1;
                bool inFrame = fx > wx0 - 0.04f && fx < wx1 + 0.04f && fy > wy0 - 0.05f && fy < wy1 + 0.03f;
                if (inFrame) c = frame;
                if (inWin)
                {
                    c = Color.Lerp(glass, Color.white, (fy - wy0) / (wy1 - wy0) * 0.25f);
                    if (style != 2 && Mathf.Abs(fx - 0.5f) < 0.015f) c = frame;
                }
                if (cy < 2) c *= 0.85f; // kat çizgisi
                c.a = 1;
                px[y * s + x] = c;
            }
            t.SetPixels32(px);
            t.Apply(true);
            texCache[key] = t;
            return t;
        }

        /// <summary>Facade ile aynı düzende; rastgele bazı pencereler yanık (gece emission).</summary>
        public static Texture2D FacadeLights(int style, int seed)
        {
            string key = "facadeL" + style + "_" + seed;
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int cell = 64, s = cell * 4;
            var t = New(s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int cx = x % cell, cy = y % cell;
                int ix = x / cell, iy = y / cell;
                float fx = (float)cx / cell, fy = (float)cy / cell;
                float wx0 = style == 1 ? 0.18f : 0.25f, wx1 = style == 1 ? 0.82f : 0.75f;
                float wy0 = 0.28f, wy1 = style == 2 ? 0.92f : 0.82f;
                bool inWin = fx > wx0 && fx < wx1 && fy > wy0 && fy < wy1;
                float r = Hash(ix, iy, seed);
                Color c = Color.black;
                if (inWin && r > 0.45f)
                {
                    c = r > 0.9f ? Mats.Hex("bfd8ff") : Mats.Hex("ffd58a");
                    c *= 0.75f + Hash(ix, iy, seed + 1) * 0.25f;
                }
                c.a = 1;
                px[y * s + x] = c;
            }
            t.SetPixels32(px);
            t.Apply(true);
            texCache[key] = t;
            return t;
        }

        /// <summary>Oluklu sac (depolar).</summary>
        public static Texture2D Corrugated()
        {
            const string key = "corr";
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int s = 64;
            var t = New(s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float k = 0.82f + 0.18f * Mathf.Sin(x / (float)s * Mathf.PI * 16f);
                Color c = Color.white * k;
                c.a = 1;
                px[y * s + x] = c;
            }
            t.SetPixels32(px);
            t.Apply(true);
            texCache[key] = t;
            return t;
        }

        // ---------- UI sprite'ları ----------

        /// <summary>9 dilimli yuvarlak köşeli dikdörtgen.</summary>
        public static Sprite RoundedRect(int radius = 16)
        {
            string key = "rr" + radius;
            if (spriteCache.TryGetValue(key, out var sp)) return sp;
            int s = radius * 2 + 4;
            var t = New(s, s, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (s - radius)));
                float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (s - radius)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * s + x] = new Color(1, 1, 1, a);
            }
            t.SetPixels32(px);
            t.Apply();
            float b = radius + 1;
            sp = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(b, b, b, b));
            spriteCache[key] = sp;
            return sp;
        }

        public static Sprite Circle(int size = 128)
        {
            string key = "circle" + size;
            if (spriteCache.TryGetValue(key, out var sp)) return sp;
            var t = New(size, size, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(r - d));
            }
            t.SetPixels32(px);
            t.Apply();
            sp = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            spriteCache[key] = sp;
            return sp;
        }

        public static Sprite Ring(int size = 128, float thickness = 0.14f)
        {
            string key = "ring" + size + thickness;
            if (spriteCache.TryGetValue(key, out var sp)) return sp;
            var t = New(size, size, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            float r = size / 2f, inner = r * (1 - thickness);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - inner);
                px[y * size + x] = new Color(1, 1, 1, a);
            }
            t.SetPixels32(px);
            t.Apply();
            sp = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            spriteCache[key] = sp;
            return sp;
        }

        /// <summary>Yukarı bakan ok ucu (navigasyon oku, harita oyuncu simgesi).</summary>
        public static Sprite Arrow(int size = 64)
        {
            string key = "arrow" + size;
            if (spriteCache.TryGetValue(key, out var sp)) return sp;
            var t = New(size, size, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            Vector2 a = new Vector2(size * 0.5f, size * 0.95f);
            Vector2 b = new Vector2(size * 0.1f, size * 0.08f);
            Vector2 c = new Vector2(size * 0.5f, size * 0.3f);
            Vector2 d = new Vector2(size * 0.9f, size * 0.08f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                bool inside = InTri(p, a, b, c) || InTri(p, a, c, d);
                px[y * size + x] = new Color(1, 1, 1, inside ? 1 : 0);
            }
            t.SetPixels32(px);
            t.Apply();
            sp = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            spriteCache[key] = sp;
            return sp;
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign(p, a, b), d2 = Sign(p, b, c), d3 = Sign(p, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        static float Sign(Vector2 p1, Vector2 p2, Vector2 p3) =>
            (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
    }
}
