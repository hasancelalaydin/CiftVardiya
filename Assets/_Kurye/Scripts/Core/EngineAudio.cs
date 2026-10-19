using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Gerçek zamanlı motor sesi (OnAudioFilterRead). Klip perdesini oynatmak yerine frekansı örnek örnek
    /// yumuşatarak sentezler: cızırtı, tık ve ani perde sıçraması olmaz. Tiz kısım alçak geçiren filtreyle kesilir.
    /// İki ses var: marş motoru (cranking) ve çalışan motor. Kontak kapalıyken sessiz.
    /// Ayrı bir alt nesnede durur (aynı nesnedeki başka AudioSource'lara karışmasın).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class EngineAudio : MonoBehaviour
    {
        [Range(0, 1)] public float rpm;       // 0 rölanti, 1 azami devir
        [Range(0, 1)] public float throttle;  // gaz
        public bool boosting;
        public bool running;                  // motor çalışıyor
        public bool cranking;                 // marşa basılıyor
        public float volume = 0.36f;

        // ana iş parçacığından ses iş parçacığına hedefler
        volatile float targetRpm, targetThrottle, targetVol, targetRun, targetCrank;
        // ses iş parçacığı durumu
        float curRpm, curThrottle, curVol, curRun, curCrank;
        double phase, halfPhase, crankPhase, crankTime;
        float lp1, lp2, noise1, noise2, hpOut, hpPrev;
        int sampleRate;
        float blipTimer;
        readonly System.Random rnd = new System.Random(17);

        public static EngineAudio Create(Transform parent)
        {
            var go = new GameObject("MotorSesi");
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            src.volume = 1f;
            var e = go.AddComponent<EngineAudio>();
            src.Play();
            return e;
        }

        /// <summary>Motor ilk çalıştığında kısa devir yükselmesi ("vınn").</summary>
        public void Blip() => blipTimer = 0.55f;

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            if (sampleRate <= 0) sampleRate = 48000;
        }

        void Update()
        {
            float blip = 0f;
            if (blipTimer > 0)
            {
                blipTimer -= Time.deltaTime;
                float t = 1f - blipTimer / 0.55f;
                blip = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.45f;
            }
            targetRpm = Mathf.Clamp01(Mathf.Max(rpm, blip));
            targetThrottle = Mathf.Clamp01(Mathf.Max(throttle, blip));
            targetRun = running ? 1f : 0f;
            targetCrank = cranking ? 1f : 0f;
            bool silent = Time.timeScale == 0f || AudioListener.pause || (!running && !cranking);
            // rölantide kısık (sürekli uğultu yorucu oluyordu), gaz ve devirle açılır
            float runVol = volume * (0.3f + 0.42f * targetThrottle + 0.28f * targetRpm) * (boosting ? 1.1f : 1f);
            targetVol = silent ? 0f : cranking ? volume * 0.75f : runVol;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float dt = 1f / sampleRate;
            // ~40 ms yumuşatma: parametre değişimi "zipper" gürültüsü yapmasın
            float smooth = 1f - Mathf.Exp(-dt / 0.04f);
            float smoothVol = 1f - Mathf.Exp(-dt / 0.06f);
            float smoothMix = 1f - Mathf.Exp(-dt / 0.03f);
            float tr = targetRpm, tt = targetThrottle, tv = targetVol, trun = targetRun, tcr = targetCrank;
            const float TwoPi = Mathf.PI * 2f;
            // 70 Hz yüksek geçiren: alt bas uğultusunu (rumble) keser
            float rc = 1f / (TwoPi * 70f);
            float hpA = rc / (rc + dt);

            for (int i = 0; i < data.Length; i += channels)
            {
                curRpm += (tr - curRpm) * smooth;
                curThrottle += (tt - curThrottle) * smooth;
                curVol += (tv - curVol) * smoothVol;
                curRun += (trun - curRun) * smoothMix;
                curCrank += (tcr - curCrank) * smoothMix;

                float s = 0f;
                if (curRun > 0.001f)
                {
                    // algılanan motor notası: rölantide pıt-pıt, devirde vızıltı
                    float f = 66f + 96f * curRpm;
                    phase += f * dt;
                    if (phase >= 1.0) phase -= 1.0;
                    halfPhase += f * 0.5f * dt;
                    if (halfPhase >= 1.0) halfPhase -= 1.0;
                    float p = (float)phase * TwoPi;
                    float hp = (float)halfPhase * TwoPi;
                    // bant sınırlı harmonik yığını (testere dişi yok -> aliasing/cızırtı yok)
                    float e = Mathf.Sin(p) * 0.5f + Mathf.Sin(2f * p) * 0.28f + Mathf.Sin(3f * p) * 0.14f
                              + Mathf.Sin(4f * p) * 0.07f + Mathf.Sin(5f * p) * 0.035f;
                    // tek silindir, 4 zamanlı: her iki turda bir patlama -> hafif yarım frekans genlik dalgası
                    e *= 0.84f + 0.16f * (0.5f + 0.5f * Mathf.Sin(hp));
                    // emme sesi: çift filtreli (~250 Hz) yumuşak gürültü
                    float n = (float)(rnd.NextDouble() * 2.0 - 1.0);
                    noise1 += (n - noise1) * 0.035f;
                    noise2 += (noise1 - noise2) * 0.035f;
                    e += noise2 * (0.15f + 0.35f * curThrottle);
                    s += e * curRun;
                }
                if (curCrank > 0.001f)
                {
                    // marş motoru: ~170 Hz vızıltı, sıkıştırma zamanlarında 7 Hz "ırr-ırr" dalgalanması
                    crankTime += dt;
                    float cf = 165f + 25f * Mathf.Sin(TwoPi * 7f * (float)crankTime);
                    crankPhase += cf * dt;
                    if (crankPhase >= 1.0) crankPhase -= 1.0;
                    float cp = (float)crankPhase * TwoPi;
                    float crank = Mathf.Sin(cp) * 0.45f + Mathf.Sin(2f * cp) * 0.3f + Mathf.Sin(3f * cp) * 0.12f;
                    crank *= 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(TwoPi * 7f * (float)crankTime));
                    s += crank * curCrank;
                }
                else crankTime = 0;

                // yumuşak doyum (sıcak ton, kırpılma yok)
                s = (float)System.Math.Tanh(s * (0.9f + 0.4f * curThrottle));
                // iki kademeli alçak geçiren: rölantide ~550 Hz, tam gazda ~1.3 kHz
                float a = 0.07f + 0.1f * Mathf.Max(curThrottle, curRpm * 0.6f);
                lp1 += (s - lp1) * a;
                lp2 += (lp1 - lp2) * a;
                // yüksek geçiren (70 Hz)
                hpOut = hpA * (hpOut + lp2 - hpPrev);
                hpPrev = lp2;
                float outv = hpOut * curVol;

                for (int c = 0; c < channels; c++) data[i + c] += outv;
            }
        }
    }
}
