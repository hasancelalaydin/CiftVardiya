using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    public enum JobKind { Food, Shady }
    public enum JobStage { Offered, ToPickup, ToDropoff, Done, Failed }
    /// <summary>Paket nerede: henüz alınmadı, kuryenin elinde, motorun sepetinde.</summary>
    public enum Carry { None, Hands, Box }

    public class DeliveryJob
    {
        public int id;
        public JobKind kind;
        public JobStage stage = JobStage.Offered;
        public Carry carry = Carry.None;
        public ServicePoint pickup, dropoff;
        public string item, client, note;
        public int pay;
        public int risk;            // gece işleri: 0 düşük, 1 orta, 2 yüksek
        public float timeLimit, timeLeft, offerTimeLeft;
        public float condition = 100f;
        public float routeLength;   // restorandan müşteriye metre

        public bool IsShady => kind == JobKind.Shady;
        public ServicePoint Target => stage == JobStage.ToPickup ? pickup : dropoff;

        public string StageText
        {
            get
            {
                switch (stage)
                {
                    case JobStage.ToPickup: return IsShady ? "Paketi teslim al" : "Restorana git";
                    case JobStage.ToDropoff: return IsShady ? "Paketi bırak" : "Müşteriye götür";
                    default: return "";
                }
            }
        }

        public static string RiskText(int r) => r == 0 ? "DÜŞÜK" : r == 1 ? "ORTA" : "YÜKSEK";
        public static string Time(float s)
        {
            bool neg = s < 0;
            s = Mathf.Abs(s);
            int m = Mathf.FloorToInt(s / 60f), sec = Mathf.FloorToInt(s % 60f);
            return (neg ? "-" : "") + m + ":" + sec.ToString("00");
        }
    }

    /// <summary>Sipariş/iş üretimi (Factory). Mesafeye göre ücret ve süre hesaplar.</summary>
    public static class JobFactory
    {
        static int nextId = 1;

        static readonly string[] Clients =
        {
            "Ayşe H.", "Mehmet K.", "Zeynep A.", "Can D.", "Elif S.", "Burak T.", "Selin Y.", "Emre Ö.", "Deniz Ç.",
            "Fatma G.", "Ahmet B.", "Merve U.", "Kerem İ.", "Ece N.", "Oğuz R.", "Hülya E.", "Cem P.", "İrem L."
        };
        static readonly string[] FoodNotes =
        {
            "Zili çalmayın, bebek uyuyor.", "Kapıya bırakabilirsiniz.", "Bol ketçap lütfen!", "3. kat, asansör yok.",
            "Çok acıktım, hızlı olursanız sevinirim :)", "Bahşiş kapıda.", "Sıcak gelsin lütfen.", "Kapı şifresi 1453.",
            "", "", ""
        };
        static readonly string[] ShadyClients = { "Kör Rıza", "Doktor", "Tilki", "Ayı Kemal", "Sessiz Ali", "Madam", "Kuzen", "Hoca" };
        static readonly string[] ShadyItems = { "Mühürlü çanta", "Kilitli kutu", "Bantlı koli", "Siyah sırt çantası", "Ağır zarf", "Etiketsiz paket" };
        static readonly string[] ShadyNotes =
        {
            "Soru sorma.", "Polise görünme.", "Paketi açma.", "Parola: 'Yağmur yağacak'.", "Geç kalırsan bir daha arama.",
            "Işıkları kapalı yaklaş.", "Kimse görmesin."
        };

        static float Manhattan(Vector3 a, Vector3 b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.z - b.z);

        static ServicePoint PickNear(List<ServicePoint> list, Vector3 from, float maxDist, System.Random rnd)
        {
            var near = list.FindAll(p => Manhattan(p.position, from) < maxDist);
            if (near.Count == 0) near = list;
            return near[rnd.Next(near.Count)];
        }

        static ServicePoint PickRange(List<ServicePoint> list, Vector3 from, float min, float max, System.Random rnd)
        {
            var ok = list.FindAll(p => { float d = Manhattan(p.position, from); return d > min && d < max; });
            if (ok.Count == 0) ok = list;
            return ok[rnd.Next(ok.Count)];
        }

        public static DeliveryJob Food(CityData city, System.Random rnd, Modifiers mods, Vector3 playerPos)
        {
            var rest = PickNear(city.restaurants, playerPos, 520f, rnd);
            var door = PickRange(city.customerDoors, rest.position, 150f, 650f, rnd);
            float route = Manhattan(rest.position, door.position);
            float approach = Manhattan(playerPos, rest.position);
            int qty = rnd.Next(10) < 3 ? 2 : 1;
            var job = new DeliveryJob
            {
                id = nextId++,
                kind = JobKind.Food,
                pickup = rest,
                dropoff = door,
                item = (qty > 1 ? "2x " : "") + rest.menu[rnd.Next(rest.menu.Length)],
                client = Clients[rnd.Next(Clients.Length)],
                note = FoodNotes[rnd.Next(FoodNotes.Length)],
                routeLength = route,
                pay = Round5(28 + route * 0.085f + qty * 10),
                offerTimeLeft = 75f
            };
            job.timeLimit = (30f + (approach + route) / 8f) * mods.timeMul;
            job.timeLeft = job.timeLimit;
            return job;
        }

        public static DeliveryJob Shady(CityData city, System.Random rnd, Modifiers mods, Vector3 playerPos)
        {
            var depot = PickNear(city.depots, playerPos, 700f, rnd);
            var pool = new List<ServicePoint>(city.dropSpots);
            for (int i = 0; i < 6; i++) pool.Add(city.customerDoors[rnd.Next(city.customerDoors.Count)]);
            var drop = PickRange(pool, depot.position, 300f, 900f, rnd);
            float route = Manhattan(depot.position, drop.position);
            float approach = Manhattan(playerPos, depot.position);
            int risk = rnd.Next(3);
            var job = new DeliveryJob
            {
                id = nextId++,
                kind = JobKind.Shady,
                pickup = depot,
                dropoff = drop,
                item = ShadyItems[rnd.Next(ShadyItems.Length)],
                client = ShadyClients[rnd.Next(ShadyClients.Length)],
                note = ShadyNotes[rnd.Next(ShadyNotes.Length)],
                risk = risk,
                routeLength = route,
                pay = Round5((180 + route * 0.32f + risk * 140) * mods.shadyPayMul),
                offerTimeLeft = 95f
            };
            job.timeLimit = (45f + (approach + route) / 8.5f) * mods.timeMul;
            job.timeLeft = job.timeLimit;
            return job;
        }

        static int Round5(float v) => Mathf.Max(5, Mathf.RoundToInt(v / 5f) * 5);
    }
}
