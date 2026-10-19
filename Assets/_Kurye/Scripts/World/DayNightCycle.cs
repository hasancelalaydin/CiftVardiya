using UnityEngine;
using UnityEngine.Rendering;

namespace Kurye
{
    /// <summary>
    /// Oyun saati, güneş/ay, ortam ışığı, sis ve gece yanan pencereler/tabelalar.
    /// Gündüz vardiyası 06:00-20:00, gece vardiyası 20:00-06:00.
    /// </summary>
    public class DayNightCycle : MonoBehaviour
    {
        public const float DayStart = 6f, NightStart = 20f;
        public const int Rent = 120;

        public float secondsPerHour = 40f;
        public bool paused;

        public Light sun, moon;
        public float Daylight { get; private set; }
        public float NightLevel { get; private set; }
        public Shift CurrentShift { get; private set; }

        PlayerProfile profile;
        CityData city;
        Material sky;
        float emissionTimer;
        float lastAppliedNight = -1;

        public static Shift ShiftAt(float h) => h >= DayStart && h < NightStart ? Shift.Day : Shift.Night;

        public static string Clock(float h)
        {
            int hh = Mathf.FloorToInt(h) % 24;
            int mm = Mathf.FloorToInt((h - Mathf.Floor(h)) * 60f);
            return hh.ToString("00") + ":" + mm.ToString("00");
        }

        public void Init(CityData c, PlayerProfile p)
        {
            city = c;
            profile = p;

            sun = new GameObject("Gunes").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;

            moon = new GameObject("Ay").AddComponent<Light>();
            moon.transform.SetParent(transform, false);
            moon.type = LightType.Directional;
            moon.shadows = LightShadows.None;
            moon.color = new Color(0.55f, 0.65f, 1f);
            moon.transform.rotation = Quaternion.Euler(48, 150, 0);

            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                sky = new Material(skyShader);
                sky.SetFloat("_SunSize", 0.035f);
                sky.SetFloat("_AtmosphereThickness", 0.9f);
                RenderSettings.skybox = sky;
            }
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;

            CurrentShift = ShiftAt(profile.hour);
            Apply(true);
        }

        void Update()
        {
            if (profile == null) return;
            if (!paused)
            {
                float prev = profile.hour;
                profile.hour += Time.deltaTime / secondsPerHour;
                if (profile.hour >= 24f)
                {
                    profile.hour -= 24f;
                    profile.day++;
                }
                if (prev < DayStart && profile.hour >= DayStart) NewDay();
                CheckShift();
            }
            Apply(false);
        }

        void CheckShift()
        {
            var s = ShiftAt(profile.hour);
            if (s == CurrentShift) return;
            CurrentShift = s;
            GameEvents.RaiseShiftChanged(s);
        }

        void NewDay()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            profile.earnedToday = 0;
            gm.ChargeRent(Rent);
        }

        /// <summary>Saati ileri sarar (evde uyuma). Sabah 06:00 geçilirse kira kesilir.</summary>
        public void SkipTo(float targetHour)
        {
            float h = profile.hour;
            float delta = targetHour - h;
            if (delta <= 0) delta += 24f;
            bool passesMorning = (DayStart - h + 24f) % 24f < delta && (DayStart - h + 24f) % 24f > 0.0001f;
            profile.hour = targetHour % 24f;
            if (h + delta >= 24f) profile.day++;
            if (passesMorning) NewDay();
            CheckShift();
            Apply(true);
        }

        void Apply(bool force)
        {
            float h = profile.hour;
            // güneş 05:30'da doğar, 19:30'da batar
            float t = (h - 5.5f) / 14f;
            float angle = t * 180f;
            float elev = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            if (t < 0 || t > 1) elev = -Mathf.Min(Mathf.Abs(t), Mathf.Abs(t - 1)) * 2f;
            Daylight = Mathf.Clamp01((elev + 0.06f) / 0.34f);
            Daylight = Daylight * Daylight * (3 - 2 * Daylight);
            NightLevel = 1f - Mathf.Clamp01((elev + 0.02f) / 0.2f);

            sun.transform.rotation = Quaternion.Euler(Mathf.Clamp(angle, -10, 190), -35f, 0);
            float warm = Mathf.Clamp01(elev * 3f);
            sun.color = Color.Lerp(new Color(1f, 0.52f, 0.3f), new Color(1f, 0.96f, 0.9f), warm);
            sun.intensity = 1.35f * Daylight;
            sun.enabled = Daylight > 0.01f;
            moon.intensity = 0.38f * NightLevel;
            moon.enabled = NightLevel > 0.01f;

            float dusk = Mathf.Clamp01(1f - Mathf.Abs(Daylight - 0.4f) / 0.4f) * (1 - warm);
            Color skyCol = Color.Lerp(new Color(0.07f, 0.09f, 0.2f), new Color(0.6f, 0.7f, 0.86f), Daylight);
            Color eqCol = Color.Lerp(new Color(0.06f, 0.07f, 0.14f), new Color(0.74f, 0.7f, 0.66f), Daylight);
            eqCol = Color.Lerp(eqCol, new Color(0.85f, 0.5f, 0.45f), dusk * 0.5f);
            Color groundCol = Color.Lerp(new Color(0.03f, 0.03f, 0.05f), new Color(0.36f, 0.33f, 0.29f), Daylight);
            RenderSettings.ambientSkyColor = skyCol;
            RenderSettings.ambientEquatorColor = eqCol;
            RenderSettings.ambientGroundColor = groundCol;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(eqCol);
            sh.AddDirectionalLight(Vector3.up, (skyCol - eqCol) * 0.8f, 1f);
            sh.AddDirectionalLight(Vector3.down, (groundCol - eqCol) * 0.8f, 1f);
            RenderSettings.ambientProbe = sh;

            Color fog = Color.Lerp(new Color(0.06f, 0.07f, 0.13f), new Color(0.72f, 0.74f, 0.82f), Daylight);
            fog = Color.Lerp(fog, new Color(0.9f, 0.6f, 0.55f), dusk * 0.45f);
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = Mathf.Lerp(60f, 180f, Daylight);
            RenderSettings.fogEndDistance = Mathf.Lerp(900f, 2200f, Daylight);

            if (sky != null)
            {
                sky.SetFloat("_Exposure", Mathf.Lerp(0.06f, 1.25f, Daylight));
                sky.SetColor("_SkyTint", Color.Lerp(new Color(0.25f, 0.28f, 0.5f), new Color(0.5f, 0.52f, 0.6f), Daylight));
                sky.SetColor("_GroundColor", Color.Lerp(new Color(0.05f, 0.05f, 0.08f), new Color(0.42f, 0.4f, 0.42f), Daylight));
            }

            emissionTimer -= Time.unscaledDeltaTime;
            if (force || (emissionTimer <= 0 && Mathf.Abs(NightLevel - lastAppliedNight) > 0.005f))
            {
                emissionTimer = 0.4f;
                lastAppliedNight = NightLevel;
                ApplyEmission(NightLevel);
            }
        }

        void ApplyEmission(float night)
        {
            if (city == null) return;
            float n = night * night;
            foreach (var m in city.windowMats) Mats.SetEmission(m, Color.white * (1.1f * n));
            for (int i = 0; i < city.neonMats.Count; i++)
                Mats.SetEmission(city.neonMats[i], city.neonColors[i] * (0.08f + 1.6f * n));
            Mats.SetEmission(city.lampBulbMat, new Color(1f, 0.85f, 0.55f) * (4f * n));
            Mats.SetEmission(city.shopGlassMat, new Color(1f, 0.82f, 0.55f) * (0.42f * n));
        }
    }

    /// <summary>
    /// Yüzlerce sokak lambası var ama gerçek ışık sadece oyuncuya en yakın birkaçında yanar
    /// (ampul malzemesi her yerde parlar). Böylece gece performans düşmez.
    /// </summary>
    public class StreetLights : MonoBehaviour
    {
        public int poolSize = 14;
        Light[] pool;
        CityData city;
        DayNightCycle time;
        Transform follow;
        float timer;
        readonly int[] nearest = new int[32];
        readonly float[] nearestDist = new float[32];

        public void Init(CityData c, DayNightCycle t, Transform followTarget)
        {
            city = c;
            time = t;
            follow = followTarget;
            pool = new Light[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var l = new GameObject("SokakIsigi").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.type = LightType.Point;
                l.range = 24f;
                l.color = new Color(1f, 0.82f, 0.55f);
                l.shadows = LightShadows.None;
                l.enabled = false;
                pool[i] = l;
            }
        }

        void Update()
        {
            if (city == null || follow == null) return;
            float night = time.NightLevel;
            bool on = night > 0.15f;
            timer -= Time.deltaTime;
            if (timer > 0 && on == pool[0].enabled) return;
            timer = 0.35f;
            if (!on)
            {
                foreach (var l in pool) l.enabled = false;
                return;
            }
            // en yakın N lambayı bul (kısmi seçme)
            int n = Mathf.Min(poolSize, city.lampHeads.Count);
            for (int i = 0; i < n; i++) nearestDist[i] = float.MaxValue;
            Vector3 p = follow.position;
            for (int k = 0; k < city.lampHeads.Count; k++)
            {
                float d = (city.lampHeads[k] - p).sqrMagnitude;
                if (d >= nearestDist[n - 1]) continue;
                int j = n - 1;
                while (j > 0 && nearestDist[j - 1] > d)
                {
                    nearestDist[j] = nearestDist[j - 1];
                    nearest[j] = nearest[j - 1];
                    j--;
                }
                nearestDist[j] = d;
                nearest[j] = k;
            }
            for (int i = 0; i < pool.Length; i++)
            {
                if (i >= n) { pool[i].enabled = false; continue; }
                pool[i].enabled = true;
                pool[i].transform.position = city.lampHeads[nearest[i]];
                // URP ışıkları mesafenin karesiyle söner: 5-8 m aşağıdaki yolu aydınlatmak için yüksek değer gerekir
                pool[i].intensity = 48f * night;
            }
        }
    }
}
