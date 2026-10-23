using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Yol ağında sağ şeritten giden kinematik araç. Kavşaklarda rastgele döner, kırmızı ışıkta stop çizgisinde
    /// durur, önünde engel varsa yavaşlar; yokuşta araziye oturur. Sivil araçlar ara sokaklara girmez. Polis bunu genişletir.
    /// </summary>
    public class RoadVehicle : MonoBehaviour
    {
        public float cruiseSpeed = 9f;
        public float turnRate = 75f;
        public float speed;
        public float length = 4.2f;
        /// <summary>0: boya göre (büyük araç 2.4 x 3 m, otomobil 1.8 x 1.6 m).</summary>
        public float width, height;

        protected RoadGraph graph;
        protected Rigidbody rb;
        protected readonly List<Vector3> waypoints = new List<Vector3>();
        /// <summary>Yol noktasının ait olduğu kavşak (stop çizgisi) ya da -1.</summary>
        protected readonly List<int> waypointNode = new List<int>();
        protected int prevNode = -1, curNode = -1;
        protected System.Random rnd;
        protected float desiredSpeed;
        /// <summary>
        /// Açıkken araç bina/duvar/direğin içine giremez: bir sonraki konum katı bir şeye değiyorsa durur
        /// (<see cref="SolidBlocked"/>). Kinematik gövde çarpışmadan geçtiği için kovalayan polis binalardan geçiyordu.
        /// </summary>
        protected bool solidGuard;
        public bool SolidBlocked { get; private set; }
        readonly List<int> nb = new List<int>(6);
        static readonly RaycastHit[] hits = new RaycastHit[6];

        public virtual void Init(RoadGraph g, int startNode, int nextNode, System.Random r)
        {
            graph = g;
            rnd = r;
            rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var box = gameObject.AddComponent<BoxCollider>();
            float h = height > 0f ? height : length > 6f ? 3f : 1.6f;
            float w = width > 0f ? width : length > 6f ? 2.4f : 1.8f;
            box.center = new Vector3(0, 0.1f + h / 2, 0);
            box.size = new Vector3(w, h, length + 0.1f);

            prevNode = startNode;
            curNode = nextNode;
            var a = g.Pos(startNode);
            var b = g.Pos(nextNode);
            var start = RoadGraph.Lane(a, b, 0.3f);
            transform.position = CityTerrain.OnGround(start);
            var d = b - a;
            d.y = 0;
            transform.rotation = Quaternion.LookRotation(d);
            AddSegment(startNode, nextNode);
            RemoveFirst(); // giriş noktası aracın arkasında kaldı
            speed = cruiseSpeed * 0.5f;
        }

        protected void ClearWaypoints()
        {
            waypoints.Clear();
            waypointNode.Clear();
        }

        protected void AddWaypoint(Vector3 p, int node = -1)
        {
            waypoints.Add(p);
            waypointNode.Add(node);
        }

        protected void RemoveFirst()
        {
            if (waypoints.Count == 0) return;
            waypoints.RemoveAt(0);
            waypointNode.RemoveAt(0);
        }

        /// <summary>a→b parçasının şerit giriş ve çıkış (stop çizgisi) noktaları.</summary>
        protected void AddSegment(int a, int b)
        {
            Vector3 pa = graph.Pos(a), pb = graph.Pos(b);
            var dir = pb - pa;
            dir.y = 0;
            dir.Normalize();
            // T kavşağında (ara sokak ağzı) cadde kesilmez: giriş/çıkış noktası kavşağa yakın
            float inset = graph.IsGrid(a) ? 9f : 2f, outset = graph.IsGrid(b) ? 9f : 2f;
            AddWaypoint(RoadGraph.Lane(pa, pb, 0) + dir * inset);
            AddWaypoint(RoadGraph.Lane(pa, pb, 1) - dir * outset, graph.IsGrid(b) ? b : -1);
        }

        protected virtual int ChooseNext(int from, int at)
        {
            graph.Neighbors(at, nb, true);
            if (nb.Count > 1) nb.Remove(from);
            return nb[rnd.Next(nb.Count)];
        }

        protected virtual void FixedUpdate()
        {
            if (graph == null) return;
            float dt = Time.fixedDeltaTime;
            if (waypoints.Count < 3)
            {
                int next = ChooseNext(prevNode, curNode);
                AddSegment(curNode, next);
                prevNode = curNode;
                curNode = next;
            }
            float maxSpeed = cruiseSpeed;
            // trafik ışığı: sıradaki nokta bir kavşağın stop çizgisiyse ve ışık kırmızıysa orada dur
            int node = waypointNode[0];
            if (node >= 0 && TrafficSignals.I != null)
            {
                float d = Flat(transform.position, waypoints[0]);
                if (d < 32f && !TrafficSignals.I.CanGo(node, transform.forward, d))
                    maxSpeed = Mathf.Clamp((d - 1.2f) * 1.1f, 0f, cruiseSpeed);
            }
            Steer(waypoints[0], dt, maxSpeed);
            if (Flat(transform.position, waypoints[0]) < 3.5f) RemoveFirst();
        }

        protected void Steer(Vector3 target, float dt, float maxSpeed)
        {
            var to = target - transform.position;
            to.y = 0;
            var fwd = transform.forward;
            fwd.y = 0;
            float angle = Vector3.SignedAngle(fwd, to, Vector3.up);
            // keskin dönüşte yavaşla
            float cornerSlow = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(Mathf.Abs(angle) / 70f));
            desiredSpeed = maxSpeed * cornerSlow;

            float obstacle = ObstacleDistance();
            if (obstacle < 7f) desiredSpeed = 0f;
            else if (obstacle < 16f) desiredSpeed = Mathf.Min(desiredSpeed, (obstacle - 7f) * 1.2f);

            speed = Mathf.MoveTowards(speed, desiredSpeed, (desiredSpeed < speed ? 14f : 4f) * dt);
            float maxTurn = turnRate * Mathf.Clamp01(speed / 3f + 0.2f) * dt;
            float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg + Mathf.Clamp(angle, -maxTurn, maxTurn);
            var flatRot = Quaternion.Euler(0, yaw, 0);
            var pos = transform.position + flatRot * Vector3.forward * speed * dt;
            SolidBlocked = false;
            if (solidGuard && speed > 0.05f)
            {
                // gövde yüksekliğinde (kaldırım/kasis değil, bina-duvar-direk) çakışma var mı
                var probe = pos + Vector3.up * 1.15f + flatRot * Vector3.forward * 0.3f;
                if (Physics.CheckBox(probe, new Vector3(0.85f, 0.5f, length / 2f), flatRot, 1 << Layers.Default, QueryTriggerInteraction.Ignore))
                {
                    SolidBlocked = true;
                    speed = 0f;
                    rb.MoveRotation(Quaternion.Euler(0, yaw, 0));
                    return;
                }
            }
            // yokuşta araziye otur, burun eğime uysun
            var f = flatRot * Vector3.forward;
            float half = length * 0.4f;
            float hF = CityTerrain.Height(pos + f * half), hB = CityTerrain.Height(pos - f * half);
            pos.y = (hF + hB) * 0.5f;
            float pitch = -Mathf.Atan2(hF - hB, half * 2f) * Mathf.Rad2Deg;
            rb.MovePosition(pos);
            rb.MoveRotation(Quaternion.Euler(pitch, yaw, 0));
        }

        protected virtual float ObstacleDistance()
        {
            var origin = transform.position + Vector3.up * 0.9f + transform.forward * (length / 2 + 0.2f);
            int mask = (1 << Layers.Vehicle) | (1 << Layers.Player);
            int n = Physics.RaycastNonAlloc(origin, transform.forward, hits, 18f, mask, QueryTriggerInteraction.Ignore);
            float best = 99f;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.transform.IsChildOf(transform)) continue;
                best = Mathf.Min(best, hits[i].distance);
            }
            return best;
        }

        protected static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0;
            return Vector3.Distance(a, b);
        }
    }

    /// <summary>Şehirdeki sivil trafik: otomobil, taksi, motosiklet, kurye motoru, kamyonet, pikap, dolmuş, otobüs, kamyon.</summary>
    public class TrafficManager : MonoBehaviour
    {
        public int count = 62;
        readonly List<RoadVehicle> cars = new List<RoadVehicle>();

        static readonly Color[] CarColors =
        {
            Mats.Hex("c0392b"), Mats.Hex("2e86c1"), Mats.Hex("f1f1f1"), Mats.Hex("2c3e50"), Mats.Hex("7f8c8d"),
            Mats.Hex("27ae60"), Mats.Hex("8e44ad"), Mats.Hex("d35400"), Mats.Hex("16213e"), Mats.Hex("a8a8a8"), Mats.Hex("4a3b6b")
        };

        /// <summary>
        /// Trafik karışımı: otomobil %30, taksi %12, motosiklet %8, kurye motoru %9, kamyonet %8, pikap %7,
        /// dolmuş %6, otobüs %6, kamyon %9 (toplam 62 araç).
        /// </summary>
        static Builders.CarStyle PickStyle(double r) =>
            r < 0.06 ? Builders.CarStyle.Bus : r < 0.15 ? Builders.CarStyle.Truck : r < 0.21 ? Builders.CarStyle.Minibus
            : r < 0.29 ? Builders.CarStyle.Van : r < 0.36 ? Builders.CarStyle.Pickup : r < 0.44 ? Builders.CarStyle.Motorbike
            : r < 0.53 ? Builders.CarStyle.CourierBike : r < 0.65 ? Builders.CarStyle.Taxi : Builders.CarStyle.Sedan;

        /// <summary>Diğer kurye firmalarının çanta/kask renkleri (Paketçi turuncusu yok).</summary>
        static readonly Color[] CourierColors =
        {
            Mats.Hex("d63031"), Mats.Hex("6c3ec1"), Mats.Hex("1f9e5a"), Mats.Hex("e84393"), Mats.Hex("f1c40f"), Mats.Hex("0984e3")
        };

        public void Init(CityData city, System.Random rnd)
        {
            var g = city.roads;
            var nb = new List<int>();
            for (int i = 0; i < count; i++)
            {
                int a = rnd.Next(g.Count);
                g.Neighbors(a, nb, true);
                if (nb.Count == 0) { i--; continue; }
                int b = nb[rnd.Next(nb.Count)];
                var style = PickStyle(rnd.NextDouble());
                Color c = style == Builders.CarStyle.Taxi ? Mats.Hex("f4c20d")
                    : style == Builders.CarStyle.Bus ? Mats.Hex("f2f2f2")
                    : style == Builders.CarStyle.Minibus ? Mats.Hex("f2c94c")
                    : style == Builders.CarStyle.CourierBike ? CourierColors[rnd.Next(CourierColors.Length)]
                    : CarColors[rnd.Next(CarColors.Length)];
                var parts = Builders.Car(transform, c, style, Layers.Vehicle);
                parts.root.gameObject.layer = Layers.Vehicle;
                var v = parts.root.gameObject.AddComponent<RoadVehicle>();
                v.length = Builders.CarLength(style);
                v.width = Builders.CarWidth(style);
                v.height = Builders.CarHeight(style);
                bool big = style == Builders.CarStyle.Bus || style == Builders.CarStyle.Truck || style == Builders.CarStyle.Minibus;
                bool bike = Builders.IsBike(style);
                v.cruiseSpeed = (float)(big ? 6.5 + rnd.NextDouble() * 2 : bike ? 9 + rnd.NextDouble() * 4 : 7.5 + rnd.NextDouble() * 4);
                v.turnRate = big ? 55f : bike ? 100f : 75f;
                v.Init(g, a, b, new System.Random(rnd.Next()));
                cars.Add(v);
            }
        }
    }

    /// <summary>
    /// Trafik ışıkları: kavşak köşelerinde direk + kol + kırmızı/sarı/yeşil lambalar. Doğu-batı ve kuzey-güney
    /// yönleri dönüşümlü yeşil yanar; kavşaklar dört faz grubuna ayrılır (hepsi aynı anda değişmez).
    /// Lambalar faz grubu başına paylaşılan malzemelerle yakılır (az draw call).
    /// </summary>
    public class TrafficSignals : MonoBehaviour
    {
        public static TrafficSignals I { get; private set; }
        const float Cycle = 24f, GreenX = 10f, YellowX = 2f, GreenZ = 10f; // X: 0-10 yeşil, 10-12 sarı, 12-24 kırmızı
        const int Groups = 4;

        readonly HashSet<int> nodes = new HashSet<int>();
        RoadGraph graph;
        // [grup, eksen, renk] -> malzeme (renk 0 kırmızı, 1 sarı, 2 yeşil)
        readonly Material[,,] lamps = new Material[Groups, 2, 3];
        static readonly Color[] LampOn = { new Color(4f, 0.25f, 0.15f), new Color(3.6f, 2.4f, 0.2f), new Color(0.3f, 3.4f, 0.8f) };
        static readonly Color[] LampOff = { new Color(0.12f, 0.02f, 0.02f), new Color(0.12f, 0.09f, 0.02f), new Color(0.02f, 0.1f, 0.04f) };

        public enum Signal { Red, Yellow, Green }

        void Awake() => I = this;
        void OnDestroy() { if (I == this) I = null; }

        int Group(int node) => node % Groups;

        public void Init(CityData city)
        {
            graph = city.roads;
            foreach (int n in city.signalNodes) nodes.Add(n);
            var batch = new BatchSet();
            var pole = Mats.Lit(Mats.Hex("2b2d31"), 0.4f, 0.4f);
            var housing = Mats.Lit(Mats.Hex("1d1f22"), 0.3f);
            var lampBuilders = new MeshBuilder[Groups, 2, 3];
            for (int g = 0; g < Groups; g++)
            for (int a = 0; a < 2; a++)
            for (int c = 0; c < 3; c++)
            {
                lamps[g, a, c] = Mats.NewEmissive(new Color(0.15f, 0.15f, 0.15f), LampOff[c]);
                lampBuilders[g, a, c] = new MeshBuilder();
            }
            var dirs = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            foreach (int n in nodes)
            {
                var p = graph.Pos(n);
                int g = Group(n);
                foreach (var d in dirs)
                {
                    // bu yönde gelen araçlar için: kavşaktan önce, sağ köşede direk; kol yolun üstüne uzanır
                    var right = new Vector3(d.z, 0, -d.x);
                    var basePos = p - d * 8.6f + right * 8.6f + Vector3.up * CityGenerator.SidewalkTop;
                    batch[pole].Cylinder(Matrix4x4.Translate(basePos + Vector3.up * 2.6f), 0.1f, 5.2f, 6);
                    var armMid = basePos + Vector3.up * 5.0f - right * 1.8f;
                    batch[pole].Box(Matrix4x4.TRS(armMid, Quaternion.LookRotation(right), Vector3.one), new Vector3(0.09f, 0.09f, 3.6f), Vector2.one);
                    var head = basePos + Vector3.up * 4.4f - right * 3.4f;
                    var rot = Quaternion.LookRotation(-d); // ön yüz gelen araca bakar
                    batch[housing].Box(Matrix4x4.TRS(head, rot, Vector3.one), new Vector3(0.36f, 1.05f, 0.3f), Vector2.one);
                    batch[housing].Box(Matrix4x4.TRS(head + Vector3.up * 0.65f, rot, Vector3.one), new Vector3(0.05f, 0.4f, 0.05f), Vector2.one);
                    // direğin üstünde de küçük bir kafa (yaya hizası)
                    batch[housing].Box(Matrix4x4.TRS(basePos + Vector3.up * 3.0f - d * 0.15f, rot, Vector3.one), new Vector3(0.28f, 0.8f, 0.24f), Vector2.one);
                    int axis = Mathf.Abs(d.x) > 0.5f ? 0 : 1;
                    for (int c = 0; c < 3; c++)
                    {
                        float yy = 0.33f - c * 0.33f;
                        var lp = head + Vector3.up * yy - d * 0.16f;
                        lampBuilders[g, axis, c].Cylinder(Matrix4x4.TRS(lp, rot * Quaternion.Euler(90, 0, 0), Vector3.one), 0.12f, 0.04f, 10);
                        var lp2 = basePos + Vector3.up * (3.0f + yy * 0.75f) - d * 0.28f;
                        lampBuilders[g, axis, c].Cylinder(Matrix4x4.TRS(lp2, rot * Quaternion.Euler(90, 0, 0), Vector3.one), 0.085f, 0.03f, 8);
                    }
                    var go = new GameObject("IsikDirek");
                    go.transform.SetParent(transform, false);
                    go.transform.position = basePos + Vector3.up * 2.6f;
                    go.AddComponent<BoxCollider>().size = new Vector3(0.25f, 5.2f, 0.25f);
                }
            }
            batch.Flush(transform, "TrafikIsiklari");
            for (int g = 0; g < Groups; g++)
            for (int a = 0; a < 2; a++)
            for (int c = 0; c < 3; c++)
            {
                if (lampBuilders[g, a, c].VertexCount == 0) continue;
                var go = new GameObject($"Lamba_{g}_{a}_{c}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = lampBuilders[g, a, c].ToMesh(go.name);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = lamps[g, a, c];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public Signal State(int node, int axis)
        {
            float t = Mathf.Repeat(Time.time + Group(node) * (Cycle / Groups), Cycle);
            if (axis == 0) return t < GreenX ? Signal.Green : t < GreenX + YellowX ? Signal.Yellow : Signal.Red;
            float tz = t - (GreenX + YellowX);
            return tz < 0 ? Signal.Red : tz < GreenZ ? Signal.Green : Signal.Yellow;
        }

        public bool IsSignal(int node) => nodes.Contains(node);

        /// <summary>Bu yönde gelen araç kavşağa girebilir mi? Sarıda durabilecek mesafedeyse durur.</summary>
        public bool CanGo(int node, Vector3 travelDir, float distToStopLine)
        {
            if (!nodes.Contains(node)) return true;
            int axis = Mathf.Abs(travelDir.x) > Mathf.Abs(travelDir.z) ? 0 : 1;
            var s = State(node, axis);
            if (s == Signal.Green) return true;
            if (s == Signal.Yellow) return distToStopLine < 8f;
            return distToStopLine < 0.8f;
        }

        void Update()
        {
            for (int g = 0; g < Groups; g++)
            {
                // grubun temsilci zamanı
                float t = Mathf.Repeat(Time.time + g * (Cycle / Groups), Cycle);
                for (int a = 0; a < 2; a++)
                {
                    Signal s;
                    if (a == 0) s = t < GreenX ? Signal.Green : t < GreenX + YellowX ? Signal.Yellow : Signal.Red;
                    else
                    {
                        float tz = t - (GreenX + YellowX);
                        s = tz < 0 ? Signal.Red : tz < GreenZ ? Signal.Green : Signal.Yellow;
                    }
                    for (int c = 0; c < 3; c++)
                    {
                        bool on = (int)s == c;
                        Mats.SetEmission(lamps[g, a, c], on ? LampOn[c] : LampOff[c]);
                    }
                }
            }
        }
    }
}
