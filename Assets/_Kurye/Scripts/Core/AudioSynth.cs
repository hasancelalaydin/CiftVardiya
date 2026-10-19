using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Ses dosyası olmadan prosedürel efektler. Hepsi sinüs tabanlı (kare/testere dişi yok), yumuşak
    /// giriş-çıkışlı ve tepe seviyesi sınırlı; tık ve cızırtı olmasın diye.
    /// Motor sesi ayrı: <see cref="EngineAudio"/>.
    /// </summary>
    public static class AudioSynth
    {
        const int Rate = 44100;
        const float Peak = 0.6f;
        static AudioClip horn, siren, ding, cash, crash, alert, latch;

        static float Sin(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);

        /// <summary>Örnekleri üretir, 6 ms giriş/çıkış uygular ve tepeyi <see cref="Peak"/>'e çeker.</summary>
        static AudioClip Make(string name, float seconds, System.Func<float, float> f, bool loop = false)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float max = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                data[i] = f(i / (float)Rate);
                max = Mathf.Max(max, Mathf.Abs(data[i]));
            }
            float gain = Peak / max;
            int fade = loop ? 0 : Mathf.Min(n / 4, (int)(Rate * 0.006f));
            for (int i = 0; i < n; i++)
            {
                float g = gain;
                if (fade > 0)
                {
                    if (i < fade) g *= i / (float)fade;
                    else if (i > n - fade) g *= (n - i) / (float)fade;
                }
                data[i] *= g;
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Kısa, yumuşak çift ton korna.</summary>
        public static AudioClip Horn()
        {
            if (horn != null) return horn;
            horn = Make("korna", 0.4f, t =>
            {
                float env = Mathf.Clamp01(t / 0.015f) * Mathf.Clamp01((0.4f - t) / 0.08f);
                float a = Sin(415f, t) + 0.3f * Sin(830f, t) + 0.1f * Sin(1245f, t);
                float b = Sin(523f, t) + 0.3f * Sin(1046f, t);
                return (a * 0.5f + b * 0.45f) * env;
            });
            return horn;
        }

        /// <summary>
        /// İnip çıkan siren, dikişsiz döngü: toplam faz tam sayı tur olacak şekilde frekans ölçeklenir.
        /// </summary>
        public static AudioClip Siren()
        {
            if (siren != null) return siren;
            const float len = 2.4f;
            int n = Mathf.CeilToInt(len * Rate);
            double cycles = 0;
            for (int i = 0; i < n; i++) cycles += SirenHz(i / (float)Rate, len) / Rate;
            double scale = System.Math.Round(cycles) / cycles;
            double phase = 0;
            siren = Make("siren", len, t =>
            {
                phase += SirenHz(t, len) * scale / Rate;
                float p = (float)(phase * 2 * System.Math.PI);
                return Mathf.Sin(p) + 0.18f * Mathf.Sin(2 * p);
            }, true);
            return siren;
        }

        static float SirenHz(float t, float len) => Mathf.Lerp(640f, 1180f, 0.5f - 0.5f * Mathf.Cos(2 * Mathf.PI * t / len));

        /// <summary>İki notalı yumuşak bildirim zili.</summary>
        public static AudioClip Ding()
        {
            if (ding != null) return ding;
            ding = Make("bildirim", 0.55f, t =>
            {
                float n1 = Bell(784f, t, 0f, 7f);
                float n2 = Bell(1175f, t, 0.11f, 6f);
                return n1 * 0.6f + n2 * 0.5f;
            });
            return ding;
        }

        /// <summary>Para kazanınca: üç parçalı parlak çan (gürültüsüz).</summary>
        public static AudioClip Cash()
        {
            if (cash != null) return cash;
            cash = Make("kasa", 0.8f, t => Bell(1047f, t, 0f, 6f) * 0.45f + Bell(1319f, t, 0.07f, 5.5f) * 0.4f + Bell(1568f, t, 0.14f, 5f) * 0.45f);
            return cash;
        }

        /// <summary>Kendi başlangıç anından itibaren fazı sürekli, sönümlü çan sesi.</summary>
        static float Bell(float hz, float t, float start, float decay)
        {
            float lt = t - start;
            if (lt < 0) return 0;
            float env = Mathf.Clamp01(lt / 0.004f) * Mathf.Exp(-lt * decay);
            return (Sin(hz, lt) + 0.25f * Sin(hz * 2.01f, lt) * Mathf.Exp(-lt * 4f)) * env;
        }

        /// <summary>Boğuk çarpma: iki kez alçak geçirilmiş gürültü (~350 Hz) + düşük "güm"; tiz hışırtı yok.</summary>
        public static AudioClip Crash()
        {
            if (crash != null) return crash;
            var rnd = new System.Random(7);
            float lp1 = 0, lp2 = 0;
            crash = Make("carpma", 0.32f, t =>
            {
                float n = (float)(rnd.NextDouble() * 2 - 1);
                lp1 += (n - lp1) * 0.05f;
                lp2 += (lp1 - lp2) * 0.05f;
                float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 14f);
                return (lp2 * 4f + Sin(95f, t) * 0.6f * Mathf.Exp(-t * 20f)) * env;
            });
            return crash;
        }

        /// <summary>Sepet kapağı mandalı: kısa, boğuk "klak".</summary>
        public static AudioClip Latch()
        {
            if (latch != null) return latch;
            var rnd = new System.Random(3);
            float lp = 0;
            latch = Make("mandal", 0.12f, t =>
            {
                float n = (float)(rnd.NextDouble() * 2 - 1);
                lp += (n - lp) * 0.2f;
                return (lp * 0.8f + Sin(420f, t) * 0.5f) * Mathf.Exp(-t * 45f);
            });
            return latch;
        }

        /// <summary>Uyarı: inen iki yumuşak ton.</summary>
        public static AudioClip Alert()
        {
            if (alert != null) return alert;
            alert = Make("uyari", 0.5f, t => Bell(659f, t, 0f, 5f) * 0.7f + Bell(494f, t, 0.18f, 5f) * 0.7f);
            return alert;
        }

        static AudioSource ui;
        static readonly Dictionary<AudioClip, float> lastPlayed = new Dictionary<AudioClip, float>();

        /// <summary>Arayüz sesleri için tek 2D kaynak. Aynı ses çok sık çalınmaz (üst üste binmesin).</summary>
        public static void PlayUI(AudioClip clip, float volume = 0.5f, float minInterval = 0.25f)
        {
            if (ui == null)
            {
                var go = new GameObject("ArayuzSesi");
                Object.DontDestroyOnLoad(go);
                ui = go.AddComponent<AudioSource>();
                ui.spatialBlend = 0;
                ui.dopplerLevel = 0;
                ui.ignoreListenerPause = true;
            }
            float now = Time.realtimeSinceStartup;
            if (lastPlayed.TryGetValue(clip, out float last) && now - last < minInterval) return;
            lastPlayed[clip] = now;
            ui.PlayOneShot(clip, volume * 0.8f);
        }
    }
}
