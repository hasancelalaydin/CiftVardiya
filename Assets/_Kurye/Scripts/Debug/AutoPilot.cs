using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Otomatik test: oyunu kendi oynar (sipariş al-teslim et, sürüş, gece, polis, menüler),
    /// ekran görüntüsü ve rapor yazar, sonra kapanır.
    /// Başlatma: build'de "-kuryeTest [-kuryeOut klasör]", editörde Kurye > Otomatik Test.
    /// </summary>
    public class AutoPilot : MonoBehaviour
    {
        const string EditorMarker = "Temp/kurye_autotest";

        public static bool Requested
        {
            get
            {
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-kuryeTest") >= 0) return true;
                if (Application.isEditor && File.Exists(EditorMarker))
                {
                    File.Delete(EditorMarker);
                    return true;
                }
                return false;
            }
        }

        string outDir;
        readonly StringBuilder report = new StringBuilder();
        readonly List<string> errors = new List<string>();
        GameManager gm;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-kuryeOut");
            outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.persistentDataPath, "autotest");
            Directory.CreateDirectory(outDir);
            Application.logMessageReceived += OnLog;
        }

        void OnDestroy() => Application.logMessageReceived -= OnLog;

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                errors.Add($"[{type}] {msg}\n{stack}");
        }

        void Log(string s)
        {
            report.AppendLine($"[{Time.realtimeSinceStartup:0.0}s] {s}");
            Debug.Log("[AutoPilot] " + s);
        }

        AudioCapture capture;

        void Start()
        {
            gm = GameManager.I;
            capture = gm.camRig.gameObject.AddComponent<AudioCapture>();
            StartCoroutine(Run());
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
            Log("Ekran görüntüsü: " + name);
        }

        static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

        static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        void PlaceNear(ServicePoint p, float back)
        {
            var pos = p.position + p.facing * back + Vector3.up * 0.3f;
            float yaw = Mathf.Atan2(-p.facing.x, -p.facing.z) * Mathf.Rad2Deg;
            gm.player.Teleport(pos, yaw);
        }

        IEnumerator Run()
        {
            Log($"Başladı. Çözünürlük {Screen.width}x{Screen.height}, saat {DayNightCycle.Clock(gm.profile.hour)}");
            Log($"Şehir: {gm.city.restaurants.Count} restoran, {gm.city.customerDoors.Count} kapı, {gm.city.depots.Count} depo, {gm.city.dropSpots.Count} teslim noktası, {gm.city.lampHeads.Count} lamba");
            yield return Wait(3f);
            yield return Shot("01_baslangic");

            // FPS (3. şahıs, durağan)
            yield return MeasureFps("durağan");

            // --- telefon
            gm.jobs.TryGenerate();
            gm.jobs.TryGenerate();
            gm.phone.Open(PhoneUI.Screen.Paketci);
            yield return Wait(1.2f);
            yield return Shot("02_telefon_paketci");
            gm.phone.Close();

            // --- yemek siparişi
            var food = gm.jobs.offers.Find(o => !o.IsShady);
            if (food != null && gm.jobs.Accept(food))
            {
                Log($"Sipariş kabul: {food.pickup.name} -> {food.client} ({food.dropoff.Address}), ücret {food.pay}, süre {food.timeLimit:0}s");
                PlaceNear(food.pickup, 6.5f);
                yield return Wait(0.6f);
                Log($"Motordayken ipucu: {gm.interact.Hint ?? "(yok)"}");

                // motordan in, restorana yürü
                bool down = gm.courier.TryDismount();
                yield return Wait(0.8f);
                var av = gm.courier.avatar;
                var start = av.transform.position;
                GameInput.Override = true;
                GameInput.OverrideThrottle = 1f;
                yield return Wait(1.2f);
                GameInput.OverrideThrottle = 0f;
                GameInput.Override = false;
                Log($"Motordan indi: {down}, yaya {gm.OnFoot}, 1.2 sn yürüyüş {Vector3.Distance(start, av.transform.position):0.0} m");
                av.Teleport(food.pickup.position + food.pickup.facing * 1.4f, Yaw(-food.pickup.facing));
                yield return Wait(0.8f);
                Log("Restoranda istem: " + (gm.interact.Prompt ?? "(yok)"));
                yield return Shot("03_restoran_yaya");
                gm.jobs.Pickup(food);
                yield return Wait(0.5f);
                Log($"Paket elde: {food.carry}, binmeye çalış: {gm.courier.TryMount()} (binmemeli)");

                // motorun sepetine koy
                av.Teleport(gm.courier.BoxStandPoint, gm.player.transform.eulerAngles.y);
                yield return Wait(0.5f);
                Log("Sepette istem: " + (gm.interact.Prompt ?? "(yok)"));
                gm.courier.SetBoxOpen(true);
                yield return Wait(0.7f);
                Log("Sepet açıkken istem: " + (gm.interact.Prompt ?? "(yok)"));
                yield return Shot("04_sepet_acik");
                gm.jobs.PutInBox(food);
                yield return Wait(0.3f);
                bool up = gm.courier.TryMount();
                yield return Wait(0.3f);
                Log($"Paket sepette: {food.carry}, bindi: {up}, motor çalışıyor: {gm.player.EngineOn}, ipucu: {gm.interact.Hint}");

                // marş
                capture.Begin();
                yield return Wait(0.4f);
                gm.player.PressStarter();
                yield return Wait(0.3f);
                Log($"Marş: basılıyor {gm.player.Cranking}");
                yield return Wait(1.0f);
                Log($"Marş sonrası motor çalışıyor: {gm.player.EngineOn}");
                yield return Wait(1.0f);
                capture.End(Path.Combine(outDir, "ses_mars.wav"));

                // müşteride: in, sepetten al, teslim et
                PlaceNear(food.dropoff, 6.5f);
                yield return Wait(0.5f);
                gm.courier.TryDismount();
                av.Teleport(gm.courier.BoxStandPoint, gm.player.transform.eulerAngles.y);
                gm.courier.SetBoxOpen(true);
                yield return Wait(0.4f);
                gm.jobs.TakeFromBox(food);
                av.Teleport(food.dropoff.position + food.dropoff.facing * 1.4f, Yaw(-food.dropoff.facing));
                yield return Wait(1.5f);
                Log("Müşteride istem: " + (gm.interact.Prompt ?? "(yok)"));
                yield return Shot("05_musteri_teslim");
                int before = gm.profile.money;
                gm.jobs.Deliver(food);
                Log($"Teslim: para {before} -> {gm.profile.money}, itibar {gm.profile.reputation:0}, xp {gm.profile.xp}");
                av.Teleport(gm.courier.BoxStandPoint, gm.player.transform.eulerAngles.y);
                gm.courier.TryMount();
            }
            else Log("HATA: yemek teklifi yok veya kabul edilemedi");
            gm.player.StartEngineInstant();

            // --- sürüş
            var g = gm.city.roads;
            var a = g.Pos(g.Id(2, 4));
            var b = g.Pos(g.Id(3, 4));
            gm.player.Teleport(RoadGraph.Lane(a, b, 0.15f) + Vector3.up * 0.3f, 90f);
            yield return Wait(0.5f);
            capture.Begin();
            yield return Wait(1f); // rölanti
            GameInput.Override = true;
            GameInput.OverrideThrottle = 1f;
            yield return Wait(4f);
            Log($"4 sn gaz sonrası hız: {gm.player.SpeedKmh:0} km/h (azami {gm.player.MaxSpeedKmh:0})");
            GameInput.OverrideBoost = true;
            yield return Wait(1.5f);
            Log($"Boost ile hız: {gm.player.SpeedKmh:0} km/h");
            GameInput.OverrideBoost = false;
            yield return Shot("06_surus");
            yield return MeasureFps("sürüş");
            GameInput.OverrideSteer = 1f;
            yield return Wait(1.2f);
            GameInput.OverrideSteer = 0f;
            GameInput.OverrideThrottle = 0f;
            GameInput.OverrideBrake = true;
            yield return Wait(1.5f);
            GameInput.OverrideBrake = false;
            Log($"Frenden sonra hız: {gm.player.SpeedKmh:0} km/h");
            // gaz aç-kapa (kullanıcının şikayet ettiği durum)
            for (int i = 0; i < 4; i++)
            {
                GameInput.OverrideThrottle = 1f;
                yield return Wait(0.7f);
                GameInput.OverrideThrottle = 0f;
                yield return Wait(0.5f);
            }
            GameInput.OverrideBrake = true;
            yield return Wait(1f);
            GameInput.OverrideBrake = false;
            GameInput.Override = false;
            capture.End(Path.Combine(outDir, "ses_surus.wav"));

            // arayüz sesleri
            capture.Begin();
            AudioSynth.PlayUI(AudioSynth.Ding(), 0.35f, 0f);
            yield return Wait(0.8f);
            AudioSynth.PlayUI(AudioSynth.Cash(), 0.4f, 0f);
            yield return Wait(1f);
            AudioSynth.PlayUI(AudioSynth.Alert(), 0.4f, 0f);
            yield return Wait(0.8f);
            AudioSynth.PlayUI(AudioSynth.Horn(), 0.45f, 0f);
            yield return Wait(0.8f);
            AudioSynth.PlayUI(AudioSynth.Crash(), 0.5f, 0f);
            yield return Wait(0.8f);
            capture.End(Path.Combine(outDir, "ses_arayuz.wav"));
            gm.camRig.SetFirstPerson(true);
            yield return Wait(1f);
            yield return Shot("07_birinci_sahis");
            gm.camRig.SetFirstPerson(false);

            // --- gece
            gm.time.SkipTo(21.5f);
            yield return Wait(2.5f);
            Log($"Gece: vardiya {gm.time.CurrentShift}, gölge açık {gm.profile.shadyUnlocked}, gece seviyesi {gm.time.NightLevel:0.00}");
            gm.player.Teleport(RoadGraph.Lane(g.Pos(g.Id(4, 4)), g.Pos(g.Id(4, 5)), 0.3f) + Vector3.up * 0.3f, 0f);
            yield return Wait(1.5f);
            yield return Shot("08_gece_sehir");
            yield return MeasureFps("gece");

            // --- gece işi ve polis
            gm.jobs.TryGenerate();
            var shady = gm.jobs.offers.Find(o => o.IsShady);
            gm.phone.Open(PhoneUI.Screen.Golge);
            yield return Wait(1f);
            yield return Shot("09_telefon_golge");
            gm.phone.Close();
            if (shady != null && gm.jobs.Accept(shady))
            {
                PlaceNear(shady.pickup, 6f);
                yield return Wait(1f);
                gm.jobs.Pickup(shady);
                gm.jobs.PutInBox(shady);
                Log($"Kaçak paket alındı: {shady.pickup.name} -> {shady.dropoff.name ?? shady.dropoff.Address}, risk {shady.risk}");
                PoliceCar nearest = null;
                float best = float.MaxValue;
                foreach (var c in gm.police.Cars)
                {
                    if (c == null) continue;
                    float d = Vector3.Distance(c.transform.position, gm.player.transform.position);
                    if (d < best) { best = d; nearest = c; }
                }
                if (nearest != null)
                {
                    // polisin önünde, aynı yöne bakarak: kovalamaca başlayınca ondan kaçacağız
                    var p = nearest.transform.position + nearest.transform.forward * 16f + Vector3.up * 0.3f;
                    gm.player.Teleport(p, nearest.transform.eulerAngles.y);
                    for (int i = 0; i < 10; i++)
                    {
                        yield return Wait(0.5f);
                        if (gm.police.Chasing) break;
                    }
                    Log($"Polis yakınında: şüphe {gm.police.Suspicion:0}, kovalamaca {gm.police.Chasing}, görüldü {gm.police.PlayerSeen}");
                    yield return Shot("10_polis");
                    // kovalamaca sesi: kaçarken sirenler
                    capture.Begin();
                    GameInput.Override = true;
                    GameInput.OverrideThrottle = 1f;
                    yield return Wait(3f);
                    int sirens = 0;
                    foreach (var c in gm.police.Cars)
                        if (c != null && c.GetComponent<AudioSource>().isPlaying) sirens++;
                    Log($"Kovalamaca 3. sn: çalan siren {sirens}, kovalamaca {gm.police.Chasing}, hız {gm.player.SpeedKmh:0} km/h");
                    yield return Wait(3f);
                    GameInput.OverrideThrottle = 0f;
                    GameInput.Override = false;
                    capture.End(Path.Combine(outDir, "ses_polis.wav"));
                }
                else Log("Polis aracı bulunamadı");
            }
            else Log("HATA: gece işi yok veya kabul edilemedi");

            // --- menüler
            gm.menu.OpenMap();
            yield return Wait(0.8f);
            yield return Shot("11_harita");
            gm.mapScreen.Toggle(false);
            gm.profile.skillPoints += 2;
            gm.menu.OpenSkills();
            yield return Wait(0.8f);
            yield return Shot("12_beceriler");
            yield return Wait(0.2f);
            yield return CloseOverlay("Beceriler");
            gm.police.EndChase(true);
            gm.jobs.ConfiscateShady();
            gm.menu.OpenHome();
            yield return Wait(0.8f);
            yield return Shot("13_ev_garaj");
            yield return CloseOverlay("Ev");

            Log($"Bitti. Para {gm.profile.money}, seviye {gm.profile.level}, hata sayısı {errors.Count}");
            File.WriteAllText(Path.Combine(outDir, "rapor.txt"), report + "\n---- HATALAR (" + errors.Count + ") ----\n" + string.Join("\n", errors));
            yield return Wait(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        IEnumerator CloseOverlay(string name)
        {
            var go = GameObject.Find("Menuler/" + name);
            if (go != null) Destroy(go);
            yield return null;
        }

        IEnumerator MeasureFps(string label)
        {
            int frames = 0;
            float t0 = Time.realtimeSinceStartup;
            float worst = 0;
            while (Time.realtimeSinceStartup - t0 < 2.5f)
            {
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                frames++;
                yield return null;
            }
            float avg = frames / (Time.realtimeSinceStartup - t0);
            Log($"FPS ({label}): ortalama {avg:0}, en kötü kare {worst * 1000f:0} ms");
        }
    }
}
