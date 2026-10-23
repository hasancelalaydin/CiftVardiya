using UnityEngine;

namespace Kurye
{
    /// <summary>Oyuncu ayarları (ses, kamera hassasiyeti, gölgeler, tam ekran). Bilgisayarda PlayerPrefs ile saklanır.</summary>
    public static class GameSettings
    {
        public static float Volume { get; private set; } = 0.8f;
        public static float MouseSensitivity { get; private set; } = 1f;
        public static bool Shadows { get; private set; } = true;
        public static bool Fullscreen { get; private set; }

        static bool loaded;

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            Volume = PlayerPrefs.GetFloat("kurye_ses", 0.8f);
            MouseSensitivity = PlayerPrefs.GetFloat("kurye_hassasiyet", 1f);
            Shadows = PlayerPrefs.GetInt("kurye_golge", 1) == 1;
            Fullscreen = PlayerPrefs.GetInt("kurye_tamekran", Screen.fullScreen ? 1 : 0) == 1;
            Apply();
        }

        public static void SetVolume(float v) { Volume = Mathf.Clamp01(v); PlayerPrefs.SetFloat("kurye_ses", Volume); Apply(); }
        public static void SetSensitivity(float v) { MouseSensitivity = Mathf.Clamp(v, 0.3f, 2.5f); PlayerPrefs.SetFloat("kurye_hassasiyet", MouseSensitivity); }
        public static void SetShadows(bool on) { Shadows = on; PlayerPrefs.SetInt("kurye_golge", on ? 1 : 0); Apply(); }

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
            if (gm != null && gm.time != null && gm.time.sun != null)
                gm.time.sun.shadows = Shadows ? LightShadows.Soft : LightShadows.None;
        }
    }
}
