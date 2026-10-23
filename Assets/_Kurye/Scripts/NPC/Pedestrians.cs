using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>Kaldırımda blok (veya blok parçası) etrafında yürüyen yaya. Ara sıra durur; hızlı gelen motordan kaçar.</summary>
    public class Pedestrian : MonoBehaviour
    {
        public PersonRig rig;
        Vector3[] loop;
        int idx;
        int dir;
        float speed, pause, lateral;

        int N => loop.Length;

        public void Init(Vector3[] l, System.Random rnd)
        {
            loop = l;
            idx = rnd.Next(N);
            dir = rnd.Next(2) == 0 ? 1 : -1;
            speed = 1.1f + (float)rnd.NextDouble() * 0.6f;
            lateral = ((float)rnd.NextDouble() - 0.5f) * 1.6f;
            var a = loop[idx];
            var b = loop[(idx + dir + N) % N];
            var p = Vector3.Lerp(a, b, (float)rnd.NextDouble()) + Offset(a, b);
            transform.position = Ground(p);
            idx = (idx + dir + N) % N;
        }

        static Vector3 Ground(Vector3 p) => new Vector3(p.x, CityTerrain.Height(p) + CityGenerator.SidewalkTop, p.z);

        Vector3 Offset(Vector3 a, Vector3 b)
        {
            var d = (b - a);
            d.y = 0;
            d.Normalize();
            return Vector3.Cross(Vector3.up, d) * lateral;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            var gm = GameManager.I;
            // hızlı yaklaşan motordan kenara çekil
            if (gm != null && gm.player != null && !gm.OnFoot)
            {
                var pp = gm.player.transform.position;
                var away = transform.position - pp;
                away.y = 0;
                if (away.sqrMagnitude < 9f && gm.player.SpeedKmh > 12f)
                {
                    transform.position = Ground(transform.position + away.normalized * 4f * dt);
                    rig.Walk(2f, dt);
                    return;
                }
            }

            if (pause > 0)
            {
                pause -= dt;
                rig.Idle(dt);
                return;
            }
            var prev = loop[(idx - dir + N) % N];
            var target = loop[idx] + Offset(prev, loop[idx]);
            var to = target - transform.position;
            to.y = 0;
            if (to.magnitude < 0.6f)
            {
                idx = (idx + dir + N) % N;
                if (Random.value < 0.25f) pause = Random.Range(1.5f, 5f);
                return;
            }
            transform.position = Ground(transform.position + to.normalized * speed * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 6f);
            rig.Walk(speed, dt);
        }
    }

    /// <summary>
    /// Yayalar. Kalabalık saate göre değişir: sabah ve öğlen orta, akşam (17-22) en kalabalık, gece yarısından
    /// sonra tenha. Çarşı ve parklar daha kalabalık; sanayi ve limanda yaya yok.
    /// </summary>
    public class PedestrianManager : MonoBehaviour
    {
        public int count = 120;
        readonly List<Pedestrian> peds = new List<Pedestrian>();
        float timer;
        int lastActive = -1;

        public void Init(CityData city, System.Random rnd)
        {
            var weighted = new List<int>();
            for (int i = 0; i < city.sidewalkLoops.Count; i++)
            {
                var z = city.sidewalkLoopZones[i];
                int w = z == Zone.Carsi ? 5 : z == Zone.Sahil ? 4 : z == Zone.Park ? 3 : z == Zone.Sanayi || z == Zone.Liman ? 0 : 1;
                for (int k = 0; k < w; k++) weighted.Add(i);
            }
            for (int i = 0; i < count; i++)
            {
                var loop = city.sidewalkLoops[weighted[rnd.Next(weighted.Count)]];
                var rig = Builders.Person(transform, Vector3.zero, 0, rnd);
                var p = rig.gameObject.AddComponent<Pedestrian>();
                p.rig = rig;
                p.Init(loop, rnd);
                peds.Add(p);
            }
        }

        /// <summary>Saate göre sokaktaki yaya oranı.</summary>
        public static float Density(float h)
        {
            if (h < 1f) return 0.45f;
            if (h < 5f) return 0.12f;
            if (h < 7f) return 0.3f;
            if (h < 10f) return 0.6f;
            if (h < 12f) return 0.5f;
            if (h < 14.5f) return 0.75f;
            if (h < 17f) return 0.6f;
            if (h < 22f) return 1.0f;
            return 0.7f;
        }

        public void OnShift(Shift s) => timer = 0;

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            timer -= Time.deltaTime;
            if (timer > 0) return;
            timer = 1.5f;
            int active = Mathf.RoundToInt(peds.Count * Density(gm.profile.hour));
            if (active == lastActive) return;
            lastActive = active;
            for (int i = 0; i < peds.Count; i++)
                peds[i].gameObject.SetActive(i < active);
        }
    }
}
