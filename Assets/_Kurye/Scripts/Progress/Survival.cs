using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    public class ShopItem
    {
        public string id, name, category;
        public int price;
        public float hunger, energy;
    }

    /// <summary>Marketlerde satılan yiyecek ve içecekler (tokluk ve enerji etkileriyle).</summary>
    public static class ShopCatalog
    {
        static ShopItem I(string id, string name, string cat, int price, float hunger, float energy = 0) =>
            new ShopItem { id = id, name = name, category = cat, price = price, hunger = hunger, energy = energy };

        public static readonly ShopItem[] Items =
        {
            I("simit", "Simit", "Unlu Mamüller", 12, 14),
            I("pogaca", "Poğaça", "Unlu Mamüller", 15, 16),
            I("ekmek", "Ekmek", "Unlu Mamüller", 10, 18),
            I("borek", "Su Böreği (dilim)", "Unlu Mamüller", 35, 28),
            I("cikolata", "Çikolata", "Atıştırmalık", 18, 8, 4),
            I("cips", "Cips", "Atıştırmalık", 25, 9),
            I("biskuvi", "Bisküvi", "Atıştırmalık", 15, 8),
            I("kuruyemis", "Kuruyemiş", "Atıştırmalık", 40, 14, 3),
            I("sandvic", "Sandviç", "Hazır Yemek", 45, 32),
            I("tost", "Kaşarlı Tost", "Hazır Yemek", 40, 30),
            I("lahmacun", "Paket Lahmacun", "Hazır Yemek", 55, 38),
            I("makarna", "Hazır Makarna", "Hazır Yemek", 30, 26),
            I("muz", "Muz", "Meyve", 20, 10, 2),
            I("elma", "Elma", "Meyve", 10, 7, 1),
            I("portakal", "Portakal", "Meyve", 12, 8, 2),
            I("su", "Su", "İçecekler", 6, 2, 1),
            I("ayran", "Ayran", "İçecekler", 12, 6),
            I("kola", "Kola", "İçecekler", 20, 3, 6),
            I("meyvesuyu", "Meyve Suyu", "İçecekler", 16, 5, 2),
            I("kahve", "Soğuk Kahve", "İçecekler", 30, 2, 18),
            I("enerji", "Enerji İçeceği", "İçecekler", 38, 1, 30),
        };

        public static ShopItem Get(string id)
        {
            foreach (var it in Items) if (it.id == id) return it;
            return null;
        }

        public static List<ShopItem> InCategory(string category)
        {
            var list = new List<ShopItem>();
            foreach (var it in Items) if (it.category == category) list.Add(it);
            return list;
        }
    }

    /// <summary>
    /// Alışveriş: içine girilen markette raflardan sepete seçilir, kasada ödenir, ürünler çantaya girer.
    /// Ödemeden marketten çıkılırsa sepettekiler rafa bırakılır. Vitrinli dükkânlarda kapıdan doğrudan alınır.
    /// </summary>
    public class MarketSystem : MonoBehaviour
    {
        GameManager gm;
        public MarketInfo Inside { get; private set; }
        public readonly List<string> basket = new List<string>();
        readonly Dictionary<MarketInfo, PersonRig> cashiers = new Dictionary<MarketInfo, PersonRig>();
        float cashierBusy;
        PersonRig busyCashier;

        public int BasketTotal
        {
            get
            {
                int t = 0;
                foreach (var id in basket) t += ShopCatalog.Get(id)?.price ?? 0;
                return t;
            }
        }

        public void Init(GameManager g)
        {
            gm = g;
            var root = new GameObject("Kasiyerler").transform;
            var r = new System.Random(21);
            foreach (var m in gm.city.markets)
            {
                if (!m.walkIn) continue;
                var rig = Builders.Person(root, m.cashierPos, m.cashierYaw, r, m.brand);
                cashiers[m] = rig;
            }
        }

        public static bool InRect(MarketInfo m, Vector3 p) =>
            m.walkIn && p.x > m.interior.xMin && p.x < m.interior.xMax && p.z > m.interior.yMin && p.z < m.interior.yMax && Mathf.Abs(p.y - m.floorY) < 2.5f;

        void Update()
        {
            if (gm == null) return;
            float dt = Time.deltaTime;
            foreach (var kv in cashiers)
            {
                if (kv.Value == null) continue;
                if (kv.Value == busyCashier && cashierBusy > 0) kv.Value.Work(dt);
                else kv.Value.Idle(dt);
            }
            if (cashierBusy > 0)
            {
                cashierBusy -= dt;
                if (cashierBusy <= 0 && busyCashier != null) busyCashier.SetWaving(false);
            }

            MarketInfo now = null;
            if (gm.OnFoot)
            {
                var p = gm.PlayerPos;
                foreach (var m in gm.city.markets)
                    if (InRect(m, p)) { now = m; break; }
            }
            if (now != Inside)
            {
                if (Inside != null && basket.Count > 0)
                {
                    basket.Clear();
                    GameEvents.RaiseNotice("Ödemediğin ürünleri rafa bıraktın.", NoticeType.Info);
                }
                Inside = now;
                if (now != null) GameEvents.RaiseNotice($"{CityGenerator.UpperTR(now.name)}: raflardan seç (E), kasada öde.", NoticeType.Info);
            }
        }

        public void AddToBasket(string id)
        {
            if (Inside == null) return;
            basket.Add(id);
            AudioSynth.PlayUI(AudioSynth.Latch(), 0.2f, 0.05f);
        }

        public void RemoveFromBasket(string id)
        {
            int i = basket.LastIndexOf(id);
            if (i >= 0) basket.RemoveAt(i);
        }

        public int BasketCount(string id)
        {
            int n = 0;
            foreach (var b in basket) if (b == id) n++;
            return n;
        }

        /// <summary>Kasada öde: para yetmezse ödenemez.</summary>
        public bool Checkout()
        {
            if (basket.Count == 0) return false;
            int total = BasketTotal;
            if (!gm.SpendMoney(total))
            {
                GameEvents.RaiseNotice($"Paran yetmiyor ({UIKit.Money(total)}). Sepetten ürün çıkar.", NoticeType.Bad);
                return false;
            }
            foreach (var id in basket) gm.profile.AddItem(id);
            GameEvents.RaiseNotice($"Ödendi: {UIKit.Money(total)}. {basket.Count} ürün çantada (TAB > Çanta).", NoticeType.Good);
            basket.Clear();
            AudioSynth.PlayUI(AudioSynth.Cash(), 0.35f);
            if (Inside != null && cashiers.TryGetValue(Inside, out var rig) && rig != null)
            {
                busyCashier = rig;
                cashierBusy = 2.5f;
                rig.SetWaving(true);
            }
            GameEvents.RaiseStatsChanged();
            return true;
        }

        /// <summary>Kapıdan alışveriş (vitrinli dükkân): tek ürünü hemen satın al.</summary>
        public bool BuyNow(string id)
        {
            var it = ShopCatalog.Get(id);
            if (it == null) return false;
            if (!gm.SpendMoney(it.price))
            {
                GameEvents.RaiseNotice("Paran yetmiyor.", NoticeType.Bad);
                return false;
            }
            gm.profile.AddItem(id);
            AudioSynth.PlayUI(AudioSynth.Cash(), 0.3f);
            GameEvents.RaiseNotice($"{it.name} alındı ({it.price} TL). Çantada.", NoticeType.Good);
            GameEvents.RaiseStatsChanged();
            return true;
        }

        public bool Eat(string id)
        {
            var it = ShopCatalog.Get(id);
            if (it == null || !gm.profile.TakeItem(id)) return false;
            var p = gm.profile;
            p.hunger = Mathf.Min(100f, p.hunger + it.hunger);
            p.energy = Mathf.Min(100f, p.energy + it.energy);
            AudioSynth.PlayUI(AudioSynth.Latch(), 0.25f, 0.05f);
            GameEvents.RaiseNotice(it.energy > it.hunger ? $"{it.name} içtin. Enerji +{it.energy:0}" : $"{it.name} yedin. Tokluk +{it.hunger:0}", NoticeType.Good);
            GameEvents.RaiseStatsChanged();
            return true;
        }
    }

    /// <summary>
    /// Açlık ve uyku. Oyun saatiyle azalır: tokluk ~16 saatte, enerji ~21 saatte biter. Düşükken uyarı ve
    /// yavaşlama; sıfırda bir süre kalınca kurye bayılır (eve götürülür, masraf çıkar).
    /// </summary>
    public class NeedsSystem : MonoBehaviour
    {
        public const float HungerPerHour = 6f, EnergyPerHour = 4.8f;
        GameManager gm;
        float starveHours, exhaustHours;
        int hungerWarn = 3, energyWarn = 3;

        /// <summary>0..1: açlık / yorgunluktan kaynaklı hız çarpanı.</summary>
        public float SpeedFactor
        {
            get
            {
                var p = gm.profile;
                float f = 1f;
                if (p.hunger < 15f) f *= Mathf.Lerp(0.75f, 1f, p.hunger / 15f);
                if (p.energy < 10f) f *= Mathf.Lerp(0.85f, 1f, p.energy / 10f);
                return f;
            }
        }

        /// <summary>Uyku bastırınca ekran kararması (HUD okur): 0..1.</summary>
        public float Drowsy { get; private set; }

        public void Init(GameManager g) => gm = g;

        void Update()
        {
            if (gm == null || !gm.Started || gm.time.paused || Time.timeScale == 0f) { Drowsy = 0; return; }
            var p = gm.profile;
            float hours = Time.deltaTime / gm.time.secondsPerHour;
            float activity = gm.OnFoot && gm.PlayerSpeedKmh > 12f ? 1.4f : 1f;
            p.hunger = Mathf.Max(0f, p.hunger - HungerPerHour * activity * hours);
            p.energy = Mathf.Max(0f, p.energy - EnergyPerHour * hours);

            Warn(ref hungerWarn, p.hunger, "Karnın acıktı. Marketten bir şeyler al (TAB > Çanta ile ye).", "Çok açsın! Hızın düşüyor.", "Açlıktan bayılmak üzeresin!");
            Warn(ref energyWarn, p.energy, "Yorulmaya başladın. Evde uyuyabilirsin.", "Gözlerin kapanıyor... Kahve veya enerji içeceği iyi gelir.", "Uykusuzluktan bayılmak üzeresin!");

            // uyku bastırması: düşük enerjide ara ara gözler kararır
            if (p.energy < 20f)
            {
                float k = 1f - p.energy / 20f;
                float wave = Mathf.Max(0f, Mathf.Sin(Time.time * (0.6f + k * 0.8f)) - (1f - k * 0.9f));
                Drowsy = Mathf.Clamp01(wave * 2.2f) * (0.4f + 0.6f * k);
            }
            else Drowsy = 0f;

            starveHours = p.hunger <= 0f ? starveHours + hours : 0f;
            exhaustHours = p.energy <= 0f ? exhaustHours + hours : 0f;
            if (starveHours > 1.5f) { starveHours = 0; gm.Faint("Açlıktan bayıldın."); }
            else if (exhaustHours > 0.75f) { exhaustHours = 0; gm.Faint("Uykusuzluktan bayıldın."); }
        }

        void Warn(ref int level, float v, string w1, string w2, string w3)
        {
            // seviye: 3 uyarı yok, 2 (<30), 1 (<15), 0 (<5). Aşağı inince bir kez uyarır;
            // yeniden uyarabilmesi için değerin eşiğin 10 üstüne toparlanması gerekir (titreşim yok)
            int now = v < 5f ? 0 : v < 15f ? 1 : v < 30f ? 2 : 3;
            if (now < level)
            {
                GameEvents.RaiseNotice(now == 2 ? w1 : now == 1 ? w2 : w3, now == 2 ? NoticeType.Info : NoticeType.Bad);
                if (now <= 1) AudioSynth.PlayUI(AudioSynth.Alert(), 0.25f, 3f);
                level = now;
            }
            else if (now > level)
            {
                float recover = level == 0 ? 15f : level == 1 ? 25f : 40f;
                if (v > recover) level = now;
            }
        }

        /// <summary>Uyku: saat başına enerji dolar, açlık yavaş düşer.</summary>
        public void Slept(float hours)
        {
            var p = gm.profile;
            p.energy = Mathf.Min(100f, p.energy + 12.5f * hours);
            p.hunger = Mathf.Max(0f, p.hunger - 2f * hours);
            energyWarn = 3;
            GameEvents.RaiseStatsChanged();
        }
    }
}
