using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Kodla çizilen beyaz ikonlar (uygulama logoları, menü ve gösterge simgeleri). İşaretli mesafe alanlarıyla
    /// (daire, yuvarlak kutu, kapsül, üçgen) birleştirilir, kenarlar yumuşatılır; arayüz rengi Image.color ile verir.
    /// Tuval 128x128, koordinatlar 0..1 (y yukarı).
    /// </summary>
    public static class Icons
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        const int S = 128;

        class Painter
        {
            public readonly float[] a = new float[S * S];
            static float Cov(float d) => Mathf.Clamp01(0.5f - d * S);
            public void Add(Func<Vector2, float> sdf)
            {
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float c = Cov(sdf(new Vector2((x + 0.5f) / S, (y + 0.5f) / S)));
                    if (c > a[y * S + x]) a[y * S + x] = c;
                }
            }
            public void Cut(Func<Vector2, float> sdf)
            {
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float c = Cov(sdf(new Vector2((x + 0.5f) / S, (y + 0.5f) / S)));
                    a[y * S + x] = Mathf.Min(a[y * S + x], 1f - c);
                }
            }
        }

        // ---- işaretli mesafe fonksiyonları (birim: tuval genişliği)
        static Func<Vector2, float> Circle(float cx, float cy, float r) => p => (p - new Vector2(cx, cy)).magnitude - r;
        static Func<Vector2, float> Ring(float cx, float cy, float r, float t) => p => Mathf.Abs((p - new Vector2(cx, cy)).magnitude - r) - t;
        static Func<Vector2, float> Box(float cx, float cy, float hw, float hh, float rad = 0f, float angDeg = 0f)
        {
            float ca = Mathf.Cos(-angDeg * Mathf.Deg2Rad), sa = Mathf.Sin(-angDeg * Mathf.Deg2Rad);
            return p =>
            {
                var q = p - new Vector2(cx, cy);
                q = new Vector2(q.x * ca - q.y * sa, q.x * sa + q.y * ca);
                var d = new Vector2(Mathf.Abs(q.x) - hw + rad, Mathf.Abs(q.y) - hh + rad);
                return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - rad;
            };
        }
        static Func<Vector2, float> Capsule(float ax, float ay, float bx, float by, float r)
        {
            var a = new Vector2(ax, ay);
            var ab = new Vector2(bx, by) - a;
            return p =>
            {
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                return (p - (a + ab * t)).magnitude - r;
            };
        }
        static Func<Vector2, float> Tri(Vector2 a, Vector2 b, Vector2 c)
        {
            return p =>
            {
                // üç kenara olan işaretli mesafe (dışbükey üçgen)
                float E(Vector2 u, Vector2 v)
                {
                    var e = v - u;
                    var n = new Vector2(e.y, -e.x).normalized;
                    return Vector2.Dot(p - u, n);
                }
                // saat yönünün tersi (alan > 0) üçgende kenar normali (e.y, -e.x) dışarı bakar
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                return area > 0 ? Mathf.Max(E(a, b), Mathf.Max(E(b, c), E(c, a))) : Mathf.Max(E(a, c), Mathf.Max(E(c, b), E(b, a)));
            };
        }
        static Vector2 V(float x, float y) => new Vector2(x, y);

        static Sprite Make(string key, Action<Painter> draw)
        {
            if (cache.TryGetValue(key, out var sp)) return sp;
            var p = new Painter();
            draw(p);
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1, 1, 1, p.a[i]);
            t.SetPixels32(px);
            t.Apply(true);
            sp = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
            cache[key] = sp;
            return sp;
        }

        // ------------------------------------------------------------------ uygulama logoları

        /// <summary>Paketçi: arkasında paket kutusu olan kurye motoru.</summary>
        public static Sprite Scooter() => Make("scooter", p =>
        {
            p.Add(Circle(0.27f, 0.28f, 0.11f));
            p.Add(Circle(0.74f, 0.28f, 0.11f));
            p.Cut(Circle(0.27f, 0.28f, 0.045f));
            p.Cut(Circle(0.74f, 0.28f, 0.045f));
            p.Add(Capsule(0.3f, 0.42f, 0.7f, 0.42f, 0.07f));          // gövde
            p.Add(Capsule(0.62f, 0.42f, 0.72f, 0.72f, 0.04f));        // direksiyon mili
            p.Add(Capsule(0.64f, 0.74f, 0.82f, 0.74f, 0.035f));       // gidon
            p.Add(Box(0.3f, 0.66f, 0.17f, 0.15f, 0.03f));             // paket kutusu
            p.Cut(Box(0.3f, 0.66f, 0.1f, 0.012f));                    // kutu çizgisi
        });

        /// <summary>Gölge: hayalet.</summary>
        public static Sprite Ghost() => Make("ghost", p =>
        {
            p.Add(Circle(0.5f, 0.58f, 0.26f));
            p.Add(Box(0.5f, 0.4f, 0.26f, 0.2f));
            p.Cut(Circle(0.33f, 0.18f, 0.075f));
            p.Cut(Circle(0.5f, 0.18f, 0.075f));
            p.Cut(Circle(0.67f, 0.18f, 0.075f));
            p.Cut(Box(0.41f, 0.6f, 0.05f, 0.075f, 0.05f));
            p.Cut(Box(0.59f, 0.6f, 0.05f, 0.075f, 0.05f));
        });

        /// <summary>Harita: konum iğnesi.</summary>
        public static Sprite Pin() => Make("pin", p =>
        {
            p.Add(Circle(0.5f, 0.6f, 0.25f));
            p.Add(Tri(V(0.3f, 0.48f), V(0.7f, 0.48f), V(0.5f, 0.1f)));
            p.Cut(Circle(0.5f, 0.6f, 0.1f));
        });

        /// <summary>Beceriler: beş köşeli yıldız.</summary>
        public static Sprite Star() => Make("star", p =>
        {
            var c = V(0.5f, 0.48f);
            float r1 = 0.4f, r0 = 0.17f;
            for (int i = 0; i < 5; i++)
            {
                float a0 = Mathf.PI / 2 + i * Mathf.PI * 2 / 5;
                float am = a0 + Mathf.PI / 5, an = a0 - Mathf.PI / 5;
                var tip = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r1;
                var l = c + new Vector2(Mathf.Cos(am), Mathf.Sin(am)) * r0;
                var rr = c + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * r0;
                p.Add(Tri(tip, l, c));
                p.Add(Tri(tip, rr, c));
            }
        });

        /// <summary>Cüzdan.</summary>
        public static Sprite Wallet() => Make("wallet", p =>
        {
            p.Add(Box(0.5f, 0.45f, 0.36f, 0.25f, 0.06f));
            p.Cut(Box(0.72f, 0.45f, 0.13f, 0.09f, 0.04f));
            p.Add(Box(0.72f, 0.45f, 0.1f, 0.065f, 0.03f));
            p.Cut(Circle(0.66f, 0.45f, 0.025f));
            p.Add(Box(0.42f, 0.73f, 0.25f, 0.05f, 0.03f, 8f));
        });

        /// <summary>Mesajlar: konuşma balonu.</summary>
        public static Sprite Chat() => Make("chat", p =>
        {
            p.Add(Box(0.5f, 0.56f, 0.38f, 0.27f, 0.12f));
            p.Add(Tri(V(0.28f, 0.34f), V(0.46f, 0.34f), V(0.24f, 0.14f)));
            p.Cut(Circle(0.34f, 0.56f, 0.045f));
            p.Cut(Circle(0.5f, 0.56f, 0.045f));
            p.Cut(Circle(0.66f, 0.56f, 0.045f));
        });

        /// <summary>Çanta: alışveriş poşeti.</summary>
        public static Sprite Bag() => Make("bag", p =>
        {
            p.Add(Box(0.5f, 0.4f, 0.3f, 0.28f, 0.05f));
            p.Add(Ring(0.5f, 0.68f, 0.13f, 0.03f));
            p.Cut(Box(0.5f, 0.47f, 0.16f, 0.025f, 0.02f));
        });

        // ------------------------------------------------------------------ menü ve gösterge simgeleri

        public static Sprite Play() => Make("play", p => p.Add(Tri(V(0.32f, 0.2f), V(0.32f, 0.8f), V(0.8f, 0.5f))));

        public static Sprite Plus() => Make("plus", p =>
        {
            p.Add(Box(0.5f, 0.5f, 0.32f, 0.075f, 0.04f));
            p.Add(Box(0.5f, 0.5f, 0.075f, 0.32f, 0.04f));
        });

        public static Sprite Info() => Make("info", p =>
        {
            p.Add(Ring(0.5f, 0.5f, 0.36f, 0.05f));
            p.Add(Circle(0.5f, 0.69f, 0.055f));
            p.Add(Box(0.5f, 0.42f, 0.05f, 0.17f, 0.03f));
        });

        public static Sprite Gear() => Make("gear", p =>
        {
            p.Add(Circle(0.5f, 0.5f, 0.27f));
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * 0.3f;
                p.Add(Box(0.5f + d.x, 0.5f + d.y, 0.07f, 0.06f, 0.02f, a));
            }
            p.Cut(Circle(0.5f, 0.5f, 0.11f));
        });

        public static Sprite Exit() => Make("exit", p =>
        {
            p.Add(Box(0.36f, 0.5f, 0.2f, 0.34f, 0.04f));
            p.Cut(Box(0.36f, 0.5f, 0.13f, 0.27f, 0.02f));
            p.Add(Capsule(0.42f, 0.5f, 0.8f, 0.5f, 0.05f));
            p.Add(Tri(V(0.68f, 0.66f), V(0.68f, 0.34f), V(0.88f, 0.5f)));
        });

        /// <summary>Açlık: çatal ve bıçak.</summary>
        public static Sprite Food() => Make("food", p =>
        {
            p.Add(Capsule(0.36f, 0.12f, 0.36f, 0.55f, 0.045f));
            foreach (float x in new[] { 0.27f, 0.36f, 0.45f }) p.Add(Capsule(x, 0.58f, x, 0.86f, 0.028f));
            p.Add(Box(0.36f, 0.56f, 0.11f, 0.04f, 0.03f));
            p.Add(Capsule(0.66f, 0.12f, 0.66f, 0.5f, 0.045f));
            p.Add(Box(0.69f, 0.68f, 0.07f, 0.2f, 0.06f));
        });

        /// <summary>Enerji / uyku: hilal.</summary>
        public static Sprite Moon() => Make("moon", p =>
        {
            p.Add(Circle(0.46f, 0.5f, 0.32f));
            p.Cut(Circle(0.6f, 0.6f, 0.27f));
            p.Add(Box(0.74f, 0.28f, 0.08f, 0.02f));
            p.Add(Capsule(0.68f, 0.26f, 0.8f, 0.42f, 0.018f));
            p.Add(Box(0.74f, 0.44f, 0.08f, 0.02f));
        });

        /// <summary>Motor sağlığı / tamirci: İngiliz anahtarı.</summary>
        public static Sprite Wrench() => Make("wrench", p =>
        {
            p.Add(Capsule(0.28f, 0.28f, 0.62f, 0.62f, 0.07f));
            p.Add(Circle(0.7f, 0.7f, 0.17f));
            p.Cut(Box(0.78f, 0.78f, 0.06f, 0.12f, 0.02f, -45f));
            p.Add(Circle(0.25f, 0.25f, 0.1f));
            p.Cut(Circle(0.25f, 0.25f, 0.04f));
        });

        public static Sprite Fuel() => Make("fuel", p =>
        {
            p.Add(Box(0.42f, 0.45f, 0.2f, 0.32f, 0.04f));
            p.Cut(Box(0.42f, 0.6f, 0.12f, 0.09f, 0.02f));
            p.Add(Capsule(0.62f, 0.62f, 0.76f, 0.5f, 0.035f));
            p.Add(Capsule(0.76f, 0.5f, 0.76f, 0.25f, 0.035f));
        });

        public static Sprite Bolt() => Make("bolt", p =>
        {
            p.Add(Tri(V(0.56f, 0.9f), V(0.26f, 0.44f), V(0.52f, 0.44f)));
            p.Add(Tri(V(0.44f, 0.1f), V(0.74f, 0.56f), V(0.48f, 0.56f)));
            p.Add(Box(0.5f, 0.5f, 0.08f, 0.06f));
        });

        public static Sprite Basket() => Make("basket", p =>
        {
            p.Add(Tri(V(0.14f, 0.55f), V(0.86f, 0.55f), V(0.74f, 0.18f)));
            p.Add(Tri(V(0.14f, 0.55f), V(0.74f, 0.18f), V(0.26f, 0.18f)));
            p.Add(Ring(0.5f, 0.55f, 0.24f, 0.035f));
            p.Cut(Box(0.5f, 0.42f, 0.4f, 0.13f));
            p.Add(Box(0.5f, 0.555f, 0.37f, 0.035f, 0.02f));
            foreach (float x in new[] { 0.36f, 0.5f, 0.64f }) p.Cut(Box(x, 0.36f, 0.025f, 0.11f, 0.02f));
        });

        public static Sprite Home() => Make("home", p =>
        {
            p.Add(Tri(V(0.12f, 0.52f), V(0.88f, 0.52f), V(0.5f, 0.86f)));
            p.Add(Box(0.5f, 0.33f, 0.28f, 0.2f));
            p.Cut(Box(0.5f, 0.25f, 0.07f, 0.12f, 0.02f));
        });

        /// <summary>Banka: alınlıklı, sütunlu bina.</summary>
        public static Sprite Bank() => Make("bank", p =>
        {
            p.Add(Tri(V(0.12f, 0.66f), V(0.88f, 0.66f), V(0.5f, 0.88f)));
            p.Cut(Circle(0.5f, 0.74f, 0.04f));
            p.Add(Box(0.5f, 0.63f, 0.36f, 0.03f));
            foreach (float x in new[] { 0.24f, 0.41f, 0.59f, 0.76f }) p.Add(Box(x, 0.42f, 0.045f, 0.17f, 0.01f));
            p.Add(Box(0.5f, 0.2f, 0.38f, 0.05f, 0.015f));
        });

        /// <summary>Karakol: polis kalkanı.</summary>
        public static Sprite Shield() => Make("shield", p =>
        {
            p.Add(Box(0.5f, 0.62f, 0.3f, 0.22f, 0.05f));
            p.Add(Tri(V(0.2f, 0.42f), V(0.8f, 0.42f), V(0.5f, 0.1f)));
            p.Cut(Box(0.5f, 0.52f, 0.035f, 0.17f, 0.01f));
            p.Cut(Box(0.5f, 0.58f, 0.15f, 0.035f, 0.01f));
        });

        /// <summary>Haritada işaret: bayrak.</summary>
        public static Sprite Flag() => Make("flag", p =>
        {
            p.Add(Capsule(0.3f, 0.1f, 0.3f, 0.88f, 0.035f));
            p.Add(Tri(V(0.32f, 0.88f), V(0.32f, 0.5f), V(0.82f, 0.69f)));
        });
    }
}
