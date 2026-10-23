using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Yakındaki etkileşimi bulur, "(E) ..." istemini ve (F)/(Q) ipucunu gösterir, E'ye basılınca çalıştırır.
    /// Paket alma/verme ve sepet işleri sadece yayayken yapılır; motordayken "motordan in" ipucu çıkar.
    /// </summary>
    public class InteractionSystem : MonoBehaviour
    {
        public const float FuelPrice = 46f; // TL / litre

        public string Prompt { get; private set; }
        public string Hint { get; private set; }
        public bool PromptBlocked { get; private set; }
        Action pending;
        GameManager gm;
        HomeDoor homeDoor;

        public void Init(GameManager g) => gm = g;

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0;
            return Vector3.Distance(a, b);
        }

        void Set(string prompt, Action action)
        {
            Prompt = prompt;
            pending = action;
            PromptBlocked = action == null;
        }

        void Update()
        {
            Prompt = Hint = null;
            pending = null;
            PromptBlocked = false;
            if (gm == null || !gm.Started || gm.menu.IsModalOpen || gm.menu.MainMenuOpen || Time.timeScale == 0) return;
            if (gm.OnFoot) OnFoot();
            else Riding();
            if (pending != null && GameInput.InteractPressed) pending();
        }

        void OnFoot()
        {
            var p = gm.PlayerPos;
            var hands = gm.jobs.HandsJob;
            float best = 3.6f;

            foreach (var job in gm.jobs.active)
            {
                var j = job;
                if (job.stage == JobStage.ToPickup)
                {
                    float d = Flat(p, job.pickup.position);
                    if (d >= best) continue;
                    best = d;
                    if (hands != null) Set("Elin dolu: önce paketi sepete koy", null);
                    else Set(job.IsShady ? $"(E) Paketi al  —  {job.pickup.name}" : $"(E) Siparişi al  —  {job.pickup.name}", () => gm.jobs.Pickup(j));
                }
                else if (job.stage == JobStage.ToDropoff)
                {
                    float d = Flat(p, job.dropoff.position);
                    if (d >= best) continue;
                    best = d;
                    if (job.carry == Carry.Hands)
                        Set(job.IsShady ? $"(E) Paketi bırak  —  {job.client}" : $"(E) Teslim et  —  {job.client}", () => gm.jobs.Deliver(j));
                    else if (hands == null) Set("Paket sepette: motora dön, sepeti aç ve paketi al", null);
                }
            }

            // motorun arkasındaki sepet
            float db = Flat(p, gm.courier.BoxStandPoint);
            if (db < Mathf.Min(best, 1.7f))
            {
                best = db;
                var boxJob = gm.jobs.NearestBoxJob;
                if (!gm.courier.BoxOpen) Set("(E) Sepeti aç", () => gm.courier.SetBoxOpen(true));
                else if (hands != null) Set("(E) Paketi sepete koy", () => gm.jobs.PutInBox(hands));
                else if (boxJob != null) Set($"(E) Paketi sepetten al  —  {boxJob.client}", () => gm.jobs.TakeFromBox(boxJob));
                else Set("(E) Sepeti kapat", () => gm.courier.SetBoxOpen(false));
            }

            HomePrompts(p, ref best);
            MarketPrompts(p, ref best);
            MechanicPrompt(p, ref best, 3.5f);
            GasPrompt(p, ref best);

            if (Flat(p, gm.player.transform.position) < 2.8f)
                Hint = hands != null ? "Paket elindeyken motora binemezsin" : "(F) Motora bin";
        }

        void Riding()
        {
            var p = gm.PlayerPos;
            float best = 8f;
            GasPrompt(p, ref best);
            MechanicPrompt(p, ref best, 9f);
            var home = gm.city.homeInfo;
            if (home != null && Flat(p, home.garageDoor) < Mathf.Min(best, 7f))
            {
                best = Flat(p, home.garageDoor);
                Set("(E) Garaj: motor yükseltmeleri", () => gm.menu.OpenHome());
            }
            if (pending != null && gm.player.SpeedKmh > 15f) Set("Yavaşla...", null);

            bool nearStop = gm.city.home != null && Flat(p, gm.city.home.position) < 12f;
            foreach (var job in gm.jobs.active)
                if (Flat(p, job.Target.position) < 14f) nearStop = true;
            foreach (var m in gm.city.markets)
                if (Flat(p, m.door) < 10f) nearStop = true;

            var s = gm.player;
            if (s.Pushing) Hint = s.Broken ? "Motor arızalı: tamirciye it (W)  ·  (F) Motordan in" : "Yakıt yok: benzinliğe it (W)  ·  (F) Motordan in";
            else if (!s.EngineOn) Hint = s.Cranking ? "Marş basılıyor..." : "(Q) Marşa bas  ·  (F) Motordan in";
            else if (nearStop) Hint = s.SpeedKmh > 6f ? "Dur ve (F) ile motordan in" : "(F) Motordan in";
        }

        /// <summary>Ev: yatak, buzdolabı, bilgisayar ve garaj kapısı.</summary>
        void HomePrompts(Vector3 p, ref float best)
        {
            var h = gm.city.homeInfo;
            if (h == null) return;
            void Spot(Vector3 at, float r, string text, Action a, ref float b)
            {
                float d = Flat(p, at);
                if (d >= Mathf.Min(b, r) || Mathf.Abs(p.y - at.y) > 1.5f) return;
                b = d;
                Set(text, a);
            }
            // daire kapısı (2. kat sahanlığı): iki taraftan da açılıp kapanır
            if (h.flatDoorHinge != null)
            {
                if (homeDoor == null) homeDoor = h.flatDoorHinge.GetComponent<HomeDoor>();
                if (homeDoor != null)
                    Spot(h.flatDoor, 1.9f, homeDoor.Open ? "(E) Kapıyı kapat" : "(E) Kapıyı aç", homeDoor.Toggle, ref best);
            }
            Spot(h.bed, 1.6f, "(E) Yatağa yat: uyu", () => gm.menu.OpenSleep(), ref best);
            Spot(h.fridge, 1.5f, "(E) Buzdolabı: çantandan bir şey ye", () => gm.menu.OpenInventory("Buzdolabı"), ref best);
            Spot(h.laptop, 1.4f, "(E) Bilgisayar: motor yükseltmeleri ve kayıt", () => gm.menu.OpenHome(), ref best);
            Spot(h.garageDoor, 2.5f, "(E) Garaj: motor yükseltmeleri", () => gm.menu.OpenHome(), ref best);
        }

        /// <summary>Market rafları ve kasa; vitrinli dükkânlarda kapıdan alışveriş.</summary>
        void MarketPrompts(Vector3 p, ref float best)
        {
            var inside = gm.market.Inside;
            if (inside != null)
            {
                foreach (var sh in inside.shelves)
                {
                    float d = Flat(p, sh.position);
                    if (d >= Mathf.Min(best, 1.6f)) continue;
                    best = d;
                    var cat = sh.category;
                    Set($"(E) Raf: {cat}", () => gm.menu.OpenShelf(cat));
                }
                float dc = Flat(p, inside.cashierSpot);
                if (dc < Mathf.Min(best, 1.6f))
                {
                    best = dc;
                    if (gm.market.basket.Count > 0) Set($"(E) Kasada öde  —  {gm.market.basket.Count} ürün, {gm.market.BasketTotal} TL", () => gm.menu.OpenCheckout());
                    else Set("Kasa: önce raflardan ürün seç", null);
                }
                return;
            }
            foreach (var m in gm.city.markets)
            {
                if (m.walkIn) continue;
                float d = Flat(p, m.door);
                if (d >= Mathf.Min(best, 2.2f)) continue;
                best = d;
                var mk = m;
                Set($"(E) Alışveriş  —  {mk.name}", () => gm.menu.OpenCounterShop(mk));
            }
        }

        static bool InRect(Rect r, Vector3 p) => p.x > r.xMin && p.x < r.xMax && p.z > r.yMin && p.z < r.yMax;

        /// <summary>
        /// Tamirhane: motor garajın içindeyken (sürerek ya da iterek getirilir) ustaya tamir ettirilir.
        /// Kapının önünde "içeri gir" ipucu çıkar.
        /// </summary>
        void MechanicPrompt(Vector3 p, ref float best, float radius)
        {
            var city = gm.city;
            for (int i = 0; i < city.mechanics.Count; i++)
            {
                var m = city.mechanics[i];
                var gi = i < city.garages.Count ? city.garages[i] : null;
                bool playerInside = gi != null && InRect(gi.interior, p);
                float d = Flat(p, m.position);
                if (!playerInside && d >= Mathf.Min(best, radius)) continue;
                best = Mathf.Min(best, d);
                var bike = gm.player.transform.position;
                bool bikeInside = gi != null ? InRect(gi.interior, bike) : Flat(bike, m.position) < 12f;
                float health = gm.player.Health;
                if (!bikeInside) { Set(gm.OnFoot ? "Tamirhane: motorunu garajın içine getir" : "Tamirhane: garajın içine sür", null); continue; }
                if (health >= 99.5f) { Set("Usta: motorun sapasağlam, bir şeyi yok", null); continue; }
                if (!gm.OnFoot && gm.player.SpeedKmh > 3f) { Set("Usta: motoru bölmede durdur", null); continue; }
                int cost = RepairCost(health);
                Set($"(E) Ustaya tamir ettir  —  {cost} TL (motor %{Mathf.FloorToInt(health)})", Repair);
            }
        }

        public const float RepairPerPoint = 4f;
        static int RepairCost(float health) => Mathf.CeilToInt((100f - health) * RepairPerPoint);

        void Repair()
        {
            var pr = gm.profile;
            int cost = RepairCost(pr.scooterHealth);
            if (pr.money >= cost)
            {
                gm.SpendMoney(cost);
                pr.scooterHealth = 100f;
                GameEvents.RaiseNotice($"Motor tamir edildi: %100 (-{cost} TL)", NoticeType.Good);
            }
            else if (pr.money > 0)
            {
                int spent = pr.money;
                gm.SpendMoney(spent);
                pr.scooterHealth = Mathf.Min(100f, pr.scooterHealth + spent / RepairPerPoint);
                GameEvents.RaiseNotice($"Paran kadar tamir: %{Mathf.FloorToInt(pr.scooterHealth)} (-{spent} TL)", NoticeType.Info);
            }
            else
            {
                GameEvents.RaiseNotice("Tamir için paran yok!", NoticeType.Bad);
                return;
            }
            AudioSynth.PlayUI(AudioSynth.Cash(), 0.3f);
            // en yakın usta bir süre motorla uğraşır
            GarageMechanic nearest = null;
            float nd = float.MaxValue;
            foreach (var gmk in GarageMechanic.All)
            {
                float d = Flat(gmk.transform.position, gm.player.transform.position);
                if (d < nd) { nd = d; nearest = gmk; }
            }
            if (nearest != null && nd < 15f) nearest.Work(4f);
            GameEvents.RaiseStatsChanged();
        }

        void GasPrompt(Vector3 p, ref float best)
        {
            if (gm.city.gasStation == null) return;
            float d = Flat(p, gm.city.gasStation.position);
            if (d >= Mathf.Min(best, 8f)) return;
            best = d;
            float missing = gm.mods.tankLiters - gm.profile.fuel;
            int cost = Mathf.CeilToInt(missing * FuelPrice);
            if (missing > 0.05f) Set($"(E) Depoyu doldur  —  {cost} TL", Refuel);
            else Set("Depo dolu", null);
        }

        void Refuel()
        {
            float missing = gm.mods.tankLiters - gm.profile.fuel;
            int cost = Mathf.CeilToInt(missing * FuelPrice);
            if (gm.profile.money >= cost)
            {
                gm.SpendMoney(cost);
                gm.profile.fuel = gm.mods.tankLiters;
                GameEvents.RaiseNotice($"Depo dolduruldu. -{cost} TL", NoticeType.Info);
            }
            else if (gm.profile.money > 0)
            {
                float liters = gm.profile.money / FuelPrice;
                int spent = gm.profile.money;
                gm.SpendMoney(spent);
                gm.profile.fuel += liters;
                GameEvents.RaiseNotice($"Paran yettiği kadar aldın: {liters:0.0} L (-{spent} TL)", NoticeType.Bad);
            }
            else
            {
                GameEvents.RaiseNotice("Yakıt alacak paran yok!", NoticeType.Bad);
                return; // satın alma olmadı: kasa sesi çalmasın
            }
            AudioSynth.PlayUI(AudioSynth.Cash(), 0.3f);
            gm.life?.PlayRefuel(gm.player.transform.position);
        }
    }

    /// <summary>Tamirhane ustası: boştayken bekler, tamir sırasında çalışır.</summary>
    public class GarageMechanic : MonoBehaviour
    {
        public static readonly List<GarageMechanic> All = new List<GarageMechanic>();
        public PersonRig rig;
        float busy;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Work(float seconds) => busy = seconds;

        void Update()
        {
            if (rig == null) return;
            float dt = Time.deltaTime;
            if (busy > 0f)
            {
                busy -= dt;
                rig.Work(dt);
            }
            else rig.Idle(dt);
        }
    }

    /// <summary>Hedefe cadde ağı üzerinden rota: haritalarda çizilir, HUD oku bir sonraki dönüşü gösterir.</summary>
    public class GpsRoute : MonoBehaviour
    {
        public Vector3 NextPoint { get; private set; }
        public float Distance { get; private set; }
        public ServicePoint Target { get; private set; }
        public bool HasRoute => Target != null;
        public bool IsShady { get; private set; }
        /// <summary>Rota bir iş yerine değil, haritadaki işarete gidiyor.</summary>
        public bool IsWaypoint { get; private set; }
        public IReadOnlyList<Vector3> Points => pts;

        // Rota her karede sıfırdan çizilmez: oyuncu ilerledikçe geçilen noktalar düşer, kalan mesafe tam ölçülür.
        // Yeniden hesap sadece hedef değişince, rotadan çıkınca veya belirgin şekilde daha kısa bir rota çıkınca yapılır
        // (eşik/histerezis): böylece rota iki eşit yol arasında gidip gelmez.
        const float OffRouteRiding = 12f, OffRouteOnFoot = 16f;
        const float RecheckInterval = 1.5f, SwitchGain = 30f;

        GameManager gm;
        float recheckTimer, rerouteCooldown;
        ServicePoint lastTarget;
        readonly List<Vector3> route = new List<Vector3>();   // yol noktaları (oyuncu hariç), sonuncusu hedef
        readonly List<Vector3> pts = new List<Vector3>();     // çizim için: oyuncu + route
        readonly List<Vector3> candidate = new List<Vector3>();
        readonly List<int> nodes = new List<int>();

        /// <summary>Son rota hesabının süresi (ms) ve toplam hesap sayısı — test/ölçüm için.</summary>
        public double LastBuildMs { get; private set; }
        public int Rebuilds { get; private set; }

        public void Init(GameManager g) => gm = g;

        void Update()
        {
            if (gm == null) return;
            var job = gm.jobs.Focus;
            // iş yoksa haritada koyulan işarete rota
            Target = job?.Target ?? gm.Waypoint;
            if (Target == null)
            {
                route.Clear();
                pts.Clear();
                lastTarget = null;
                return;
            }
            IsShady = job != null && job.IsShady;
            IsWaypoint = job == null;
            var p = gm.PlayerPos;
            float dt = Time.deltaTime;
            rerouteCooldown -= dt;
            recheckTimer -= dt;

            if (Target != lastTarget || route.Count == 0)
            {
                lastTarget = Target;
                Rebuild(p);
            }
            else
            {
                float off = Advance(p);
                bool onFoot = gm.OnFoot;
                if (off > (onFoot ? OffRouteOnFoot : OffRouteRiding) && rerouteCooldown <= 0)
                    Rebuild(p);
                else if (recheckTimer <= 0)
                {
                    // daha iyi rota çıktı mı? (ör. oyuncu kestirmeden saptı) — ancak belirgin kazançta değiştir
                    recheckTimer = RecheckInterval;
                    float now = Remaining(p);
                    Build(p, candidate);
                    if (Length(p, candidate) < now - SwitchGain) Swap();
                }
            }

            pts.Clear();
            pts.Add(p);
            pts.AddRange(route);
            Distance = Remaining(p);

            // bir sonraki dönüş noktası (ok bunu gösterir)
            NextPoint = Target.position;
            for (int i = 0; i < route.Count; i++)
                if (Flat(route[i], p) > 14f) { NextPoint = route[i]; break; }
        }

        void Rebuild(Vector3 p)
        {
            Build(p, candidate);
            Swap();
            rerouteCooldown = 0.4f;
            recheckTimer = RecheckInterval;
        }

        void Swap()
        {
            route.Clear();
            route.AddRange(candidate);
        }

        /// <summary>Yön ve dönüş maliyetli rota: cadde üzerindeki başlangıç noktası → kavşaklar → hedefin caddesi → hedef.</summary>
        void Build(Vector3 from, List<Vector3> into)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var router = gm.city.roads.Router;
            // motordayken yön önemli (U dönüşü cezalı); yayayken geri dönmek serbest
            var heading = gm.OnFoot ? Vector3.zero : gm.player.transform.forward;
            router.Route(from, heading, Target.position, nodes, out var start, out var goal);
            into.Clear();
            into.Add(router.PointOf(start));
            foreach (var n in nodes) into.Add(gm.city.roads.Pos(n));
            into.Add(router.PointOf(goal));
            into.Add(Target.position);
            // art arda çakışan noktaları at (başlangıç tam kavşaktaysa vb.)
            for (int i = into.Count - 1; i > 0; i--)
                if (Flat(into[i], into[i - 1]) < 0.5f) into.RemoveAt(i);
            sw.Stop();
            LastBuildMs = sw.Elapsed.TotalMilliseconds;
            Rebuilds++;
        }

        /// <summary>Geçilen noktaları düşürür; oyuncunun rotaya uzaklığını döndürür.</summary>
        float Advance(Vector3 p)
        {
            if (route.Count < 2) return Flat(p, route[0]);
            int bestSeg = 0;
            float bestD = float.MaxValue, bestT = 0;
            int look = Mathf.Min(route.Count - 1, 4); // sadece önümüzdeki birkaç parça: rota kendini kesse de geri atlamasın
            for (int i = 0; i < look; i++)
            {
                float d = SegDist(p, route[i], route[i + 1], out float t);
                if (d < bestD - 0.01f) { bestD = d; bestSeg = i; bestT = t; }
            }
            if (bestSeg > 0) route.RemoveRange(0, bestSeg);
            // ilk nokta oyuncunun rota üzerindeki izdüşümüne kayar (rota hep oyuncudan başlar)
            if (route.Count >= 2) route[0] = Vector3.Lerp(route[0], route[1], bestT);
            return bestD;
        }

        float Remaining(Vector3 p) => Length(p, route);

        static float Length(Vector3 p, List<Vector3> r)
        {
            if (r.Count == 0) return 0;
            float d = Flat(p, r[0]);
            for (int i = 1; i < r.Count; i++) d += Flat(r[i - 1], r[i]);
            return d;
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b, out float t)
        {
            var ab = b - a;
            ab.y = 0;
            var ap = p - a;
            ap.y = 0;
            t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            var c = a + ab * t;
            c.y = p.y;
            return Flat(c, p);
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0;
            return Vector3.Distance(a, b);
        }
    }
}
