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

            if (gm.city.home != null && Flat(p, gm.city.home.position) < Mathf.Min(best, 4f))
            {
                best = Flat(p, gm.city.home.position);
                Set("(E) Eve gir", () => gm.menu.OpenHome());
            }
            GasPrompt(p, ref best);

            if (Flat(p, gm.player.transform.position) < 2.8f)
                Hint = hands != null ? "Paket elindeyken motora binemezsin" : "(F) Motora bin";
        }

        void Riding()
        {
            var p = gm.PlayerPos;
            float best = 8f;
            GasPrompt(p, ref best);
            if (pending != null && gm.player.SpeedKmh > 15f) Set("Yavaşla...", null);

            bool nearStop = gm.city.home != null && Flat(p, gm.city.home.position) < 12f;
            foreach (var job in gm.jobs.active)
                if (Flat(p, job.Target.position) < 14f) nearStop = true;

            if (!gm.player.EngineOn) Hint = gm.player.Cranking ? "Marş basılıyor..." : "(Q) Marşa bas  ·  (F) Motordan in";
            else if (nearStop) Hint = gm.player.SpeedKmh > 6f ? "Dur ve (F) ile motordan in" : "(F) Motordan in";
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
            else GameEvents.RaiseNotice("Yakıt alacak paran yok!", NoticeType.Bad);
            AudioSynth.PlayUI(AudioSynth.Cash(), 0.3f);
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
        public IReadOnlyList<Vector3> Points => pts;

        GameManager gm;
        float timer;
        ServicePoint lastTarget;
        readonly List<Vector3> pts = new List<Vector3>();

        public void Init(GameManager g) => gm = g;

        void Update()
        {
            if (gm == null) return;
            var job = gm.jobs.Focus;
            Target = job?.Target;
            if (Target == null)
            {
                pts.Clear();
                return;
            }
            IsShady = job.IsShady;
            if (Target != lastTarget) timer = 0;
            lastTarget = Target;
            timer -= Time.deltaTime;
            var p = gm.PlayerPos;
            if (timer <= 0)
            {
                timer = 0.5f;
                Build(p, Target.position);
            }
            // bir sonraki dönüş noktası
            NextPoint = Target.position;
            for (int i = 1; i < pts.Count; i++)
            {
                if (Flat(pts[i], p) > 14f) { NextPoint = pts[i]; break; }
            }
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0;
            return Vector3.Distance(a, b);
        }

        void Build(Vector3 from, Vector3 to)
        {
            var g = gm.city.roads;
            pts.Clear();
            pts.Add(from);
            int a = g.Nearest(from), b = g.Nearest(to);
            var nodes = g.Path(a, b);
            // oyuncu zaten ilk iki düğüm arasındaki caddedeyse ilk düğümü atla
            if (nodes.Count >= 2 && Between(from, g.Pos(nodes[0]), g.Pos(nodes[1]))) nodes.RemoveAt(0);
            if (nodes.Count >= 2 && Between(to, g.Pos(nodes[nodes.Count - 2]), g.Pos(nodes[nodes.Count - 1]))) nodes.RemoveAt(nodes.Count - 1);
            var startRoad = g.NearestRoadPoint(from);
            if (Flat(startRoad, from) > 3f) pts.Add(startRoad);
            foreach (var n in nodes) pts.Add(g.Pos(n));
            pts.Add(g.NearestRoadPoint(to));
            pts.Add(to);

            float dist = 0;
            for (int i = 1; i < pts.Count; i++) dist += Flat(pts[i - 1], pts[i]);
            Distance = dist;
        }

        static bool Between(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            ab.y = 0;
            var ap = p - a;
            ap.y = 0;
            float t = Vector3.Dot(ap, ab) / Mathf.Max(0.01f, ab.sqrMagnitude);
            if (t < 0 || t > 1) return false;
            var closest = a + ab * t;
            closest.y = p.y;
            return Flat(closest, p) < 22f;
        }
    }
}
