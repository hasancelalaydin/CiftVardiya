using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Şehrin yerinde duran hayatı: restoran masalarında oturanlar (öğlen ve akşam kalabalık), okul bahçesinde
    /// çocuklar, inşaatta işçiler, benzinlikte pompacılar, duraklarda bekleyenler. Saat değiştikçe açılıp kapanırlar.
    /// </summary>
    public class TownLife : MonoBehaviour
    {
        GameManager gm;
        readonly List<PersonRig> diners = new List<PersonRig>();
        readonly List<Kid> kids = new List<Kid>();
        readonly List<PersonRig> workers = new List<PersonRig>();
        readonly List<PersonRig> attendants = new List<PersonRig>();
        readonly List<float> attendantYaw = new List<float>();
        readonly List<PersonRig> waiters = new List<PersonRig>();
        PersonRig crossingGuard;
        float refreshTimer, refuelTimer;
        int refuelIndex = -1;

        class Kid
        {
            public PersonRig rig;
            public Vector3 target;
            public float speed, pause;
        }

        public void Init(GameManager g)
        {
            gm = g;
            var city = g.city;
            var r = new System.Random(31);

            // restoran sandalyeleri: her sandalyeye bir müşteri (saate göre görünür)
            var dRoot = new GameObject("MasadakiMusteriler").transform;
            dRoot.SetParent(transform, false);
            foreach (var seat in city.seats)
            {
                var rig = Builders.Person(dRoot, seat.position + Vector3.down * 0.83f, seat.yaw, r);
                // biraz geri (sandalye arkasına yakın) otursun
                rig.transform.position -= Quaternion.Euler(0, seat.yaw, 0) * Vector3.forward * 0.08f;
                rig.Sit(0.1f);
                rig.gameObject.SetActive(false);
                diners.Add(rig);
            }

            // okul bahçesi
            if (city.schoolYard.width > 1f)
            {
                var kRoot = new GameObject("Cocuklar").transform;
                kRoot.SetParent(transform, false);
                for (int i = 0; i < 14; i++)
                {
                    var p = RandomIn(city.schoolYard, r);
                    var rig = Builders.Person(kRoot, p, (float)r.NextDouble() * 360f, r, null, false, null, 0.62f + (float)r.NextDouble() * 0.08f);
                    kids.Add(new Kid { rig = rig, target = RandomIn(city.schoolYard, r), speed = 1.4f + (float)r.NextDouble() * 1.6f });
                }
                crossingGuard = Builders.Person(kRoot, city.schoolGate, 0, r, Mats.Hex("f2c20d"), true, Mats.Hex("f2f2f2"));
            }

            // inşaat işçileri: sarı kask, turuncu yelek
            var wRoot = new GameObject("Iscilier").transform;
            wRoot.SetParent(transform, false);
            for (int i = 0; i < city.workerSpots.Count; i++)
            {
                var rig = Builders.Person(wRoot, CityTerrain.OnGround(city.workerSpots[i], city.workerSpots[i].y), city.workerYaws[i], r, Mats.Hex("ff7a1a"), true, Mats.Hex("f2c20d"));
                workers.Add(rig);
            }

            // pompacılar: kırmızı tulum, şapka
            var aRoot = new GameObject("Pompacilar").transform;
            aRoot.SetParent(transform, false);
            for (int i = 0; i < city.pumpSpots.Count; i++)
            {
                var rig = Builders.Person(aRoot, city.pumpSpots[i], city.pumpYaws[i], r, Mats.Hex("c0392b"), true, Mats.Hex("f2f2f2"));
                attendants.Add(rig);
                attendantYaw.Add(city.pumpYaws[i]);
            }

            // durakta bekleyenler
            var bRoot = new GameObject("DuraktaBekleyenler").transform;
            bRoot.SetParent(transform, false);
            for (int i = 0; i < city.busStops.Count; i++)
            {
                int n = 1 + r.Next(3);
                var rot = Quaternion.Euler(0, city.busStopYaws[i], 0);
                for (int k = 0; k < n; k++)
                {
                    var p = city.busStops[i] + rot * new Vector3(-1.2f + k * 1.1f, 0, 0.5f);
                    waiters.Add(Builders.Person(bRoot, p, city.busStopYaws[i] + (float)(r.NextDouble() * 40 - 20), r));
                }
            }
            Refresh();
        }

        static Vector3 RandomIn(Rect r, System.Random rnd) =>
            new Vector3(r.xMin + (float)rnd.NextDouble() * r.width, CityGenerator.SidewalkTop + 0.04f, r.yMin + (float)rnd.NextDouble() * r.height);

        /// <summary>Restoran masalarının dolu oranı saate göre: öğlen orta, akşam yoğun, gece boş.</summary>
        public static float DinerFraction(float h)
        {
            if (h >= 12f && h < 14.5f) return 0.45f;
            if (h >= 18f && h < 23f) return 0.75f;
            if (h >= 23f || h < 1f) return 0.3f;
            if (h >= 8f && h < 11f) return 0.15f;
            return 0.1f;
        }

        void Refresh()
        {
            float h = gm.profile.hour;
            float f = DinerFraction(h);
            for (int i = 0; i < diners.Count; i++)
            {
                // sandalyeye göre sabit sıralı karma: aynı saatte hep aynı kişiler oturur
                float key = Mathf.Repeat(i * 0.6180339f, 1f);
                diners[i].gameObject.SetActive(key < f);
            }
            bool school = h >= 8f && h < 16f;
            foreach (var k in kids) k.rig.gameObject.SetActive(school);
            if (crossingGuard != null) crossingGuard.gameObject.SetActive(h >= 7.5f && h < 16.5f);
            bool work = h >= 7f && h < 18f;
            foreach (var w in workers) w.gameObject.SetActive(work);
            bool bus = h >= 6f && h < 23.5f;
            for (int i = 0; i < waiters.Count; i++) waiters[i].gameObject.SetActive(bus && (i % 3 != 2 || (h >= 17f && h < 20f) || (h >= 7f && h < 9f)));
        }

        /// <summary>Benzinlikte depo dolarken en yakın pompacı motora döner ve çalışır.</summary>
        public void PlayRefuel(Vector3 at)
        {
            float best = float.MaxValue;
            refuelIndex = -1;
            for (int i = 0; i < attendants.Count; i++)
            {
                float d = (attendants[i].transform.position - at).sqrMagnitude;
                if (d < best) { best = d; refuelIndex = i; }
            }
            refuelTimer = 3.5f;
        }

        void Update()
        {
            if (gm == null) return;
            float dt = Time.deltaTime;
            refreshTimer -= dt;
            if (refreshTimer <= 0)
            {
                refreshTimer = 2f;
                Refresh();
            }
            foreach (var d in diners) if (d.gameObject.activeSelf) d.Sit(dt);
            foreach (var w in workers) if (w.gameObject.activeSelf) w.Work(dt);
            foreach (var w in waiters) if (w.gameObject.activeSelf) w.Idle(dt);
            if (crossingGuard != null && crossingGuard.gameObject.activeSelf) crossingGuard.Idle(dt);

            // çocuklar bahçede koşturur
            var yard = gm.city.schoolYard;
            foreach (var k in kids)
            {
                if (!k.rig.gameObject.activeSelf) continue;
                var t = k.rig.transform;
                if (k.pause > 0)
                {
                    k.pause -= dt;
                    k.rig.Idle(dt);
                    continue;
                }
                var to = k.target - t.position;
                to.y = 0;
                if (to.magnitude < 0.5f)
                {
                    k.target = new Vector3(yard.xMin + Random.value * yard.width, t.position.y, yard.yMin + Random.value * yard.height);
                    if (Random.value < 0.3f) k.pause = Random.Range(1f, 4f);
                    continue;
                }
                t.position += to.normalized * k.speed * dt;
                t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(to), dt * 8f);
                k.rig.Walk(k.speed, dt);
            }

            // pompacılar: dolum sırasında motora döner ve çalışır, sonra yerine döner
            if (refuelTimer > 0) refuelTimer -= dt;
            for (int i = 0; i < attendants.Count; i++)
            {
                var a = attendants[i];
                if (i == refuelIndex && refuelTimer > 0)
                {
                    var to = gm.player.transform.position - a.transform.position;
                    to.y = 0;
                    if (to.sqrMagnitude > 0.01f) a.transform.rotation = Quaternion.Slerp(a.transform.rotation, Quaternion.LookRotation(to), dt * 6f);
                    a.Work(dt);
                }
                else
                {
                    a.transform.rotation = Quaternion.Slerp(a.transform.rotation, Quaternion.Euler(0, attendantYaw[i], 0), dt * 3f);
                    a.Idle(dt);
                    // yaklaşan motora el salla
                    var d = (gm.player.transform.position - a.transform.position).sqrMagnitude;
                    a.SetWaving(d < 12f * 12f && d > 4f * 4f && !gm.OnFoot && gm.player.SpeedKmh < 25f);
                }
            }
        }
    }
}
