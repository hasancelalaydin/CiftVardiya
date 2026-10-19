using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Cadde ağında sağ şeritten giden kinematik araç. Kavşaklarda rastgele döner,
    /// önünde engel varsa yavaşlar. Polis bunu genişletir.
    /// </summary>
    public class RoadVehicle : MonoBehaviour
    {
        public float cruiseSpeed = 9f;
        public float turnRate = 75f;
        public float speed;

        protected RoadGraph graph;
        protected Rigidbody rb;
        protected readonly List<Vector3> waypoints = new List<Vector3>();
        protected int prevNode = -1, curNode = -1;
        protected System.Random rnd;
        protected float desiredSpeed;
        readonly List<int> nb = new List<int>(4);
        static readonly RaycastHit[] hits = new RaycastHit[6];

        public virtual void Init(RoadGraph g, int startNode, int nextNode, System.Random r)
        {
            graph = g;
            rnd = r;
            rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 0.9f, 0);
            box.size = new Vector3(1.8f, 1.6f, 4.3f);

            prevNode = startNode;
            curNode = nextNode;
            var a = g.Pos(startNode);
            var b = g.Pos(nextNode);
            var start = RoadGraph.Lane(a, b, 0.3f);
            transform.position = start;
            transform.rotation = Quaternion.LookRotation(b - a);
            AddSegment(startNode, nextNode);
            waypoints.RemoveAt(0); // giriş noktası aracın arkasında kaldı
            speed = cruiseSpeed * 0.5f;
        }

        /// <summary>a→b parçasının şerit giriş ve çıkış noktaları.</summary>
        protected void AddSegment(int a, int b)
        {
            Vector3 pa = graph.Pos(a), pb = graph.Pos(b);
            var dir = (pb - pa).normalized;
            waypoints.Add(RoadGraph.Lane(pa, pb, 0) + dir * 9f);
            waypoints.Add(RoadGraph.Lane(pa, pb, 1) - dir * 9f);
        }

        protected virtual int ChooseNext(int from, int at)
        {
            graph.Neighbors(at, nb);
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
            Steer(waypoints[0], dt, cruiseSpeed);
            if (Flat(transform.position, waypoints[0]) < 3.5f) waypoints.RemoveAt(0);
        }

        protected void Steer(Vector3 target, float dt, float maxSpeed)
        {
            var to = target - transform.position;
            to.y = 0;
            float angle = Vector3.SignedAngle(transform.forward, to, Vector3.up);
            // keskin dönüşte yavaşla
            float cornerSlow = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(Mathf.Abs(angle) / 70f));
            desiredSpeed = maxSpeed * cornerSlow;

            float obstacle = ObstacleDistance();
            if (obstacle < 7f) desiredSpeed = 0f;
            else if (obstacle < 16f) desiredSpeed = Mathf.Min(desiredSpeed, (obstacle - 7f) * 1.2f);

            speed = Mathf.MoveTowards(speed, desiredSpeed, (desiredSpeed < speed ? 14f : 4f) * dt);
            float maxTurn = turnRate * Mathf.Clamp01(speed / 3f + 0.2f) * dt;
            var rot = Quaternion.Euler(0, Mathf.Clamp(angle, -maxTurn, maxTurn), 0) * transform.rotation;
            var pos = transform.position + rot * Vector3.forward * speed * dt;
            pos.y = 0;
            rb.MovePosition(pos);
            rb.MoveRotation(rot);
        }

        protected virtual float ObstacleDistance()
        {
            var origin = transform.position + Vector3.up * 0.9f + transform.forward * 2.3f;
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

    /// <summary>Şehirdeki sivil trafik.</summary>
    public class TrafficManager : MonoBehaviour
    {
        public int count = 24;
        readonly List<RoadVehicle> cars = new List<RoadVehicle>();

        static readonly Color[] CarColors =
        {
            Mats.Hex("c0392b"), Mats.Hex("2e86c1"), Mats.Hex("f1f1f1"), Mats.Hex("2c3e50"), Mats.Hex("7f8c8d"),
            Mats.Hex("27ae60"), Mats.Hex("8e44ad"), Mats.Hex("d35400"), Mats.Hex("16213e"), Mats.Hex("a8a8a8"), Mats.Hex("4a3b6b")
        };

        public void Init(CityData city, System.Random rnd)
        {
            var g = city.roads;
            var nb = new List<int>();
            for (int i = 0; i < count; i++)
            {
                int a = rnd.Next(g.Count);
                g.Neighbors(a, nb);
                int b = nb[rnd.Next(nb.Count)];
                var style = rnd.NextDouble() < 0.15 ? Builders.CarStyle.Taxi : rnd.NextDouble() < 0.15 ? Builders.CarStyle.Van : Builders.CarStyle.Sedan;
                Color c = style == Builders.CarStyle.Taxi ? Mats.Hex("f4c20d") : CarColors[rnd.Next(CarColors.Length)];
                var parts = Builders.Car(transform, c, style, Layers.Vehicle);
                parts.root.gameObject.layer = Layers.Vehicle;
                var v = parts.root.gameObject.AddComponent<RoadVehicle>();
                v.cruiseSpeed = (float)(7.5 + rnd.NextDouble() * 4);
                v.Init(g, a, b, new System.Random(rnd.Next()));
                cars.Add(v);
            }
        }
    }
}
