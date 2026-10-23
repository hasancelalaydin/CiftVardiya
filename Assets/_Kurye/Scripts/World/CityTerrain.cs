using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Şehir arazisinin yüksekliği. Çoğu yer düz (y=0); kuzeydoğudaki Bağlar villaları tepe üstünde.
    /// Yükseklik = tepe * Px(x) * Pz(z). Her eksende profil kavşak çizgilerinde tanımlıdır; çizginin ±7 m'si
    /// (yol genişliğinin yarısı) düzdür, aradaki blok boyunca yumuşak rampa vardır. Böylece kavşaklar ve
    /// karşıdan gelen caddeler düz kalır, yokuşlar blok aralarında olur. Değer hiçbir yerde negatif değil
    /// (düz zemin çarpışmasının üstünde kalır).
    /// </summary>
    public static class CityTerrain
    {
        public static bool Active { get; private set; }
        /// <summary>Yüksekliğin sıfırdan farklı olabileceği xz dikdörtgeni (dışında kesin 0).</summary>
        public static Rect Influence { get; private set; }

        static float pitch, band, peak;
        // kavşak çizgisi k'deki (k*pitch) profil değeri; dizinin dışı 0
        static readonly float[] XLines = { 0, 0, 0, 0, 0, 0, 0, 1f, 1f, 0 };
        static readonly float[] ZLines = { 0, 0, 0, 0, 0, 0, 0, 0.5f, 1f, 1f, 0.4f, 0 };

        public static void Configure(float cityPitch, float roadHalfWidth)
        {
            pitch = cityPitch;
            band = roadHalfWidth;
            peak = 9f; // 6 m'de yokuş neredeyse fark edilmiyordu; 9 m'de en dik rampa ~%20 (kısa, blok arası)
            Active = true;
            Influence = Rect.MinMaxRect(6 * pitch, 6 * pitch, 9 * pitch, 11 * pitch);
        }

        public static void Disable() => Active = false;

        public static float Height(float x, float z)
        {
            if (!Active || x <= Influence.xMin || x >= Influence.xMax || z <= Influence.yMin || z >= Influence.yMax) return 0f;
            float px = Profile(x, XLines);
            if (px <= 0f) return 0f;
            return peak * px * Profile(z, ZLines);
        }

        public static float Height(Vector3 p) => Height(p.x, p.z);

        /// <summary>Aynı xz, y = zemin + lift.</summary>
        public static Vector3 OnGround(Vector3 p, float lift = 0f) => new Vector3(p.x, Height(p.x, p.z) + lift, p.z);

        /// <summary>Zemin normali (sonlu fark).</summary>
        public static Vector3 Normal(float x, float z)
        {
            const float e = 0.5f;
            float hx = Height(x + e, z) - Height(x - e, z);
            float hz = Height(x, z + e) - Height(x, z - e);
            return new Vector3(-hx, 2f * e, -hz).normalized;
        }

        static float Line(float[] v, int k) => k >= 0 && k < v.Length ? v[k] : 0f;

        static float Profile(float c, float[] v)
        {
            int i = Mathf.FloorToInt(c / pitch);
            float f = c - i * pitch;
            float v0 = Line(v, i), v1 = Line(v, i + 1);
            if (f <= band) return v0;
            if (f >= pitch - band) return v1;
            if (v0 == v1) return v0;
            float t = (f - band) / (pitch - 2f * band);
            // yarı yarıya smoothstep: uçlarda yumuşak geçiş, ortada en fazla ~1.25 x ortalama eğim
            float s = t * t * (3f - 2f * t);
            return Mathf.Lerp(v0, v1, (t + s) * 0.5f);
        }
    }
}
