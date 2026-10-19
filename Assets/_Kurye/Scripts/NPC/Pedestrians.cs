using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>Kaldırımda blok etrafında yürüyen yaya. Ara sıra durur; hızlı gelen motordan kaçar.</summary>
    public class Pedestrian : MonoBehaviour
    {
        public PersonRig rig;
        Vector3[] loop;
        int idx;
        int dir;
        float speed, pause, lateral;

        public void Init(Vector3[] l, System.Random rnd)
        {
            loop = l;
            idx = rnd.Next(4);
            dir = rnd.Next(2) == 0 ? 1 : -1;
            speed = 1.1f + (float)rnd.NextDouble() * 0.6f;
            lateral = ((float)rnd.NextDouble() - 0.5f) * 2.2f;
            var a = loop[idx];
            var b = loop[(idx + dir + 4) % 4];
            transform.position = Vector3.Lerp(a, b, (float)rnd.NextDouble()) + Offset(a, b);
            idx = (idx + dir + 4) % 4;
        }

        Vector3 Offset(Vector3 a, Vector3 b)
        {
            var d = (b - a).normalized;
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
                    transform.position += away.normalized * 4f * dt;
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
            var prev = loop[(idx - dir + 4) % 4];
            var target = loop[idx] + Offset(prev, loop[idx]);
            var to = target - transform.position;
            to.y = 0;
            if (to.magnitude < 0.6f)
            {
                idx = (idx + dir + 4) % 4;
                if (Random.value < 0.25f) pause = Random.Range(1.5f, 5f);
                return;
            }
            var step = to.normalized * speed * dt;
            transform.position += step;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 6f);
            rig.Walk(speed, dt);
        }
    }

    public class PedestrianManager : MonoBehaviour
    {
        public int count = 60;
        readonly List<Pedestrian> peds = new List<Pedestrian>();

        public void Init(CityData city, System.Random rnd)
        {
            // kalabalık çarşıda, sanayi/limanda az
            var weighted = new List<int>();
            for (int i = 0; i < city.sidewalkLoops.Count; i++)
            {
                var z = city.sidewalkLoopZones[i];
                int w = z == Zone.Carsi ? 5 : z == Zone.Park ? 3 : z == Zone.Sanayi || z == Zone.Liman ? 0 : 1;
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
            GameEvents.ShiftChanged += OnShift;
        }

        void OnDestroy() => GameEvents.ShiftChanged -= OnShift;

        public void OnShift(Shift s)
        {
            // gece sokaklar tenhalaşır
            for (int i = 0; i < peds.Count; i++)
                peds[i].gameObject.SetActive(s == Shift.Day || i % 3 == 0);
        }
    }
}
