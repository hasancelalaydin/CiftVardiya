using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kurye
{
    /// <summary>
    /// Oyuncu ayarları (ses, kamera hassasiyeti, grafik kalitesi, gölgeler, tam ekran). Bilgisayarda PlayerPrefs ile saklanır.
    /// İlk açılışta grafik kalitesi ekran kartına göre otomatik seçilir (zayıf/tümleşik kartta Düşük).
    /// </summary>
    public static class GameSettings
    {
        public enum GraphicsQuality { Dusuk = 0, Orta = 1, Yuksek = 2 }

        public static float Volume { get; private set; } = 0.8f;
        public static float MouseSensitivity { get; private set; } = 1f;
        public static bool Shadows { get; private set; } = true;
        public static bool Fullscreen { get; private set; }
        public static GraphicsQuality Quality { get; private set; } = GraphicsQuality.Yuksek;

        static bool loaded;

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            Volume = PlayerPrefs.GetFloat("kurye_ses", 0.8f);
            MouseSensitivity = PlayerPrefs.GetFloat("kurye_hassasiyet", 1f);
            Shadows = PlayerPrefs.GetInt("kurye_golge", 1) == 1;
            Fullscreen = PlayerPrefs.GetInt("kurye_tamekran", Screen.fullScreen ? 1 : 0) == 1;
            Quality = (GraphicsQuality)PlayerPrefs.GetInt("kurye_kalite", (int)DetectQuality());
            // test için komut satırından zorla: -kuryeQuality 0|1|2
            var args = System.Environment.GetCommandLineArgs();
            int qi = System.Array.IndexOf(args, "-kuryeQuality");
            if (qi >= 0 && qi + 1 < args.Length && int.TryParse(args[qi + 1], out int forced)) Quality = (GraphicsQuality)Mathf.Clamp(forced, 0, 2);
            Apply();
        }

        /// <summary>Ekran kartına göre başlangıç kalitesi: tümleşik/zayıf kart Düşük, orta kart Orta, güçlü kart Yüksek.</summary>
        public static GraphicsQuality DetectQuality()
        {
            string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
            int vram = SystemInfo.graphicsMemorySize;
            bool integrated = gpu.Contains("intel") || gpu.Contains("uhd") || gpu.Contains("iris") || gpu.Contains("vega") ||
                              gpu.Contains("radeon(tm) graphics") || gpu.Contains("radeon graphics") || gpu.Contains("basic render");
            if (integrated || vram < 2500) return GraphicsQuality.Dusuk;
            if (vram < 6000) return GraphicsQuality.Orta;
            return GraphicsQuality.Yuksek;
        }

        public static void SetVolume(float v) { Volume = Mathf.Clamp01(v); PlayerPrefs.SetFloat("kurye_ses", Volume); Apply(); }
        public static void SetSensitivity(float v) { MouseSensitivity = Mathf.Clamp(v, 0.3f, 2.5f); PlayerPrefs.SetFloat("kurye_hassasiyet", MouseSensitivity); }
        public static void SetShadows(bool on) { Shadows = on; PlayerPrefs.SetInt("kurye_golge", on ? 1 : 0); Apply(); }
        public static void SetQuality(GraphicsQuality q) { Quality = q; PlayerPrefs.SetInt("kurye_kalite", (int)q); Apply(); }

        public static void SetFullscreen(bool on)
        {
            Fullscreen = on;
            PlayerPrefs.SetInt("kurye_tamekran", on ? 1 : 0);
            if (!Application.isEditor) Screen.fullScreenMode = on ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        public static void Apply()
        {
            AudioListener.volume = Volume;
            var gm = GameManager.I;
            bool shadows = Shadows && Quality != GraphicsQuality.Dusuk;
            if (gm != null && gm.time != null && gm.time.sun != null)
                gm.time.sun.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            ApplyQuality(gm);
        }

        /// <summary>
        /// Kaliteye göre: çözünürlük ölçeği, gölge mesafesi ve kademe sayısı, MSAA, kişi/araç çizim mesafesi.
        /// URP varlığı editörde proje dosyasıdır; değişiklik kalıcı olmasın diye sadece oyunda (build) uygulanır.
        /// </summary>
        static void ApplyQuality(GameManager gm)
        {
            var q = Quality;
            if (!Application.isEditor && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = q == GraphicsQuality.Dusuk ? 0.8f : 1f;
                urp.shadowDistance = q == GraphicsQuality.Yuksek ? 50f : 32f;
                urp.shadowCascadeCount = q == GraphicsQuality.Yuksek ? 4 : 2;
                urp.msaaSampleCount = q == GraphicsQuality.Dusuk ? 1 : urp.msaaSampleCount;
            }
            // kişiler ve araçlar uzakta çizilmez (katman bazlı mesafe; binalar her zaman görünür)
            var cam = gm != null && gm.camRig != null ? gm.camRig.cam : Camera.main;
            if (cam != null)
            {
                var d = new float[32];
                d[Layers.Detail] = q == GraphicsQuality.Dusuk ? 55f : q == GraphicsQuality.Orta ? 80f : 0f;
                d[Layers.Vehicle] = q == GraphicsQuality.Dusuk ? 150f : q == GraphicsQuality.Orta ? 220f : 0f;
                cam.layerCullDistances = d;
                cam.layerCullSpherical = true;
            }
        }
    }
}
