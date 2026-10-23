using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kurye
{
    /// <summary>
    /// Oyunun kurucusu ve merkezi durumu. Sahnedeki tek nesne budur; şehir, oyuncu, sistemler ve
    /// arayüz Awake'te koddan kurulur. Para/XP/itibar değişiklikleri buradan geçer.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }
        public const int CitySeed = 2026;
        public const int CityBlocks = 9;

        /// <summary>Yeni oyun / otomatik testte ana menüyü atla.</summary>
        public static bool SkipMenuOnce;
        public static bool AutoTest;

        public PlayerProfile profile;
        public Modifiers mods;
        public CityData city;

        public DayNightCycle time;
        public ScooterController player;
        public CameraRig camRig;
        public JobManager jobs;
        public PoliceManager police;
        public InteractionSystem interact;
        public GpsRoute gps;
        public TrafficManager traffic;
        public PedestrianManager pedestrians;
        public CourierController courier;
        public TrafficSignals signals;
        public TownLife life;
        public NeedsSystem needs;
        public MarketSystem market;

        /// <summary>Şu an kontrol edilen: motordaysa motor, yürüyorsa kurye.</summary>
        public Transform PlayerTransform => courier != null && courier.OnFoot ? courier.avatar.transform : player.transform;
        public Vector3 PlayerPos => PlayerTransform.position;
        public float PlayerSpeedKmh => courier != null ? courier.ActiveSpeedKmh : player.SpeedKmh;
        public bool OnFoot => courier != null && courier.OnFoot;

        public HUD hud;
        public PhoneUI phone;
        public MenuUI menu;
        public MinimapUI minimap;
        public MapScreen mapScreen;

        public bool Started { get; private set; }
        public bool UIBlocking => (menu != null && (menu.IsModalOpen || menu.MainMenuOpen)) || (phone != null && phone.IsOpen);

        bool isNewGame;

        void Awake()
        {
            if (I != null && I != this)
            {
                Destroy(gameObject);
                return;
            }
            I = this;
            GameEvents.Reset();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Application.targetFrameRate = 144;
            // performans ölçümü: kare sınırını kaldır (-kuryeUncapped)
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kuryeUncapped") >= 0)
            {
                Application.targetFrameRate = -1;
                QualitySettings.vSyncCount = 0;
            }

            if (AutoPilot.Requested) AutoTest = true;
            var saved = AutoTest ? null : SaveSystem.Load();
            isNewGame = saved == null;
            profile = saved ?? new PlayerProfile();
            RecalcMods();
            if (isNewGame) profile.fuel = mods.tankLiters;

            CleanScene();
            BuildWorld();
            GameSettings.Load();
            GameSettings.Apply();
            BuildUI();
            InitSystems();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        /// <summary>Sahnede varsayılan kamera/ışık varsa kaldır; hepsini biz kuruyoruz.</summary>
        void CleanScene()
        {
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) Destroy(c.gameObject);
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) Destroy(l.gameObject);
        }

        void BuildWorld()
        {
            var world = new GameObject("Dunya").transform;
            city = new CityGenerator(CityBlocks, CityBlocks, CitySeed).Generate(world);
            MapTexture.Build(city);

            time = gameObject.AddComponent<DayNightCycle>();
            time.Init(city, profile);
            CreatePostFx();

            Vector3 spawn;
            float yaw;
            if (profile.hasPosition)
            {
                spawn = profile.position + Vector3.up * 0.3f;
                yaw = profile.yaw;
            }
            else HomeSpawn(out spawn, out yaw);
            spawn.y = Mathf.Max(spawn.y, CityTerrain.Height(spawn) + 0.3f);
            player = ScooterController.Create(world, spawn, yaw);
            camRig = CameraRig.Create(player);

            var lights = new GameObject("SokakIsiklari").AddComponent<StreetLights>();
            lights.Init(city, time, camRig.transform);

            signals = new GameObject("TrafikIsiklari").AddComponent<TrafficSignals>();
            signals.Init(city);
            traffic = new GameObject("Trafik").AddComponent<TrafficManager>();
            traffic.Init(city, new System.Random(7));
            pedestrians = new GameObject("Yayalar").AddComponent<PedestrianManager>();
            pedestrians.Init(city, new System.Random(11));
            SpawnRestaurantStaff();
        }

        /// <summary>Kayıtlı konum yeni şehirde bir binanın içine denk geldiyse motoru en yakın yola al.</summary>
        void EnsureFreeSpawn()
        {
            Physics.SyncTransforms();
            var p = player.transform.position;
            int mask = 1 << Layers.Default | 1 << Layers.Vehicle;
            if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.4f, 0.35f, mask, QueryTriggerInteraction.Ignore))
                player.ResetToRoad();
        }

        /// <summary>Evin önündeki şeritte, caddeye paralel başlangıç noktası.</summary>
        public void HomeSpawn(out Vector3 pos, out float yaw)
        {
            var h = city.home;
            // kapı noktası bina hattından 1.6 m önde; yakın şerit yol ortasından LaneOffset kadar beride
            pos = h.position + h.facing * (CityGenerator.Walk + CityGenerator.RoadWidth / 2f - RoadGraph.LaneOffset - 1.6f) + Vector3.up * 0.3f;
            // sağdan akış: yakın şeritte, bina sağımızda kalacak yöne bak
            var along = Quaternion.Euler(0, 90, 0) * h.facing;
            yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
        }

        void CreatePostFx()
        {
            var go = new GameObject("PostFx");
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = prof.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.68f);
            var tone = prof.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var color = prof.Add<ColorAdjustments>(true);
            color.saturation.Override(12f);
            color.contrast.Override(8f);
            var vig = prof.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);
            vol.profile = prof;
        }

        void SpawnRestaurantStaff()
        {
            var root = new GameObject("Esnaf").transform;
            var r = new System.Random(5);
            foreach (var rest in city.restaurants)
            {
                var pos = rest.position - rest.facing * 1.3f;
                float yaw = Mathf.Atan2(rest.facing.x, rest.facing.z) * Mathf.Rad2Deg;
                var rig = Builders.Person(root, pos, yaw, r, rest.brand, r.Next(2) == 0, Color.white);
                rig.gameObject.AddComponent<IdleNpc>().rig = rig;
            }
            // karakol önündeki polisler
            foreach (var o in city.stationOfficers)
            {
                var rig = Builders.Person(root, o.position, o.yaw, r, Mats.Hex("1d3f8f"), true, Mats.Hex("15264f"));
                rig.gameObject.AddComponent<IdleNpc>().rig = rig;
            }
            // tamirhane ustaları (tamir sırasında çalışır)
            foreach (var gi in city.garages)
            {
                var rig = Builders.Person(root, gi.mechanicPos, gi.mechanicYaw, r, Mats.Hex("2f4f6f"), true, Mats.Hex("e67e22"));
                rig.gameObject.AddComponent<GarageMechanic>().rig = rig;
            }
            // plajda havlu üstünde güneşlenenler
            foreach (var s in city.sunbathers)
            {
                var rig = Builders.Person(root, s.position, s.yaw, r);
                // sırtüstü yatar: gövdenin sırtı kökün ~0.13 m altında kalır
                rig.transform.rotation = Quaternion.Euler(0, s.yaw, 0) * Quaternion.Euler(-90f, 0, 0);
                rig.transform.position = s.position + Vector3.up * 0.04f;
            }
        }

        void BuildUI()
        {
            UIKit.EnsureEventSystem();
            var hudCanvas = UIKit.Canvas("HUD", 0);
            hud = gameObject.AddComponent<HUD>();
            hud.Build(this, hudCanvas);
            minimap = gameObject.AddComponent<MinimapUI>();
            minimap.Build(this, hudCanvas.transform);

            var phoneCanvas = UIKit.Canvas("TelefonEkrani", 5);
            phone = gameObject.AddComponent<PhoneUI>();
            phone.Build(this, phoneCanvas);

            var menuCanvas = UIKit.Canvas("Menuler", 10);
            mapScreen = gameObject.AddComponent<MapScreen>();
            mapScreen.Build(this, menuCanvas.transform);
            menu = gameObject.AddComponent<MenuUI>();
            menu.Build(this, menuCanvas, mapScreen);
        }

        void InitSystems()
        {
            jobs = new GameObject("Isler").AddComponent<JobManager>();
            jobs.Init(this);
            interact = gameObject.AddComponent<InteractionSystem>();
            interact.Init(this);
            gps = gameObject.AddComponent<GpsRoute>();
            gps.Init(this);
            police = new GameObject("Polis").AddComponent<PoliceManager>();
            police.Init(this, new System.Random(13));
            courier = gameObject.AddComponent<CourierController>();
            courier.Init(this);
            pedestrians.OnShift(time.CurrentShift);
            life = new GameObject("SehirHayati").AddComponent<TownLife>();
            life.Init(this);
            needs = gameObject.AddComponent<NeedsSystem>();
            needs.Init(this);
            market = gameObject.AddComponent<MarketSystem>();
            market.Init(this);
            GameEvents.ShiftChanged += OnShift;
        }

        void Start()
        {
            EnsureFreeSpawn();
            if (SkipMenuOnce || AutoTest)
            {
                SkipMenuOnce = false;
                BeginPlay();
                if (AutoTest) gameObject.AddComponent<AutoPilot>();
            }
            else
            {
                time.paused = true;
                menu.ShowMainMenu(SaveSystem.HasSave, BeginPlay);
            }
        }

        void BeginPlay()
        {
            Started = true;
            time.paused = false;
            if (isNewGame)
            {
                PushMessage("Paketçi Destek", "Hoş geldin! Q ile marşa bas, TAB ile telefondan sipariş kabul et. Restoranda F ile motordan in, paketi al, motorun sepetine koy (E) ve müşteriye götür.", false);
                PushMessage("Ev Sahibi Nuri Bey", $"Evladım kirayı unutma, her sabah {DayNightCycle.Rent} TL. Gecikirse konuşuruz...", false);
                GameEvents.RaiseBanner("GÜNDÜZ VARDİYASI", Mats.Hex("ffd25a"));
            }
            else GameEvents.RaiseBanner(time.CurrentShift == Shift.Night ? "GECE VARDİYASI" : "GÜNDÜZ VARDİYASI",
                time.CurrentShift == Shift.Night ? Mats.Hex("b48cff") : Mats.Hex("ffd25a"));
        }

        void Update()
        {
            player.SetHeadlight(time.NightLevel);
            // işarete varınca kaldır
            if (Waypoint != null)
            {
                var d = PlayerPos - Waypoint.position;
                d.y = 0;
                if (d.sqrMagnitude < 12f * 12f)
                {
                    ClearWaypoint();
                    GameEvents.RaiseNotice("İşaretlediğin yere vardın.", NoticeType.Good);
                }
            }
        }

        void OnShift(Shift s)
        {
            if (s == Shift.Night)
            {
                GameEvents.RaiseBanner("GECE VARDİYASI", Mats.Hex("b48cff"));
                if (!profile.shadyUnlocked)
                {
                    profile.shadyUnlocked = true;
                    PushMessage("Bilinmeyen Numara",
                        "Seni izliyoruz kurye. Gündüz kazandığın para o kirayı zor çıkarır. Telefonuna GÖLGE'yi yükledik. Gece açılır. Soru sorma, polise görünme.", true);
                }
                else PushMessage("Gölge", "Bağlantı açık. Yeni işler var.", true);
            }
            else
            {
                GameEvents.RaiseBanner("GÜNDÜZ VARDİYASI", Mats.Hex("ffd25a"));
                PushMessage("Paketçi", "Günaydın! Siparişler açıldı.", false);
                if (profile.loanDebt > 0)
                    PushMessage("Kent Bankası", $"Kredi borcun {profile.loanDebt} TL. Telefon > Banka'dan ödeyebilirsin.", false);
            }
        }

        // ------------------------------------------------------------------ ekonomi

        public void RecalcMods()
        {
            mods = Modifiers.From(profile);
            if (profile.fuel > mods.tankLiters) profile.fuel = mods.tankLiters;
            GameEvents.RaiseStatsChanged();
        }

        public void AddMoney(int amount, bool shady)
        {
            profile.money += amount;
            profile.earnedToday += amount;
            if (shady) profile.earnedShady += amount;
            else profile.earnedFood += amount;
            GameEvents.RaiseStatsChanged();
        }

        public bool SpendMoney(int amount)
        {
            if (profile.money < amount) return false;
            profile.money -= amount;
            GameEvents.RaiseStatsChanged();
            return true;
        }

        // ------------------------------------------------------------------ banka

        /// <summary>Kredi çek: para hemen hesaba geçer, borca %20 fazlasıyla yazılır.</summary>
        public bool TakeLoan(int amount)
        {
            if (amount <= 0 || amount > profile.LoanAvailable)
            {
                GameEvents.RaiseNotice($"Kredi limitin yetmiyor (kalan {UIKit.Money(profile.LoanAvailable)}).", NoticeType.Bad);
                return false;
            }
            int owed = Mathf.RoundToInt(amount * (1f + PlayerProfile.LoanInterest));
            profile.money += amount;
            profile.loanDebt += owed;
            AudioSynth.PlayUI(AudioSynth.Cash(), 0.3f);
            GameEvents.RaiseNotice($"Kredi çekildi: +{amount} TL. Geri ödeme {owed} TL.", NoticeType.Good);
            GameEvents.RaiseStatsChanged();
            return true;
        }

        /// <summary>Borç öde (en fazla eldeki para ve kalan borç kadar). Ödenen tutarı döndürür.</summary>
        public int RepayLoan(int amount)
        {
            int pay = Mathf.Min(amount, Mathf.Min(profile.loanDebt, profile.money));
            if (pay <= 0)
            {
                GameEvents.RaiseNotice(profile.loanDebt <= 0 ? "Bankaya borcun yok." : "Ödeme için paran yok.", NoticeType.Info);
                return 0;
            }
            profile.money -= pay;
            profile.loanDebt -= pay;
            AudioSynth.PlayUI(AudioSynth.Cash(), 0.3f);
            GameEvents.RaiseNotice(profile.loanDebt > 0 ? $"Borç ödendi: -{pay} TL. Kalan {profile.loanDebt} TL." : "Kredi borcun bitti!", NoticeType.Good);
            GameEvents.RaiseStatsChanged();
            return pay;
        }

        // ------------------------------------------------------------------ harita işareti

        /// <summary>Oyuncunun haritada koyduğu işaret (iş yokken GPS buraya rota çizer).</summary>
        public ServicePoint Waypoint { get; private set; }
        WorldMarker waypointMarker;

        public void SetWaypoint(Vector3 world)
        {
            world.y = CityTerrain.Height(world) + 0.1f;
            Waypoint = new ServicePoint { kind = PointKind.DropSpot, name = "İşaret", position = world, facing = Vector3.forward, street = "Haritadaki işaret" };
            if (waypointMarker != null) Destroy(waypointMarker.gameObject);
            waypointMarker = WorldMarker.Create(transform, world, Mats.Hex("ffd43b"), "İŞARET");
            AudioSynth.PlayUI(AudioSynth.Ding(), 0.2f, 0.5f);
        }

        public void ClearWaypoint()
        {
            Waypoint = null;
            if (waypointMarker != null) Destroy(waypointMarker.gameObject);
            waypointMarker = null;
        }

        public void ChargeRent(int rent)
        {
            profile.money -= rent;
            GameEvents.RaiseNotice($"Kira ödendi: -{rent} TL", NoticeType.Bad);
            if (profile.money < 0)
                PushMessage("Ev Sahibi Nuri Bey", $"Hesabın ekside evladım ({UIKit.Money(profile.money)}). Bu böyle gitmez, bir an önce toparla!", false);
            GameEvents.RaiseStatsChanged();
        }

        public void AddXp(int amount)
        {
            profile.xp += amount;
            while (profile.xp >= PlayerProfile.XpToNext(profile.level))
            {
                profile.xp -= PlayerProfile.XpToNext(profile.level);
                profile.level++;
                profile.skillPoints++;
                GameEvents.RaiseBanner($"SEVİYE {profile.level}!", Mats.Hex("3fa9ff"));
                GameEvents.RaiseNotice("Yeni beceri puanı! Telefon > Beceriler", NoticeType.Good);
            }
            GameEvents.RaiseStatsChanged();
        }

        public void AddRep(float d)
        {
            profile.reputation = Mathf.Clamp(profile.reputation + d, 0, 100);
            GameEvents.RaiseStatsChanged();
        }

        public void AddTrust(float d)
        {
            profile.shadowTrust = Mathf.Clamp(profile.shadowTrust + d, 0, 100);
            GameEvents.RaiseStatsChanged();
        }

        public void PushMessage(string from, string text, bool shady)
        {
            var m = new PhoneMessage { from = from, text = text, shady = shady, time = DayNightCycle.Clock(profile.hour) };
            profile.messages.Add(m);
            if (profile.messages.Count > 30) profile.messages.RemoveAt(0);
            GameEvents.RaiseMessage(m);
            GameEvents.RaiseNotice($"Yeni mesaj: {from}", shady ? NoticeType.Police : NoticeType.Info);
            AudioSynth.PlayUI(AudioSynth.Ding(), 0.3f, 1.5f);
        }

        // ------------------------------------------------------------------ polis

        /// <summary>Gece yakalanma cezası (para yetmezse hesap ekside kalır; bankadan kredi çekilebilir).</summary>
        public const int BustFine = 500;

        public void Busted()
        {
            int fine = Mathf.Max(BustFine, Mathf.RoundToInt(profile.money * 0.2f));
            int bribe = Mathf.RoundToInt(fine * 0.7f);
            player.Stop();
            bool canBribe = mods.canBribe && profile.money >= bribe;
            menu.ShowBusted(fine, bribe, canBribe, useBribe =>
            {
                if (useBribe)
                {
                    profile.money -= bribe;
                    GameEvents.RaiseNotice($"Rüşvet verdin (-{bribe} TL). Paket hâlâ sende.", NoticeType.Police);
                }
                else
                {
                    profile.money -= fine;
                    jobs.ConfiscateShady();
                    AddRep(-5);
                    AddTrust(-10);
                    profile.busts++;
                    TakeToStation(fine);
                }
                police.ClearHeat();
                GameEvents.RaiseStatsChanged();
            });
        }

        /// <summary>
        /// Karakola götürülme: ifade için 2 saat geçer; motor karakol otoparkına park edilir (kontak kapalı),
        /// kurye karakolun kapısının önünde yaya olarak serbest bırakılır.
        /// </summary>
        public void TakeToStation(int fine)
        {
            var st = city.policeStation;
            if (st == null)
            {
                GameEvents.RaiseNotice($"Ceza ödendi: -{fine} TL. Pakete el konuldu.", NoticeType.Bad);
                return;
            }
            police.EndChase(false);
            player.Teleport(st.scooterSpot, st.scooterYaw);
            player.StopEngine();
            courier.PlaceOnFoot(st.release, st.releaseYaw);
            time.SkipTo((profile.hour + 2f) % 24f);
            hud?.Fade(2.5f);
            GameEvents.RaiseBanner("KARAKOL", Mats.Hex("4f8fff"));
            PushMessage("Çınarlı Karakolu", $"İfaden alındı, {fine} TL para cezası kesildi ve pakete el konuldu. Motorun karakol otoparkında (sarı MOTOR yeri). Bir daha görmeyelim.", false);
            if (profile.money < 0)
                PushMessage("Kent Bankası", $"Hesabın ekside ({UIKit.Money(profile.money)}). Telefondaki Banka uygulamasından kredi çekebilirsin.", false);
        }

        // ------------------------------------------------------------------ bayılma

        /// <summary>
        /// Açlık veya uykusuzluktan bayılma: elindeki işler iptal, eve götürülürsün, 5 saat geçer,
        /// hastane masrafı kesilir; tokluk ve enerji biraz toparlanır.
        /// </summary>
        public void Faint(string reason)
        {
            const int bill = 120;
            profile.faints++;
            foreach (var j in jobs.active.ToArray()) jobs.Fail(j, "Bayıldığın için iş iptal oldu.");
            if (OnFoot) courier.ForceMount();
            police.EndChase(false);
            police.ClearHeat();
            HomeSpawn(out var pos, out var yaw);
            player.Teleport(pos, yaw);
            player.StopEngine();
            time.SkipTo((profile.hour + 5f) % 24f);
            needs.Slept(2f);
            profile.money -= bill;
            profile.hunger = Mathf.Max(profile.hunger, 45f);
            profile.energy = Mathf.Max(profile.energy, 55f);
            hud?.Fade(2.5f);
            GameEvents.RaiseBanner("BAYILDIN", Mats.Hex("ff4d4d"));
            PushMessage("Acil Servis", $"{reason} Ambulansla getirildin, eve bırakıldın. Hastane masrafı {bill} TL. Düzenli ye ve uyu!", false);
            GameEvents.RaiseStatsChanged();
            SaveGame(false);
        }

        // ------------------------------------------------------------------ kayıt

        public void SaveGame(bool notify = true)
        {
            profile.position = player.transform.position;
            profile.yaw = player.transform.eulerAngles.y;
            profile.hasPosition = true;
            SaveSystem.Save(profile);
            if (notify) GameEvents.RaiseNotice("Oyun kaydedildi.", NoticeType.Info);
        }

        public void NewGame()
        {
            SaveSystem.Delete();
            SkipMenuOnce = true;
            Reload();
        }

        public void ReloadToMenu() => Reload();

        static void Reload()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().buildIndex : 0);
        }

        void OnApplicationQuit()
        {
            if (Started && !AutoTest) SaveGame(false);
        }
    }

    /// <summary>Yerinde duran NPC'lerin hafif nefes animasyonu.</summary>
    public class IdleNpc : MonoBehaviour
    {
        public PersonRig rig;
        void Update()
        {
            if (rig != null) rig.Idle(Time.deltaTime);
        }
    }

    /// <summary>Sahnede GameManager yoksa "Main" sahnesinde otomatik oluşturur (boş sahnede Play'e basınca da çalışsın).</summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<GameManager>() != null) return;
            if (SceneManager.GetActiveScene().name != "Main") return;
            new GameObject("KuryeOyunu").AddComponent<GameManager>();
        }
    }
}
