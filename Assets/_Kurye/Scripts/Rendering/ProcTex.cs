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

        // ---------- çizim yardımcıları (doku üretimi için) ----------

        static void FillRect(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, Color c)
        {
            x0 = Mathf.Clamp(x0, 0, w); x1 = Mathf.Clamp(x1, 0, w);
            y0 = Mathf.Clamp(y0, 0, h); y1 = Mathf.Clamp(y1, 0, h);
            Color32 c32 = c;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                px[y * w + x] = c32;
        }

        static void FillCircle(Color32[] px, int w, int h, float cx, float cy, float r, Color c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1)), x1 = Mathf.Min(w, Mathf.CeilToInt(cx + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1)), y1 = Mathf.Min(h, Mathf.CeilToInt(cy + r + 1));
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float a = Mathf.Clamp01(r - d + 0.5f);
                if (a <= 0) continue;
                px[y * w + x] = Color.Lerp(px[y * w + x], c, a * c.a);
            }
        }

        static Texture2D Finish(string key, Texture2D t, Color32[] px)
        {
            t.SetPixels32(px);
            t.Apply(true);
            texCache[key] = t;
            return t;
        }

        /// <summary>Arnavut kaldırımı (ara sokaklar): 1 doku = 2x2 m, düzensiz taşlar.</summary>
        public static Texture2D Cobble()
        {
            const string key = "cobble";
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int s = 128;
            var t = New(s, s);
            var px = new Color32[s * s];
            Color grout = Mats.Hex("5a5650");
            for (int i = 0; i < px.Length; i++) px[i] = grout;
            int cells = 8;
            float cs = s / (float)cells;
            for (int j = 0; j < cells; j++)
            for (int i = 0; i < cells; i++)
            {
                float off = (j % 2) * cs * 0.5f;
                float cx = i * cs + off + cs * 0.5f + (Hash(i, j, 3) - 0.5f) * cs * 0.18f;
                float cy = j * cs + cs * 0.5f + (Hash(i, j, 4) - 0.5f) * cs * 0.18f;
                Color stone = Color.Lerp(Mats.Hex("8c857a"), Mats.Hex("aaa294"), Hash(i, j, 5));
                for (int k = -1; k <= 1; k++) // yatayda sarmal (dikişsiz)
                    FillCircle(px, s, s, cx + k * s, cy, cs * 0.46f, stone);
            }
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                Color c = px[y * s + x];
                c *= 0.92f + Hash(x, y, 7) * 0.1f;
                c.a = 1;
                px[y * s + x] = c;
            }
            return Finish(key, t, px);
        }

        /// <summary>Taş örgü duvar (dere kenarı, bina kaideleri): 1 doku = 2x1 m.</summary>
        public static Texture2D Stone()
        {
            const string key = "stone";
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int w = 128, h = 64;
            var t = New(w, h);
            var px = new Color32[w * h];
            Color mortar = Mats.Hex("8a8478");
            for (int i = 0; i < px.Length; i++) px[i] = mortar;
            int rows = 4;
            for (int r = 0; r < rows; r++)
            {
                int y0 = r * h / rows + 1, y1 = (r + 1) * h / rows - 1;
                float off = (r % 2) * 16;
                for (int k = -1; k < 5; k++)
                {
                    int x0 = Mathf.RoundToInt(k * 32 + off) + 1, x1 = x0 + 30;
                    Color c = Color.Lerp(Mats.Hex("b3ab9a"), Mats.Hex("cfc6b2"), Hash(k + 10, r, 2));
                    for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int xx = ((x % w) + w) % w;
                        Color cc = c * (0.93f + Hash(xx, y, 9) * 0.09f);
                        cc.a = 1;
                        px[y * w + xx] = cc;
                    }
                }
            }
            return Finish(key, t, px);
        }

        /// <summary>Ahşap parke: 1 doku = 2x2 m.</summary>
        public static Texture2D WoodFloor()
        {
            const string key = "wood";
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int s = 128;
            var t = New(s, s);
            var px = new Color32[s * s];
            int planks = 8;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int p = y / (s / planks);
                int seg = (x + p * 37) / 64;
                bool seam = y % (s / planks) == 0 || (x + p * 37) % 64 == 0;
                Color c = Color.Lerp(Mats.Hex("8a5a35"), Mats.Hex("a87348"), Hash(p, seg, 1));
                c *= 0.9f + 0.1f * Mathf.Sin(x * 0.35f + Hash(p, seg, 2) * 10f) + Hash(x, y, 3) * 0.05f;
                if (seam) c *= 0.7f;
                c.a = 1;
                px[y * s + x] = c;
            }
            return Finish(key, t, px);
        }

        /// <summary>Fayans (market zemini): 1 doku = 2x2 m, 50 cm karolar.</summary>
        public static Texture2D Tiles(Color a, Color b, string key)
        {
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int s = 128;
            var t = New(s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int tx = x / 32, ty = y / 32;
                bool grout = x % 32 == 0 || y % 32 == 0;
                Color c = ((tx + ty) % 2 == 0 ? a : b) * (0.96f + Hash(x, y, 4) * 0.05f);
                if (grout) c *= 0.8f;
                c.a = 1;
                px[y * s + x] = c;
            }
            return Finish(key, t, px);
        }

        /// <summary>Tente çizgileri: u boyunca 8 şerit (marka rengi + beyaz).</summary>
        public static Texture2D Stripes(Color c)
        {
            string key = "stripes" + ColorUtility.ToHtmlStringRGB(c);
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int w = 128, h = 16;
            var t = New(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color col = (x / 16) % 2 == 0 ? c : Mats.Hex("f4f1e8");
                col *= 0.95f + Hash(x, y, 6) * 0.05f;
                col.a = 1;
                px[y * w + x] = col;
            }
            return Finish(key, t, px);
        }

        /// <summary>İnşaat panosu: lacivert zemin, beyaz-turuncu çapraz şerit.</summary>
        public static Texture2D Hoarding()
        {
            const string key = "hoarding";
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int w = 128, h = 64;
            var t = New(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = Mats.Hex("1f3f73");
                int d = (x + y) % 64;
                if (d < 8) c = Mats.Hex("f2f2f2");
                else if (d < 14) c = Mats.Hex("ff8a1f");
                if (y < 3 || y > h - 4) c = Mats.Hex("d9d9d9");
                c *= 0.95f + Hash(x, y, 2) * 0.05f;
                c.a = 1;
                px[y * w + x] = c;
            }
            return Finish(key, t, px);
        }

        /// <summary>Türk bayrağı (ay yıldız).</summary>
        public static Texture2D Flag()
        {
            const string key = "flag";
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int w = 192, h = 128;
            var t = New(w, h);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];
            Color red = Mats.Hex("e30a17");
            for (int i = 0; i < px.Length; i++) px[i] = red;
            float cy = h / 2f;
            // hilal: büyük beyaz daire eksi kırmızı daire
            FillCircle(px, w, h, w * 0.33f, cy, h * 0.25f, Color.white);
            FillCircle(px, w, h, w * 0.33f + h * 0.0625f, cy, h * 0.2f, red);
            // yıldız: beş köşeli
            float sx = w * 0.33f + h * 0.27f, r1 = h * 0.125f, r0 = r1 * 0.38f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - sx, dy = y + 0.5f - cy;
                float ang = Mathf.Atan2(dy, dx), rad = Mathf.Sqrt(dx * dx + dy * dy);
                // yıldızın bir köşesi hilale (sola) bakar
                // dilim içindeki konum: 0 ve 1 köşe ucu, 0.5 iki köşe arası çukur
                float a = Mathf.Repeat(ang + Mathf.PI, Mathf.PI * 2f / 5f) / (Mathf.PI * 2f / 5f);
                float edge = Mathf.Lerp(r0, r1, Mathf.Abs(a * 2f - 1f));
                if (rad < edge) px[y * w + x] = Color.white;
            }
            return Finish(key, t, px);
        }

        /// <summary>Basketbol sahası çizgileri (koyu zemin üstünde beyaz).</summary>
        public static Texture2D Court()
        {
            const string key = "court";
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int w = 256, h = 128;
            var t = New(w, h);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];
            Color floor = Mats.Hex("3f6e8c"), key2 = Mats.Hex("b5523b"), line = Color.white;
            for (int i = 0; i < px.Length; i++) px[i] = floor;
            FillRect(px, w, h, 0, 40, 46, 88, key2);
            FillRect(px, w, h, w - 46, 40, w, 88, key2);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool l = x < 3 || x > w - 4 || y < 3 || y > h - 4 || Mathf.Abs(x - w / 2) < 2;
                float dc = Mathf.Sqrt((x - w / 2f) * (x - w / 2f) + (y - h / 2f) * (y - h / 2f));
                if (Mathf.Abs(dc - 20) < 1.5f) l = true;
                float d1 = Mathf.Sqrt(x * x + (y - h / 2f) * (y - h / 2f)), d2 = Mathf.Sqrt((w - x) * (w - x) + (y - h / 2f) * (y - h / 2f));
                if (Mathf.Abs(d1 - 56) < 1.5f || Mathf.Abs(d2 - 56) < 1.5f) l = true;
                if (l) px[y * w + x] = line;
            }
            return Finish(key, t, px);
        }

        /// <summary>
        /// Vitrin arkası: dükkân türüne göre iç mekân resmi (raflar, tezgâh, ürünler). Camın üstüne bir kez gerilir;
        /// gece emission olarak da kullanılır (içerisi yanar).
        /// </summary>
        public static Texture2D ShopInterior(string kind)
        {
            string key = "interior_" + kind;
            if (texCache.TryGetValue(key, out var cached)) return cached;
            int w = 256, h = 128;
            var t = New(w, h);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];
            var rnd = new System.Random(kind.GetHashCode());
            float R() => (float)rnd.NextDouble();
            Color wall = Mats.Hex("e8dcc4"), floor = Mats.Hex("a08a6a"), shelf = Mats.Hex("7a5a3a");
            Color[] products = { Mats.Hex("e74c3c"), Mats.Hex("f1c40f"), Mats.Hex("3498db"), Mats.Hex("2ecc71"), Mats.Hex("e67e22"), Mats.Hex("9b59b6"), Mats.Hex("ecf0f1") };
            switch (kind)
            {
                case "eczane": wall = Mats.Hex("f2f6f4"); shelf = Mats.Hex("cfd8d4"); floor = Mats.Hex("c9cfcc"); break;
                case "berber": case "kuafor": wall = Mats.Hex("d9cbb8"); floor = Mats.Hex("3a3a3a"); break;
                case "firin": wall = Mats.Hex("e9c48f"); shelf = Mats.Hex("8a5a2a"); break;
                case "kasap": wall = Mats.Hex("f2e8e8"); floor = Mats.Hex("9a8a8a"); break;
                case "telefon": case "optik": wall = Mats.Hex("ecebe6"); shelf = Mats.Hex("2c2f33"); break;
                case "restoran": case "kafe": wall = Mats.Hex("c98e5a"); floor = Mats.Hex("6b4a33"); break;
                case "tamir": wall = Mats.Hex("8d949b"); floor = Mats.Hex("4a4d53"); shelf = Mats.Hex("3a3f46"); break;
            }
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = y < 26 ? floor : wall;
                c *= 0.95f + Hash(x, y, 3) * 0.05f;
                c.a = 1;
                px[y * w + x] = c;
            }
            // tavan ışıkları
            for (int i = 0; i < 4; i++) FillRect(px, w, h, 20 + i * 62, h - 8, 54 + i * 62, h - 4, Mats.Hex("fff6d8"));

            if (kind == "restoran" || kind == "kafe")
            {
                // tezgâh, asma lambalar, masa ve sandalyeler
                FillRect(px, w, h, 150, 26, 250, 58, Mats.Hex("4a2f1c"));
                FillRect(px, w, h, 150, 58, 250, 62, Mats.Hex("d8c3a0"));
                for (int i = 0; i < 4; i++)
                {
                    FillRect(px, w, h, 30 + i * 60, 100, 31 + i * 60, h - 8, Mats.Hex("222222"));
                    FillCircle(px, w, h, 30.5f + i * 60, 96, 6, Mats.Hex("ffd27a"));
                }
                for (int i = 0; i < 3; i++)
                {
                    int cx = 22 + i * 44;
                    FillRect(px, w, h, cx, 46, cx + 26, 50, Mats.Hex("5a3b26"));
                    FillRect(px, w, h, cx + 11, 26, cx + 15, 46, Mats.Hex("5a3b26"));
                    FillRect(px, w, h, cx - 6, 26, cx - 3, 56, Mats.Hex("3a2a1a"));
                    FillRect(px, w, h, cx + 29, 26, cx + 32, 56, Mats.Hex("3a2a1a"));
                }
                FillRect(px, w, h, 160, 70, 240, 110, Mats.Hex("2a2a2a")); // menü panosu
                for (int i = 0; i < 5; i++) FillRect(px, w, h, 166, 76 + i * 7, 166 + 30 + (int)(R() * 40), 79 + i * 7, Mats.Hex("f0e6d0"));
            }
            else if (kind == "berber" || kind == "kuafor")
            {
                for (int i = 0; i < 3; i++)
                {
                    int cx = 30 + i * 80;
                    FillRect(px, w, h, cx, 60, cx + 46, 110, Mats.Hex("a8d0e6"));          // ayna
                    FillRect(px, w, h, cx + 2, 62, cx + 44, 108, Mats.Hex("cfe6f2"));
                    FillRect(px, w, h, cx + 8, 26, cx + 38, 52, Mats.Hex("1d1d1d"));        // koltuk
                    FillRect(px, w, h, cx + 4, 40, cx + 42, 46, Mats.Hex("8a1d1d"));
                }
            }
            else if (kind == "tamir")
            {
                // alet panosu ve lastikler
                FillRect(px, w, h, 20, 60, 140, 115, Mats.Hex("5a6068"));
                for (int i = 0; i < 9; i++) FillRect(px, w, h, 28 + i * 12, 66 + (i % 3) * 14, 32 + i * 12, 100, Mats.Hex("c0c4c8"));
                for (int i = 0; i < 3; i++) { FillCircle(px, w, h, 180 + i * 24, 40, 14, Mats.Hex("1a1a1a")); FillCircle(px, w, h, 180 + i * 24, 40, 6, Mats.Hex("8d949b")); }
                FillRect(px, w, h, 160, 70, 250, 74, Mats.Hex("ff8a1f"));
            }
            else
            {
                // raflar + ürünler
                int shelves = 4;
                for (int s = 0; s < shelves; s++)
                {
                    int y = 34 + s * 22;
                    FillRect(px, w, h, 8, y, w - 8, y + 3, shelf);
                    for (int x = 10; x < w - 12;)
                    {
                        int pw = 5 + (int)(R() * 9), ph = 8 + (int)(R() * 9);
                        Color c = products[(int)(R() * products.Length)];
                        if (kind == "eczane") c = R() < 0.6f ? Color.white : Mats.Hex("6fc28f");
                        if (kind == "firin") { c = Mats.Hex("d9a35a"); FillCircle(px, w, h, x + pw / 2f, y + 3 + ph / 2f, pw * 0.6f, c * (0.8f + R() * 0.3f)); x += pw + 3; continue; }
                        if (kind == "manav") { c = R() < 0.5f ? Mats.Hex("d94a2b") : R() < 0.5f ? Mats.Hex("f0a020") : Mats.Hex("6aa63a"); FillCircle(px, w, h, x + 3, y + 7, 4, c); x += 8; continue; }
                        if (kind == "cicek") { c = products[(int)(R() * 6)]; FillRect(px, w, h, x + 2, y + 3, x + 3, y + 12, Mats.Hex("3f7a35")); FillCircle(px, w, h, x + 2.5f, y + 14, 4, c); x += 8; continue; }
                        if (kind == "telefon" || kind == "optik") { FillRect(px, w, h, x, y + 3, x + 7, y + 15, Mats.Hex("15181c")); FillRect(px, w, h, x + 1, y + 5, x + 6, y + 13, Mats.Hex("3c6e9e")); x += 14; continue; }
                        FillRect(px, w, h, x, y + 3, x + pw, y + 3 + ph, c * (0.75f + R() * 0.3f));
                        x += pw + 2;
                    }
                }
                if (kind == "eczane")
                {
                    FillRect(px, w, h, 116, 100, 140, 108, Mats.Hex("1fa35a"));
                    FillRect(px, w, h, 124, 92, 132, 116, Mats.Hex("1fa35a"));
                }
                // tezgâh
                FillRect(px, w, h, 170, 26, 248, 50, Mats.Hex("5a3b26"));
                FillRect(px, w, h, 170, 50, 248, 53, Mats.Hex("d8c3a0"));
            }
            return Finish(key, t, px);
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

        /// <summary>Soldan sağa saydamlaşan yatay geçiş (menü arka planı).</summary>
        public static Sprite HFade()
        {
            const string key = "hfade";
            if (spriteCache.TryGetValue(key, out var sp)) return sp;
            int w = 256, h = 4;
            var t = New(w, h, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = 1f - x / (float)(w - 1);
                a = a * a * (3 - 2 * a);
                px[y * w + x] = new Color(1, 1, 1, a);
            }
            t.SetPixels32(px);
            t.Apply();
            sp = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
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
