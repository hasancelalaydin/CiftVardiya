using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Otomatik test: oyunu kendi oynar (sipariş al-teslim et, sürüş, GPS takibi, gece, polis, market, ev, tamir),
    /// şehrin yeni bölgelerinden ve arayüzden ekran görüntüsü alır, rapor yazar, sonra kapanır.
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

        /// <summary>Kamerayı elle konumlandırıp çek (kamera takibi geçici kapalı).</summary>
        IEnumerator CamShot(string name, Vector3 pos, Vector3 lookAt, float wait = 0.8f, float fov = 60f)
        {
            gm.camRig.menuMode = true;
            var t = gm.camRig.transform;
            t.position = pos;
            t.rotation = Quaternion.LookRotation(lookAt - pos);
            gm.camRig.cam.fieldOfView = fov;
            yield return Wait(wait);
            t.position = pos;
            t.rotation = Quaternion.LookRotation(lookAt - pos);
            yield return Shot(name);
            gm.camRig.menuMode = false;
        }

        static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

        static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        static Vector3 G(float x, float z, float lift = 0f) => new Vector3(x, CityTerrain.Height(x, z) + lift, z);

        void PlaceNear(ServicePoint p, float back)
        {
            var pos = p.position + p.facing * back + Vector3.up * 0.3f;
            float yaw = Mathf.Atan2(-p.facing.x, -p.facing.z) * Mathf.Rad2Deg;
            gm.player.Teleport(pos, yaw);
        }

        void CloseOverlay(string name)
        {
            var go = GameObject.Find("Menuler/" + name);
            if (go != null) Destroy(go);
        }

        void Call(object target, string method)
        {
            var mi = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            mi?.Invoke(target, null);
        }

        IEnumerator Run()
        {
            Log($"Başladı. Çözünürlük {Screen.width}x{Screen.height}, saat {DayNightCycle.Clock(gm.profile.hour)}");
            Log($"Ekran kartı: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB), otomatik kalite {GameSettings.DetectQuality()}, kullanılan {GameSettings.Quality}");
            var city = gm.city;
            var g = city.roads;
            Log($"Şehir: {city.restaurants.Count} restoran, {city.customerDoors.Count} kapı, {city.depots.Count} depo, {city.dropSpots.Count} teslim noktası, {city.lampHeads.Count} lamba");
            Log($"Yol ağı: {g.Count} düğüm, {g.EdgeCount} kenar; trafik ışıklı kavşak {city.signalNodes.Count}, market {city.markets.Count} (içine girilen {city.markets.FindAll(m => m.walkIn).Count}), tamirci {city.mechanics.Count}, durak {city.busStops.Count}, restoran sandalyesi {city.seats.Count}, ev içi {(city.homeInfo != null ? "var" : "YOK")}");

            // --- ana menü
            gm.menu.ShowMainMenu(true, null);
            yield return Wait(1.5f);
            yield return Shot("00_ana_menu");
            gm.menu.StartFromMenu();
            yield return Wait(2f);
            yield return Shot("01_baslangic");
            yield return MeasureFps("durağan");

            // --- telefon
            gm.jobs.TryGenerate();
            gm.jobs.TryGenerate();
            gm.phone.Open(PhoneUI.Screen.Home);
            yield return Wait(1.0f);
            yield return Shot("02_telefon_ana");
            gm.phone.Show(PhoneUI.Screen.Paketci);
            yield return Wait(1.0f);
            yield return Shot("03_telefon_paketci");
            gm.phone.Close();

            // --- yemek siparişi (eski akış)
            var food = gm.jobs.offers.Find(o => !o.IsShady);
            if (food != null && gm.jobs.Accept(food))
            {
                Log($"Sipariş kabul: {food.pickup.name} -> {food.client} ({food.dropoff.Address}), ücret {food.pay}, süre {food.timeLimit:0}s");
                gm.phone.Open(PhoneUI.Screen.Paketci);
                yield return Wait(0.8f);
                yield return Shot("04_telefon_aktif_is");
                gm.phone.Close();
                PlaceNear(food.pickup, 6.5f);
                yield return Wait(0.6f);
                bool down = gm.courier.TryDismount();
                yield return Wait(0.8f);
                var av = gm.courier.avatar;
                av.Teleport(food.pickup.position + food.pickup.facing * 1.4f, Yaw(-food.pickup.facing));
                yield return Wait(0.8f);
                Log($"Motordan indi: {down}, restoranda istem: " + (gm.interact.Prompt ?? "(yok)"));
                yield return Shot("05_restoran_yaya");
                {
                    // yürüyen kuryenin kaskı: önden ve arkadan yakın (kafa/kask modeli içten dışa görünmemeli)
                    var at = av.transform;
                    var hp = at.position + Vector3.up * 1.62f;
                    yield return CamShot("05b_kurye_kask_on", hp + at.forward * 1.3f + Vector3.up * 0.1f, hp, 0.35f, 40f);
                    yield return CamShot("05c_kurye_kask_arka", hp - at.forward * 1.3f + Vector3.up * 0.25f, hp, 0.3f, 40f);
                }
                gm.jobs.Pickup(food);
                yield return Wait(0.3f);
                {
                    // paket tek elde, bacağın yanında
                    var at = av.transform;
                    var c0 = at.position + Vector3.up * 0.95f;
                    yield return CamShot("05d_paket_tek_el", c0 + at.right * 2.3f + at.forward * 0.8f + Vector3.up * 0.3f, c0, 0.3f, 45f);
                }
                av.Teleport(gm.courier.BoxStandPoint, gm.player.transform.eulerAngles.y);
                gm.courier.SetBoxOpen(true);
                yield return Wait(0.5f);
                gm.jobs.PutInBox(food);
                bool up = gm.courier.TryMount();
                gm.player.PressStarter();
                yield return Wait(1.2f);
                Log($"Paket sepette: {food.carry}, bindi: {up}, motor çalışıyor: {gm.player.EngineOn}");

                // GPS'i izleyerek müşteriye sür (rota kararlılığı ölçümü)
                yield return FollowGps(food, 40f);

                PlaceNear(food.dropoff, 6.5f);
                yield return Wait(0.5f);
                gm.courier.TryDismount();
                av.Teleport(gm.courier.BoxStandPoint, gm.player.transform.eulerAngles.y);
                gm.courier.SetBoxOpen(true);
                yield return Wait(0.4f);
                gm.jobs.TakeFromBox(food);
                av.Teleport(food.dropoff.position + food.dropoff.facing * 1.4f, Yaw(-food.dropoff.facing));
                yield return Wait(1.2f);
                yield return Shot("06_musteri_yaya_hud");
                int before = gm.profile.money;
                gm.jobs.Deliver(food);
                Log($"Teslim: para {before} -> {gm.profile.money}, hız paneli yürürken görünür: {GameObject.Find("HUD/Hiz")?.activeSelf}");
                av.Teleport(gm.courier.BoxStandPoint, gm.player.transform.eulerAngles.y);
                gm.courier.TryMount();
            }
            else Log("HATA: yemek teklifi yok veya kabul edilemedi");
            gm.player.StartEngineInstant();

            // --- sürüş + nitro yavaşlaması
            var a0 = g.Pos(g.Id(2, 4));
            var b0 = g.Pos(g.Id(3, 4));
            gm.player.Teleport(RoadGraph.Lane(a0, b0, 0.1f) + Vector3.up * 0.3f, 90f);
            yield return Wait(0.5f);
            GameInput.Override = true;
            GameInput.OverrideThrottle = 1f;
            yield return Wait(3.5f);
            Log($"Gaz: {gm.player.SpeedKmh:0} km/h (azami {gm.player.MaxSpeedKmh:0})");
            GameInput.OverrideBoost = true;
            yield return Wait(1.6f);
            float boosted = gm.player.SpeedKmh;
            GameInput.OverrideBoost = false;
            yield return Wait(1.5f);
            float after15 = gm.player.SpeedKmh;
            yield return Wait(2.5f);
            Log($"Nitro: {boosted:0} km/h; bıraktıktan 1.5 sn sonra {after15:0}, 4 sn sonra {gm.player.SpeedKmh:0} km/h (yavaş yavaş inmeli)");
            yield return Shot("07_surus");
            GameInput.OverrideThrottle = 0f;
            GameInput.OverrideBrake = true;
            yield return Wait(1.5f);
            GameInput.OverrideBrake = false;
            GameInput.Override = false;
            yield return MeasureFps("sürüş");
            {
                gm.player.Stop();
                var st = gm.player.transform;
                var bp = st.position + Vector3.up * 1.25f - st.forward * 0.55f;
                yield return CamShot("07b_canta_logo", bp - st.forward * 2.2f + st.right * 1.1f + Vector3.up * 0.25f, bp, 0.3f, 40f);
            }

            // --- tepe: Bağlar yokuşu
            {
                float x = 7 * g.pitch + RoadGraph.LaneOffset;
                float z0 = 6 * g.pitch + 12f;
                gm.player.Teleport(G(x, z0, 0.4f), 0f);
                yield return Wait(0.5f);
                float y0 = gm.player.transform.position.y;
                GameInput.Override = true;
                GameInput.OverrideThrottle = 1f;
                yield return Wait(4.5f);
                var tp = gm.player.transform.position;
                Log($"Yokuş: {tp.z - z0:0} m ilerledi, {tp.y - y0:0.0} m tırmandı, hız {gm.player.SpeedKmh:0} km/h, arazi farkı {tp.y - CityTerrain.Height(tp):0.00}");
                GameInput.OverrideThrottle = 0f;
                GameInput.OverrideBrake = true;
                yield return Wait(0.8f);
                yield return Shot("08_tepe_motor");
                GameInput.OverrideBrake = false;
                GameInput.Override = false;
                yield return CamShot("09_tepe_genel", G(5.5f * g.pitch, 5.2f * g.pitch, 32f), G(7.6f * g.pitch, 8.2f * g.pitch, 2f));
                // tepeye tırmanan cadde, yol seviyesinden
                yield return CamShot("09b_tepe_yokus", G(7 * g.pitch + 3f, 5.6f * g.pitch, 2.4f), G(7 * g.pitch, 8.8f * g.pitch, 1.5f));
            }

            // --- kasis: hızlı geçişte motor hasarı en fazla %5
            {
                var bumps = FindObjectsByType<SpeedBump>(FindObjectsSortMode.None);
                if (bumps.Length > 0)
                {
                    var bt = bumps[0].transform;
                    var dir = bt.forward;
                    dir.y = 0;
                    dir.Normalize();
                    var right = Vector3.Cross(Vector3.up, dir);
                    var start = bt.position - dir * 28f + right * RoadGraph.LaneOffset;
                    gm.profile.scooterHealth = 100f;
                    gm.player.StartEngineInstant();
                    gm.player.Teleport(new Vector3(start.x, 0.3f, start.z), Yaw(dir));
                    yield return Wait(0.3f);
                    GameInput.Override = true;
                    GameInput.OverrideThrottle = 1f;
                    GameInput.OverrideBoost = true;
                    float maxKmh = 0f, t0 = Time.time;
                    while (Time.time - t0 < 4.5f) { maxKmh = Mathf.Max(maxKmh, gm.player.SpeedKmh); yield return null; }
                    GameInput.OverrideBoost = false;
                    GameInput.OverrideThrottle = 0f;
                    GameInput.OverrideBrake = true;
                    yield return Wait(1f);
                    GameInput.OverrideBrake = false;
                    GameInput.Override = false;
                    float dmg = 100f - gm.profile.scooterHealth;
                    Log($"Kasis: azami {maxKmh:0} km/h, geçtikten sonra motor hasarı %{dmg:0.0} (sınır %{ScooterController.MaxBumpDamage:0}){(dmg > ScooterController.MaxBumpDamage + 0.01f ? "  << SINIR AŞILDI (başka çarpma olabilir)" : "")}");
                    gm.profile.scooterHealth = 100f;
                }
                else Log("HATA: kasis bulunamadı");
            }

            // --- şehir manzaraları
            var dn = g.Pos(g.Id(7, 4));
            yield return CamShot("10_capraz_bulvar", dn + new Vector3(-24, 14, -28), dn + new Vector3(30, 0, 30));
            var dn2 = g.Pos(g.Id(2, 7));
            yield return CamShot("10b_capraz_bulvar_kb", dn2 + new Vector3(24, 14, -28), dn2 + new Vector3(-30, 0, 30));
            float ax = 3.5f * g.pitch, az = 4 * g.pitch;
            yield return CamShot("11_ara_sokak", new Vector3(ax + 1, 2.0f, az + 2), new Vector3(ax, 2.2f, az + 40));
            float bxp = 3 * g.pitch;
            // kamera dere yatağının üstünde (bina yok), köprüye bakar
            yield return CamShot("12_dere_kopru", new Vector3(bxp + 16, 4.5f, city.creekZ - 2.5f), new Vector3(bxp, 0.2f, city.creekZ));
            var sc = city.BlockCenter(4, 1);
            yield return CamShot("13_okul", sc + new Vector3(-8, 7, -44), sc + new Vector3(0, 2, 0));
            var cc = city.BlockCenter(1, 5);
            yield return CamShot("14_insaat", cc + new Vector3(44, 9, -40), cc + new Vector3(0, 8, 0));
            if (city.signalNodes.Count > 0)
            {
                var sn = g.Pos(city.signalNodes[0]);
                yield return CamShot("15_trafik_isigi", sn + new Vector3(-6, 3.2f, -22), sn + new Vector3(4, 3, 0));
            }
            if (city.restaurants.Count > 0)
            {
                var r0 = city.restaurants[0];
                yield return CamShot("16_dukkanlar", r0.position + r0.facing * 9f + Vector3.up * 2.2f + Vector3.Cross(Vector3.up, r0.facing) * 4f, r0.position + Vector3.up * 2f);
            }
            {
                // sahil: plaj, yürüyüş yolu, yüksek binalar
                float bxw = city.blocksX * g.pitch + CityGenerator.RoadWidth / 2;
                float zm = 4.5f * g.pitch;
                yield return CamShot("39_sahil_plaj", new Vector3(bxw + 3f, 3.2f, zm - 45f), new Vector3(bxw + 22f, 1f, zm + 10f));
                yield return CamShot("39b_sahil_kuleler", new Vector3(bxw + 40f, 7f, zm - 35f), new Vector3(bxw - 70f, 24f, zm + 15f));
                if (city.home != null)
                    yield return CamShot("26e_apartman", city.home.position + city.home.facing * 14f + Vector3.up * 4f + Vector3.Cross(Vector3.up, city.home.facing) * 6f,
                        city.home.position + Vector3.up * 4.5f - city.home.facing * 6f);
            }

            // --- yakın plan kafalar (görsel hata kontrolü)
            {
                Pedestrian best = null;
                float bd = float.MaxValue;
                foreach (var p in FindObjectsByType<Pedestrian>(FindObjectsSortMode.None))
                {
                    if (!p.gameObject.activeInHierarchy) continue;
                    float d = (p.transform.position - gm.PlayerPos).sqrMagnitude;
                    if (d < bd) { bd = d; best = p; }
                }
                if (best != null)
                {
                    best.enabled = false;
                    var ht = best.transform;
                    var head = ht.position + Vector3.up * 1.62f;
                    yield return CamShot("17_kafa_yakin_on", head + ht.forward * 1.1f + Vector3.up * 0.05f, head, 0.4f, 40f);
                    yield return CamShot("18_kafa_yakin_yan", head + ht.right * 1.0f + ht.forward * 0.4f + Vector3.up * 0.2f, head, 0.3f, 40f);
                    yield return CamShot("19_kafa_yakin_arka", head - ht.forward * 1.0f + Vector3.up * 0.35f, head, 0.3f, 40f);
                    best.enabled = true;
                }
            }

            // --- benzinlik ve pompacı
            if (city.gasStation != null)
            {
                gm.profile.fuel = 1f;
                PlaceNear(city.gasStation, 1.5f);
                yield return Wait(0.8f);
                Log("Benzinlik istemi: " + (gm.interact.Prompt ?? "(yok)"));
                Call(gm.interact, "Refuel");
                yield return Wait(1.2f);
                Log($"Depo: {gm.profile.fuel:0.0} L");
                var gp = city.gasStation.position;
                yield return CamShot("20_benzinlik_pompaci", gp + new Vector3(-7, 2.4f, -9), gp + new Vector3(2, 1.2f, 2));
                yield return CamShot("20c_benzinlik_genel", gp + new Vector3(-22, 14, -24), gp + new Vector3(8, 0, 12));
                var st = gm.player.transform;
                var rh = st.position + Vector3.up * 1.6f;
                yield return CamShot("20b_surucu_kask", rh + st.forward * 1.6f + st.right * 0.5f + Vector3.up * 0.15f, rh, 0.35f, 40f);
            }

            // --- market: raf, sepet, kasa, çanta
            var mk = city.markets.Find(m => m.walkIn);
            if (mk != null)
            {
                gm.profile.money = Mathf.Max(gm.profile.money, 300);
                gm.profile.hunger = 20f;
                gm.player.Teleport(mk.door + (mk.door - mk.cashierSpot).normalized * 4f + Vector3.up * 0.3f, 0);
                yield return Wait(0.5f);
                gm.courier.TryDismount();
                yield return Wait(0.5f);
                var av = gm.courier.avatar;
                av.Teleport(mk.door, 0);
                yield return Wait(0.6f);
                var sh = mk.shelves[0];
                av.Teleport(sh.position, Yaw(-sh.facing));
                yield return Wait(1.0f);
                Log($"Market: içeride {(gm.market.Inside != null ? gm.market.Inside.name : "DEĞİL")}, raf istemi: {gm.interact.Prompt ?? "(yok)"}");
                yield return Shot("21_market_ici");
                gm.menu.OpenShelf(sh.category);
                yield return Wait(0.6f);
                yield return Shot("22_market_raf");
                CloseOverlay("Raf");
                foreach (var it in ShopCatalog.InCategory(sh.category)) { gm.market.AddToBasket(it.id); if (gm.market.basket.Count >= 2) break; }
                gm.market.AddToBasket("kahve");
                av.Teleport(mk.cashierSpot, Yaw(mk.cashierPos - mk.cashierSpot));
                yield return Wait(0.8f);
                Log($"Kasa istemi: {gm.interact.Prompt ?? "(yok)"}");
                gm.menu.OpenCheckout();
                yield return Wait(0.6f);
                yield return Shot("23_market_kasa");
                int m0 = gm.profile.money;
                bool paid = gm.market.Checkout();
                CloseOverlay("Kasa");
                Log($"Ödeme: {paid}, para {m0} -> {gm.profile.money}, çantada {gm.profile.inventory.Count} çeşit");
                float h0 = gm.profile.hunger;
                if (gm.profile.inventory.Count > 0) gm.market.Eat(gm.profile.inventory[0].id);
                Log($"Yedi: tokluk {h0:0} -> {gm.profile.hunger:0}");
                gm.menu.OpenInventory();
                yield return Wait(0.6f);
                yield return Shot("24_canta");
                CloseOverlay("Canta");
                gm.phone.Open(PhoneUI.Screen.Canta);
                yield return Wait(0.8f);
                yield return Shot("25_telefon_canta");
                gm.phone.Close();
                av.Teleport(mk.door, 0);
                yield return Wait(0.5f);
                av.Teleport(gm.courier.BoxStandPoint, 0);
                gm.courier.TryMount();
            }
            else Log("HATA: içine girilen market yok");

            // --- ev içi, uyku
            var hi = city.homeInfo;
            if (hi != null)
            {
                gm.HomeSpawn(out var hp, out var hy);
                gm.player.Teleport(hp, hy);
                yield return Wait(0.5f);
                gm.courier.TryDismount();
                yield return Wait(0.4f);
                var av = gm.courier.avatar;
                av.Teleport(hi.door, 0);
                yield return Wait(0.4f);
                av.Teleport(hi.laptop, 0);
                yield return Wait(0.8f);
                Log($"Ev: bilgisayar istemi: {gm.interact.Prompt ?? "(yok)"}");
                av.Teleport(hi.bed, 0);
                yield return Wait(0.8f);
                Log($"Ev: yatak istemi: {gm.interact.Prompt ?? "(yok)"}");
                yield return Shot("26_ev_ici");
                var mid = new Vector3(hi.interior.center.x, hi.floorY + 1.7f, hi.interior.center.y);
                yield return CamShot("27_ev_ici_genis", new Vector3(hi.interior.xMin + 0.4f, hi.floorY + 2.3f, hi.interior.yMin + 0.4f), mid + Vector3.down * 0.6f, 0.5f, 75f);
                if (hi.flatDoorHinge != null)
                {
                    var door = hi.flatDoorHinge.GetComponent<HomeDoor>();
                    av.Teleport(hi.flatDoor, Yaw(Vector3.Cross(Vector3.up, hi.stairDir)));
                    yield return Wait(0.6f);
                    Log($"Daire kapısı istemi: {gm.interact.Prompt ?? "(yok)"}, açık: {door.Open}");
                    yield return Shot("26b_daire_kapi_kapali");
                    door.Toggle();
                    yield return Wait(0.9f);
                    Log($"Kapı E ile açıldı: {door.Open}");
                    yield return Shot("26c_daire_kapi_acik");
                    av.Teleport(hi.stairStart, Yaw(hi.stairDir));
                    yield return Wait(0.4f);
                    float ys = av.transform.position.y;
                    GameInput.Override = true;
                    GameInput.OverrideThrottle = 1f;
                    yield return Wait(1.6f);
                    GameInput.OverrideThrottle = 0f;
                    GameInput.Override = false;
                    Log($"Merdiven: yürüyerek {av.transform.position.y - ys:0.00} m çıktı (ilk kol 1.5 m)");
                    yield return Shot("26d_merdiven");
                }
                gm.profile.energy = 30f;
                gm.menu.OpenSleep();
                yield return Wait(0.6f);
                yield return Shot("28_uyku");
                CloseOverlay("Uyku");
                av.Teleport(gm.courier.BoxStandPoint, 0);
                gm.courier.TryMount();
            }

            // --- motor hasarı ve tamir
            if (city.mechanics.Count > 0)
            {
                var mc = city.mechanics[0];
                gm.profile.scooterHealth = 6f;
                gm.player.StopEngine();
                PlaceNear(mc, 0.2f); // garajın içindeki lift bölmesi
                yield return Wait(0.5f);
                int ok = 0, tried = 0;
                for (int i = 0; i < 6; i++)
                {
                    gm.player.PressStarter();
                    if (gm.player.Cranking) tried++;
                    yield return Wait(3.1f);
                    if (gm.player.EngineOn) ok++;
                    gm.player.StopEngine();
                }
                Log($"Hasarlı motor (%6): {tried} marş denemesinin {ok}'i tuttu (beklenen ~%65; marş ~2.6 sn sürer)");
                yield return Shot("29_motor_hasar_hud");
                gm.profile.scooterHealth = 0f;
                gm.player.PressStarter();
                yield return Wait(3f);
                Log($"Arızalı motor (%0) çalıştı mı: {gm.player.EngineOn} (çalışmamalı)");
                Log("Tamirci istemi: " + (gm.interact.Prompt ?? "(yok)"));
                gm.profile.money = Mathf.Max(gm.profile.money, 600);
                Call(gm.interact, "Repair");
                Log($"Tamirden sonra motor: %{gm.profile.scooterHealth:0}");
                yield return CamShot("30_tamirci", mc.position + mc.facing * 7f + Vector3.up * 2.4f, mc.position + Vector3.up * 1.5f);
                var side = Vector3.Cross(Vector3.up, mc.facing);
                yield return CamShot("30b_tamirhane_ici", mc.position - mc.facing * 4.5f + side * 3.5f + Vector3.up * 2.8f, mc.position + mc.facing * 2f + Vector3.up * 0.8f, 0.4f, 70f);
                // yakıt bitti: motoru iterek götür (sürücü iner, gidondan tutup yanında yürür)
                {
                    gm.profile.fuel = 0f;
                    gm.player.StopEngine();
                    var a1 = g.Pos(g.Id(2, 4));
                    var b1 = g.Pos(g.Id(3, 4));
                    gm.player.Teleport(RoadGraph.Lane(a1, b1, 0.3f) + Vector3.up * 0.3f, 90f);
                    yield return Wait(0.4f);
                    GameInput.Override = true;
                    GameInput.OverrideThrottle = 1f;
                    yield return Wait(1.6f);
                    var pr = gm.player.GetComponentInChildren<PersonRig>();
                    Log($"İtme: {gm.player.Pushing}, hız {gm.player.SpeedKmh:0} km/h, yanında yürüyen kurye: {(pr != null ? "var" : "YOK")}");
                    var st = gm.player.transform;
                    yield return CamShot("29b_motor_itme", st.position - st.right * 3.8f + st.forward * 2.2f + Vector3.up * 1.6f, st.position + Vector3.up * 0.9f, 0.2f, 50f);
                    GameInput.OverrideThrottle = 0f;
                    GameInput.Override = false;
                    gm.profile.fuel = gm.mods.tankLiters;
                }
                gm.player.StartEngineInstant();
            }

            // --- uyku bastırması
            gm.profile.energy = 4f;
            yield return Wait(2.5f);
            float drowsyMax = 0;
            for (int i = 0; i < 30; i++) { drowsyMax = Mathf.Max(drowsyMax, gm.needs.Drowsy); yield return Wait(0.1f); }
            Log($"Uykusuzluk karartması (en yüksek): {drowsyMax:0.00}");
            yield return Shot("31_uykusuz");
            gm.profile.energy = 80f;
            gm.profile.hunger = 80f;

            // --- akşam: masalar ve kalabalık
            gm.time.SkipTo(19.5f);
            yield return Wait(2.6f);
            if (city.restaurants.Count > 1)
            {
                var r1 = city.restaurants[1];
                yield return CamShot("32_aksam_restoran", r1.position + r1.facing * 8f + Vector3.up * 2.6f + Vector3.Cross(Vector3.up, r1.facing) * 3f, r1.position + Vector3.up * 1f);
            }
            int peds = 0;
            foreach (var p in FindObjectsByType<Pedestrian>(FindObjectsSortMode.None)) if (p.gameObject.activeInHierarchy) peds++;
            Log($"Akşam 19:30 sokaktaki yaya: {peds}, masalarda oturan oranı {TownLife.DinerFraction(19.5f):0.00}");

            // --- gece
            gm.time.SkipTo(21.5f);
            yield return Wait(2.5f);
            Log($"Gece: vardiya {gm.time.CurrentShift}, gölge açık {gm.profile.shadyUnlocked}");
            gm.player.Teleport(RoadGraph.Lane(g.Pos(g.Id(4, 4)), g.Pos(g.Id(4, 5)), 0.3f) + Vector3.up * 0.3f, 0f);
            yield return Wait(1.5f);
            yield return Shot("33_gece_sehir");
            yield return MeasureFps("gece");

            // --- gece işi ve polis
            gm.jobs.TryGenerate();
            var shady = gm.jobs.offers.Find(o => o.IsShady);
            gm.phone.Open(PhoneUI.Screen.Golge);
            yield return Wait(1f);
            yield return Shot("34_telefon_golge");
            gm.phone.Close();
            if (shady != null && gm.jobs.Accept(shady))
            {
                PlaceNear(shady.pickup, 6f);
                yield return Wait(1f);
                gm.jobs.Pickup(shady);
                gm.jobs.PutInBox(shady);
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
                    var p = nearest.transform.position + nearest.transform.forward * 16f + Vector3.up * 0.3f;
                    gm.player.Teleport(p, nearest.transform.eulerAngles.y);
                    for (int i = 0; i < 10; i++)
                    {
                        yield return Wait(0.5f);
                        if (gm.police.Chasing) break;
                    }
                    Log($"Polis yakınında: şüphe {gm.police.Suspicion:0}, kovalamaca {gm.police.Chasing}");
                    yield return Shot("35_polis");
                    GameInput.Override = true;
                    GameInput.OverrideThrottle = 1f;
                    yield return Wait(3f);
                    GameInput.OverrideThrottle = 0f;
                    GameInput.Override = false;
                }
            }
            else Log("HATA: gece işi yok veya kabul edilemedi");

            // --- yakalanma: 500 TL ceza, karakol önünde yaya bırakılma, motor otoparkta
            if (city.policeStation != null)
            {
                gm.police.EndChase(false);
                gm.jobs.ConfiscateShady();
                int mb = gm.profile.money;
                gm.profile.money -= GameManager.BustFine;
                gm.TakeToStation(GameManager.BustFine);
                yield return Wait(1.5f);
                var st = city.policeStation;
                float sd = Vector3.Distance(gm.player.transform.position, st.scooterSpot);
                Log($"Karakol: yaya {gm.OnFoot}, motor otoparkta ({sd:0.0} m), park {gm.player.Parked}, para {mb} -> {gm.profile.money}");
                yield return Shot("38_karakol_serbest");
                yield return CamShot("38b_karakol", st.release + new Vector3(10f, 8f, -24f), st.release + new Vector3(5f, 3f, 6f), 0.5f, 60f);
                gm.courier.avatar.Teleport(gm.courier.BoxStandPoint, gm.player.transform.eulerAngles.y);
                gm.courier.TryMount();
                gm.player.StartEngineInstant();
                gm.profile.money = Mathf.Max(gm.profile.money, 300);
            }

            // --- banka: kredi çek, %20 fazlasıyla öde
            {
                int m0 = gm.profile.money;
                bool took = gm.TakeLoan(500);
                int debt = gm.profile.loanDebt;
                gm.phone.Open(PhoneUI.Screen.Banka);
                yield return Wait(0.8f);
                yield return Shot("40_banka");
                gm.phone.Close();
                int paid = gm.RepayLoan(int.MaxValue);
                Log($"Banka: kredi {took}, para {m0} -> {m0 + (took ? 500 : 0)}, borç {debt} (600 beklenir), ödenen {paid}, kalan borç {gm.profile.loanDebt}");
            }

            // --- haritada işaret
            {
                gm.jobs.ConfiscateShady();
                gm.SetWaypoint(g.Pos(g.Id(7, 6)) + new Vector3(20f, 0, 15f));
                yield return Wait(0.6f);
                Log($"İşaret: GPS {(gm.gps.IsWaypoint && gm.gps.HasRoute ? "işarete rota çizdi" : "ROTA ÇİZMEDİ")}, mesafe {gm.gps.Distance:0} m");
                gm.menu.OpenMap();
                yield return Wait(0.6f);
                yield return Shot("41_harita_isaret");
                gm.mapScreen.Toggle(false);
                gm.ClearWaypoint();
            }

            // --- menüler
            gm.menu.OpenMap();
            yield return Wait(0.8f);
            yield return Shot("36_harita");
            gm.mapScreen.Toggle(false);
            gm.police.EndChase(true);
            gm.jobs.ConfiscateShady();
            gm.menu.OpenHome();
            yield return Wait(0.8f);
            yield return Shot("37_garaj");
            CloseOverlay("Ev");

            Log($"Bitti. Para {gm.profile.money}, seviye {gm.profile.level}, hata sayısı {errors.Count}");
            File.WriteAllText(Path.Combine(outDir, "rapor.txt"), report + "\n---- HATALAR (" + errors.Count + ") ----\n" + string.Join("\n", errors));
            yield return Wait(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>
        /// GPS okunu izleyerek sürer (gerçek bir oyuncu gibi): rota kaç kez yeniden hesaplandı, hedefe ne kadar yaklaşıldı,
        /// rota hesabı ne kadar sürdü.
        /// </summary>
        IEnumerator FollowGps(DeliveryJob job, float seconds)
        {
            int rb0 = gm.gps.Rebuilds;
            float d0 = gm.gps.Distance;
            double maxMs = 0;
            float t = 0;
            GameInput.Override = true;
            int stuck = 0;
            var lastPos = gm.player.transform.position;
            while (t < seconds && gm.gps.Distance > 25f)
            {
                var to = gm.gps.NextPoint - gm.player.transform.position;
                to.y = 0;
                float ang = Vector3.SignedAngle(gm.player.transform.forward, to, Vector3.up);
                GameInput.OverrideSteer = Mathf.Clamp(ang / 25f, -1f, 1f);
                GameInput.OverrideThrottle = Mathf.Abs(ang) > 60f ? 0.35f : 1f;
                GameInput.OverrideBrake = Mathf.Abs(ang) > 75f && gm.player.SpeedKmh > 18f;
                maxMs = Math.Max(maxMs, gm.gps.LastBuildMs);
                t += Time.deltaTime;
                if (Mathf.FloorToInt(t) != Mathf.FloorToInt(t - Time.deltaTime))
                {
                    var p = gm.player.transform.position;
                    if ((p - lastPos).sqrMagnitude < 1f) { stuck++; if (stuck > 3) { gm.player.ResetToRoad(); stuck = 0; } }
                    else stuck = 0;
                    lastPos = p;
                }
                yield return null;
            }
            GameInput.OverrideThrottle = 0;
            GameInput.OverrideSteer = 0;
            GameInput.OverrideBrake = true;
            yield return Wait(1f);
            GameInput.OverrideBrake = false;
            GameInput.Override = false;
            Log($"GPS takibi: {t:0} sn sürdü, kalan mesafe {d0:0} -> {gm.gps.Distance:0} m, yeniden hesap {gm.gps.Rebuilds - rb0}, en uzun hesap {maxMs:0.000} ms");
        }

        IEnumerator MeasureFps(string label)
        {
            int frames = 0;
            float t0 = Time.realtimeSinceStartup;
            float worst = 0;
            double cpuSum = 0, gpuSum = 0;
            int timed = 0;
            var timings = new FrameTiming[1];
            var batches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
            var setPass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
            var tris = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            var shadowCasters = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Shadow Casters Count");
            while (Time.realtimeSinceStartup - t0 < 2.5f)
            {
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                frames++;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].cpuMainThreadFrameTime > 0)
                {
                    cpuSum += timings[0].cpuMainThreadFrameTime;
                    gpuSum += timings[0].gpuFrameTime;
                    timed++;
                }
                yield return null;
            }
            float avg = frames / (Time.realtimeSinceStartup - t0);
            string timing = timed > 0 ? $", CPU {cpuSum / timed:0.0} ms, GPU {gpuSum / timed:0.0} ms" : "";
            string render = batches.Valid && batches.LastValue > 0
                ? $", batch {batches.LastValue}, setpass {setPass.LastValue}, üçgen {tris.LastValue / 1000}k, gölge düşüren {shadowCasters.LastValue}" : "";
            batches.Dispose(); setPass.Dispose(); tris.Dispose(); shadowCasters.Dispose();
            Log($"FPS ({label}): ortalama {avg:0}, en kötü kare {worst * 1000f:0} ms{timing}{render}");
            LogSceneStats(label);
        }

        /// <summary>Renderer'ın kategorisi: kişi / araç / ağaç gibi bilinen bileşenler, yoksa üst nesne yolu (rakamlar #).</summary>
        static string GroupKey(Transform t)
        {
            if (t.GetComponentInParent<PersonRig>() != null) return "Kişiler";
            if (t.GetComponentInParent<RoadVehicle>() != null) return "Araçlar";
            if (t.GetComponentInParent<ScooterController>() != null) return "Oyuncu motoru";
            var parts = new List<string>();
            for (var p = t.parent; p != null; p = p.parent) parts.Insert(0, p.name);
            string path = string.Join("/", parts.GetRange(0, Mathf.Min(3, parts.Count)));
            string name = t.name;
            int us = name.LastIndexOf('_');
            if (us > 0) name = name.Substring(us + 1);
            return System.Text.RegularExpressions.Regex.Replace(path, "[0-9]+", "#") + " > " + System.Text.RegularExpressions.Regex.Replace(name, "[0-9A-F]{6,}", "");
        }

        /// <summary>Sahnede ne kadar çizim yükü var: görünür renderer, gölge düşüren, ışık, kişi ve araç sayısı.</summary>
        void LogSceneStats(string label)
        {
            int renderers = 0, visible = 0, visibleShadow = 0;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                renderers++;
                if (!r.isVisible) continue;
                visible++;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) visibleShadow++;
            }
            int lights = 0, shadowLights = 0;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!l.enabled || !l.gameObject.activeInHierarchy || l.intensity <= 0) continue;
                lights++;
                if (l.shadows != LightShadows.None) shadowLights++;
            }
            // görünür renderer'ları üst nesneye göre grupla: hangi kategori kaç çizim ve üçgen getiriyor
            var groups = new Dictionary<string, (int count, long tris, int shadow)>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.isVisible) continue;
                var mf = r.GetComponent<MeshFilter>();
                long t = mf != null && mf.sharedMesh != null ? mf.sharedMesh.triangles.LongLength / 3 : 0;
                string key = GroupKey(r.transform);
                groups.TryGetValue(key, out var g);
                groups[key] = (g.count + 1, g.tris + t, g.shadow + (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off ? 1 : 0));
            }
            var sorted = new List<KeyValuePair<string, (int count, long tris, int shadow)>>(groups);
            sorted.Sort((a, b) => b.Value.count.CompareTo(a.Value.count));
            var sb = new StringBuilder();
            for (int i = 0; i < sorted.Count && i < 14; i++)
                sb.Append($"\n      {sorted[i].Key,-34} çizim {sorted[i].Value.count,5}  üçgen {sorted[i].Value.tris / 1000,5}k  gölge {sorted[i].Value.shadow,5}");
            Log($"Görünür yük dağılımı ({label}):{sb}");
            int people = FindObjectsByType<PersonRig>(FindObjectsSortMode.None).Length;
            int cars = FindObjectsByType<RoadVehicle>(FindObjectsSortMode.None).Length;
            int behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Length;
            Log($"Sahne ({label}): renderer {renderers} (görünür {visible}, görünür gölge düşüren {visibleShadow}), ışık {lights} (gölgeli {shadowLights}), kişi {people}, araç {cars}, script {behaviours}");
        }
    }
}
