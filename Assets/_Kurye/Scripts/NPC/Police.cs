using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>Devriye gezen, kontrol noktasında bekleyen veya oyuncuyu kovalayan polis aracı.</summary>
    public class PoliceCar : RoadVehicle
    {
        public enum Mode { Patrol, Chase, Parked }

        public Mode mode = Mode.Patrol;
        public CarParts parts;
        public float chaseSpeed = 19.5f;

        Transform player;
        float replanTimer, directCooldown, stuckTime;
        static readonly List<int> routeNodes = new List<int>();
        float flashT;
        AudioSource siren;

        public static PoliceCar Spawn(Transform parent, RoadGraph g, int a, int b, System.Random rnd)
        {
            var parts = Builders.Car(parent, Mats.Hex("f4f6f8"), Builders.CarStyle.Police, Layers.Vehicle);
            parts.root.gameObject.layer = Layers.Vehicle;
            var car = parts.root.gameObject.AddComponent<PoliceCar>();
            car.parts = parts;
            car.cruiseSpeed = 8.5f;
            car.turnRate = 95f;
            car.Init(g, a, b, new System.Random(rnd.Next()));
            car.siren = parts.root.gameObject.AddComponent<AudioSource>();
            car.siren.clip = AudioSynth.Siren();
            car.siren.loop = true;
            car.siren.playOnAwake = false;
            car.siren.spatialBlend = 0.85f;
            car.siren.dopplerLevel = 0f;   // hızlı araçta perde kayması/dalgalanma olmasın
            car.siren.rolloffMode = AudioRolloffMode.Linear;
            car.siren.minDistance = 10f;
            car.siren.maxDistance = 150f;
            car.siren.volume = 0.22f;
            return car;
        }

        /// <summary>Aynı anda tek siren duyulur; PoliceManager en yakın kovalayanı seçer.</summary>
        public void SetSirenAudible(bool on)
        {
            if (on && !siren.isPlaying)
            {
                siren.time = Random.Range(0f, 2f); // iki siren aynı fazda çalmasın
                siren.Play();
            }
            else if (!on && siren.isPlaying) siren.Stop();
        }

        public void Park(Vector3 pos, float yaw)
        {
            mode = Mode.Parked;
            pos = CityTerrain.OnGround(pos);
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            rb.position = pos;
            rb.rotation = transform.rotation;
            speed = 0;
        }

        public void StartChase(Transform target)
        {
            player = target;
            mode = Mode.Chase;
            replanTimer = 0;
        }

        public void StopChase()
        {
            if (mode != Mode.Chase) return;
            mode = Mode.Patrol;
            solidGuard = false;
            // en yakın kavşaktan devriyeye dön
            ClearWaypoints();
            int a = graph.Nearest(transform.position);
            prevNode = a;
            curNode = ChooseNext(-1, a);
            AddWaypoint(graph.Pos(a));
            AddSegment(a, curNode);
            SetLights(0);
        }

        public bool CanSee(Vector3 target, float range)
        {
            var eye = transform.position + Vector3.up * 1.6f;
            var to = target + Vector3.up * 1.1f - eye;
            float d = to.magnitude;
            if (d > range) return false;
            return !Physics.Raycast(eye, to / d, d - 1f, Layers.SightBlockers, QueryTriggerInteraction.Ignore);
        }

        protected override void FixedUpdate()
        {
            if (graph == null) return;
            switch (mode)
            {
                case Mode.Parked:
                    return;
                case Mode.Patrol:
                    base.FixedUpdate();
                    return;
            }

            float dt = Time.fixedDeltaTime;
            // oyuncu motordan inip yürüyebilir: her karede güncel hedefi al
            var target = GameManager.I != null ? GameManager.I.PlayerTransform : player;
            if (target == null) { StopChase(); return; }
            var pp = target.position;
            float dist = Flat(transform.position, pp);
            solidGuard = true;
            directCooldown -= dt;
            // takıldıysa (bina köşesi, direk): kısa süre doğrudan sürmeyi bırak, yoldan yeniden rota çiz;
            // uzun süre çıkamazsa en yakın cadde şeridine al
            if (SolidBlocked)
            {
                stuckTime += dt;
                directCooldown = 3f;
                if (stuckTime > 0.3f) replanTimer = Mathf.Min(replanTimer, 0f);
                if (stuckTime > 2.5f) Unstick(pp);
            }
            else stuckTime = 0f;
            if (dist < 34f && directCooldown <= 0f && CanSee(pp, 34f) && PathClear(pp))
            {
                // doğrudan oyuncuya sür
                // yaklaşınca oyuncunun hızına in ve ~5 m kala dur (kinematik araç motoru ezip itmesin;
                // yakalanma 7 m içinde sayıldığı için durunca da tutuklayabilir)
                float playerV = GameManager.I != null ? GameManager.I.PlayerSpeedKmh / 3.6f : 0f;
                Steer(pp, dt, Mathf.Clamp(playerV + (dist - 5f) * 1.5f, 0f, chaseSpeed));
                ClearWaypoints();
                return;
            }
            replanTimer -= dt;
            if (replanTimer <= 0 || waypoints.Count == 0)
            {
                replanTimer = 0.8f;
                ClearWaypoints();
                // aracın bulunduğu cadde ve gidiş yönünden: gereksiz U dönüşü ve geri kavşağa dönme yok
                var router = graph.Router;
                router.Route(transform.position, transform.forward, pp, routeNodes, out _, out var goal);
                foreach (var n in routeNodes) AddWaypoint(graph.Pos(n));
                var gp = router.PointOf(goal);
                AddWaypoint(gp);
                // son adım yoldan oyuncuya: araya bina giriyorsa (oyuncu kaldırımda / dükkân içinde) yolda kal
                if (SegmentClear(gp, pp)) AddWaypoint(pp);
            }
            if (waypoints.Count > 0)
            {
                Steer(waypoints[0], dt, chaseSpeed);
                if (Flat(transform.position, waypoints[0]) < 6f) RemoveFirst();
            }
        }

        /// <summary>Araç genişliğinde doğrudan sürülebilir mi: arada bina, duvar, direk yok.</summary>
        bool PathClear(Vector3 pp) => SegmentClear(transform.position, pp);

        static bool SegmentClear(Vector3 a, Vector3 b)
        {
            var o = a + Vector3.up * 1.15f;
            var to = b + Vector3.up * 1.15f - o;
            to.y = Mathf.Clamp(to.y, -0.5f, 0.5f);
            float d = to.magnitude;
            if (d < 2.5f) return true;
            return !Physics.SphereCast(o, 0.95f, to / d, out _, d - 2f, 1 << Layers.Default, QueryTriggerInteraction.Ignore);
        }

        void Unstick(Vector3 pp)
        {
            stuckTime = 0f;
            var router = graph.Router;
            var ep = router.Locate(transform.position, transform.forward);
            var p = router.PointOf(ep);
            var d = router.DirOf(ep);
            var toPlayer = pp - p;
            if (Vector3.Dot(d, toPlayer) < 0) d = -d;
            var right = Vector3.Cross(Vector3.up, d);
            var pos = CityTerrain.OnGround(p + right * RoadGraph.LaneOffset);
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            rb.position = pos;
            rb.rotation = transform.rotation;
            speed = 0f;
            ClearWaypoints();
            replanTimer = 0f;
        }

        protected override float ObstacleDistance() => mode == Mode.Chase ? 99f : base.ObstacleDistance();

        void Update()
        {
            if (mode == Mode.Chase)
            {
                flashT += Time.deltaTime;
                SetLights(1f);
            }
            else if (mode == Mode.Parked)
            {
                flashT += Time.deltaTime * 0.5f;
                SetLights(0.6f);
            }
        }

        void SetLights(float strength)
        {
            if (parts?.sirenRed == null) return;
            bool phase = (flashT * 6f) % 2f < 1f;
            Mats.SetEmission(parts.sirenRed, phase ? new Color(4f, 0.2f, 0.2f) * strength : Color.black);
            Mats.SetEmission(parts.sirenBlue, !phase ? new Color(0.2f, 0.5f, 4f) * strength : Color.black);
            if (parts.sirenLight != null)
            {
                parts.sirenLight.intensity = 30f * strength;
                parts.sirenLight.color = phase ? new Color(1f, 0.15f, 0.15f) : new Color(0.2f, 0.4f, 1f);
            }
        }
    }

    /// <summary>
    /// Polis düzeni ve "aranma" sistemi. Üstünde kaçak paket varken polis seni görürse şüphe dolar;
    /// dolunca kovalamaca başlar. Görüş dışında kalarak kaçabilir veya durup yakalanırsın.
    /// </summary>
    public class PoliceManager : MonoBehaviour
    {
        public float Suspicion { get; private set; }
        public bool Chasing { get; private set; }
        public int Wanted { get; private set; }
        public float LostSightTime { get; private set; }
        public bool PlayerSeen { get; private set; }
        public float EscapeTime => 14f * gm.mods.escapeMul;

        GameManager gm;
        System.Random rnd;
        readonly List<PoliceCar> cars = new List<PoliceCar>();
        readonly List<Vector3> checkpoints = new List<Vector3>();
        readonly List<GameObject> checkpointObjects = new List<GameObject>();
        float bustTimer, chaseTime, reinforceTimer, noticeCooldown, balanceTimer;

        public void Init(GameManager g, System.Random r)
        {
            gm = g;
            rnd = r;
            GameEvents.ShiftChanged += OnShift;
            OnShift(gm.time.CurrentShift);
        }

        void OnDestroy() => GameEvents.ShiftChanged -= OnShift;

        int TargetPatrols => (gm.time.CurrentShift == Shift.Night ? 7 : 3) + (Chasing ? Wanted : 0);

        void OnShift(Shift s)
        {
            ClearCheckpoints();
            if (s == Shift.Night)
            {
                for (int i = 0; i < 2; i++) CreateCheckpoint();
                GameEvents.RaiseNotice("Gece devriyeleri arttı. Kontrol noktalarına dikkat!", NoticeType.Police);
            }
            balanceTimer = 0;
        }

        void Update()
        {
            if (gm == null || Time.timeScale == 0) return;
            float dt = Time.deltaTime;
            noticeCooldown -= dt;

            balanceTimer -= dt;
            if (balanceTimer <= 0)
            {
                balanceTimer = 3f;
                BalancePatrols();
            }

            var player = gm.PlayerTransform;
            var pp = player.position;
            bool carrying = gm.jobs.CarryingShady;
            int risk = Mathf.Max(0, gm.jobs.CarriedShadyRisk);
            bool night = gm.time.CurrentShift == Shift.Night;
            float range = (night ? 30f : 42f) * gm.mods.detectMul;

            bool seen = false, seenCheckpoint = false;
            float nearest = float.MaxValue;
            foreach (var c in cars)
            {
                if (c == null) continue;
                float d = Vector3.Distance(c.transform.position, pp);
                if (d < range && c.CanSee(pp, range))
                {
                    seen = true;
                    nearest = Mathf.Min(nearest, d);
                }
            }
            foreach (var cp in checkpoints)
            {
                float d = Vector3.Distance(cp, pp);
                if (d < 26f * gm.mods.detectMul && !Physics.Linecast(cp + Vector3.up * 1.6f, pp + Vector3.up * 1.1f, Layers.SightBlockers, QueryTriggerInteraction.Ignore))
                {
                    seenCheckpoint = true;
                    nearest = Mathf.Min(nearest, d);
                }
            }
            PlayerSeen = seen || seenCheckpoint;

            if (!Chasing)
            {
                if (carrying && PlayerSeen)
                {
                    float rate = 20f * (1f + 0.35f * risk) * gm.mods.suspicionMul;
                    if (gm.PlayerSpeedKmh > 60f) rate *= 1.6f;
                    if (seenCheckpoint) rate *= 3f;
                    rate *= Mathf.Lerp(1.6f, 0.6f, Mathf.Clamp01(nearest / range));
                    if (Suspicion < 1f && noticeCooldown <= 0)
                    {
                        GameEvents.RaiseNotice("Polis sana bakıyor... sakin ol, uzaklaş!", NoticeType.Police);
                        noticeCooldown = 20f;
                    }
                    Suspicion = Mathf.Min(100f, Suspicion + rate * dt);
                    if (Suspicion >= 100f) StartChase();
                }
                else Suspicion = Mathf.Max(0, Suspicion - 7f * dt);
                return;
            }

            // --- kovalamaca
            chaseTime += dt;
            Wanted = Mathf.Clamp(1 + Mathf.FloorToInt(chaseTime / 35f), 1, 3);
            if (seen) LostSightTime = 0;
            else LostSightTime += dt;
            if (LostSightTime >= EscapeTime)
            {
                EndChase(true);
                return;
            }

            reinforceTimer -= dt;
            if (reinforceTimer <= 0)
            {
                reinforceTimer = 18f;
                int chasing = 0;
                foreach (var c in cars) if (c != null && c.mode == PoliceCar.Mode.Chase) chasing++;
                if (chasing < 1 + Wanted)
                {
                    var car = SpawnAwayFrom(pp, 120f, 260f);
                    if (car != null) car.StartChase(player);
                }
            }

            bool close = false;
            foreach (var c in cars)
                if (c != null && c.mode == PoliceCar.Mode.Chase && Vector3.Distance(c.transform.position, pp) < 7f) close = true;
            if (close && gm.PlayerSpeedKmh < 10f) bustTimer += dt;
            else bustTimer = Mathf.Max(0, bustTimer - dt * 0.5f);
            if (bustTimer > 1.8f)
            {
                EndChase(false);
                gm.Busted();
                return;
            }
            UpdateSirens(pp);
        }

        readonly List<PoliceCar> sirenOrder = new List<PoliceCar>();

        /// <summary>Kovalayan araçlardan sadece en yakının sireni çalar (iki siren üst üste binince rahatsız ediyordu).</summary>
        void UpdateSirens(Vector3 pp)
        {
            sirenOrder.Clear();
            foreach (var c in cars) if (c != null) sirenOrder.Add(c);
            sirenOrder.Sort((a, b) => (a.transform.position - pp).sqrMagnitude.CompareTo((b.transform.position - pp).sqrMagnitude));
            int audible = 0;
            foreach (var c in sirenOrder)
            {
                bool on = Chasing && c.mode == PoliceCar.Mode.Chase && audible < 1;
                if (on) audible++;
                c.SetSirenAudible(on);
            }
        }

        void StartChase()
        {
            Chasing = true;
            chaseTime = 0;
            LostSightTime = 0;
            bustTimer = 0;
            reinforceTimer = 6f;
            Wanted = 1;
            var pp = gm.PlayerPos;
            foreach (var c in cars)
                if (c != null && Vector3.Distance(c.transform.position, pp) < 220f) c.StartChase(gm.PlayerTransform);
            GameEvents.RaiseBanner("POLİS PEŞİNDE!", Mats.Hex("ff3b3b"));
            AudioSynth.PlayUI(AudioSynth.Alert(), 0.4f, 2f);
        }

        public void EndChase(bool escaped)
        {
            if (!Chasing) return;
            Chasing = false;
            Wanted = 0;
            bustTimer = 0;
            Suspicion = escaped ? 35f : 0f;
            foreach (var c in cars)
                if (c != null)
                {
                    c.StopChase();
                    c.SetSirenAudible(false);
                }
            if (escaped)
            {
                GameEvents.RaiseBanner("POLİSİ ATLATTIN!", Mats.Hex("2ee676"));
                gm.AddXp(25);
                gm.AddTrust(2);
            }
        }

        /// <summary>Rüşvet veya ceza sonrası şüpheyi sıfırlar.</summary>
        public void ClearHeat() => Suspicion = 0;

        void BalancePatrols()
        {
            cars.RemoveAll(c => c == null);
            int patrolCount = 0;
            foreach (var c in cars) if (c.mode != PoliceCar.Mode.Parked) patrolCount++;
            var pp = gm.PlayerPos;
            if (patrolCount < TargetPatrols)
            {
                // vardiya başında hızlıca doldur (tur başına en fazla 3 araç)
                for (int i = 0; i < Mathf.Min(3, TargetPatrols - patrolCount); i++) SpawnAwayFrom(pp, 140f, 460f);
            }
            else if (patrolCount > TargetPatrols && !Chasing)
            {
                // oyuncudan uzaktaki fazla aracı kaldır
                foreach (var c in cars)
                {
                    if (c.mode != PoliceCar.Mode.Patrol || Vector3.Distance(c.transform.position, pp) < 200f) continue;
                    cars.Remove(c);
                    Destroy(c.gameObject);
                    break;
                }
            }
        }

        PoliceCar SpawnAwayFrom(Vector3 p, float minDist, float maxDist)
        {
            var g = gm.city.roads;
            var nb = new List<int>();
            for (int tries = 0; tries < 30; tries++)
            {
                int a = rnd.Next(g.Count);
                float d = Vector3.Distance(g.Pos(a), p);
                if (d < minDist || d > maxDist) continue;
                g.Neighbors(a, nb, true);
                if (nb.Count == 0) continue;
                var car = PoliceCar.Spawn(transform, g, a, nb[rnd.Next(nb.Count)], rnd);
                cars.Add(car);
                return car;
            }
            return null;
        }

        void CreateCheckpoint()
        {
            var g = gm.city.roads;
            var nb = new List<int>();
            for (int tries = 0; tries < 40; tries++)
            {
                int i = rnd.Next(1, g.nx - 1), j = rnd.Next(1, g.nz - 1);
                var pos = g.Pos(g.Id(i, j));
                if (Vector3.Distance(pos, gm.PlayerPos) < 120f) continue;
                if (checkpoints.Exists(c => Vector3.Distance(c, pos) < 150f)) continue;
                checkpoints.Add(pos);
                g.Neighbors(g.Id(i, j), nb, true);
                var car1 = PoliceCar.Spawn(transform, g, g.Id(i, j), nb[0], rnd);
                car1.Park(pos + new Vector3(5.5f, 0, 9f), 35f);
                var car2 = PoliceCar.Spawn(transform, g, g.Id(i, j), nb[0], rnd);
                car2.Park(pos + new Vector3(-5.5f, 0, -9f), 215f);
                cars.Add(car1);
                cars.Add(car2);
                checkpointObjects.Add(car1.gameObject);
                checkpointObjects.Add(car2.gameObject);

                var props = new GameObject("KontrolNoktasi");
                props.transform.SetParent(transform, false);
                props.transform.position = pos;
                var cone = new MeshBuilder();
                cone.Cone(Matrix4x4.identity, 0.22f, 0.7f, 8);
                var coneMesh = cone.ToMesh("koni");
                var orange = Mats.Emissive(Mats.Hex("ff7a1a"), Mats.Hex("ff5a00"), 0.4f);
                for (int k = -2; k <= 2; k++)
                    Builders.Part("Koni", props.transform, coneMesh, orange, new Vector3(k * 1.6f, 0.02f, 0), Quaternion.identity, Layers.Default);
                var r = new System.Random(rnd.Next());
                var o1 = Builders.Person(props.transform, pos + new Vector3(2.5f, 0, 3f), 200f, r, Mats.Hex("1d3f8f"), true, Mats.Hex("15264f"));
                o1.gameObject.AddComponent<IdleNpc>().rig = o1;
                var o2 = Builders.Person(props.transform, pos + new Vector3(-2.5f, 0, -3f), 20f, r, Mats.Hex("1d3f8f"), true, Mats.Hex("15264f"));
                o2.gameObject.AddComponent<IdleNpc>().rig = o2;
                checkpointObjects.Add(props);
                return;
            }
        }

        void ClearCheckpoints()
        {
            foreach (var o in checkpointObjects)
            {
                if (o == null) continue;
                var car = o.GetComponent<PoliceCar>();
                if (car != null) cars.Remove(car);
                Destroy(o);
            }
            checkpointObjects.Clear();
            checkpoints.Clear();
        }

        /// <summary>Haritada göstermek için polis konumları.</summary>
        public IEnumerable<PoliceCar> Cars => cars;
        public IReadOnlyList<Vector3> Checkpoints => checkpoints;
    }
}
