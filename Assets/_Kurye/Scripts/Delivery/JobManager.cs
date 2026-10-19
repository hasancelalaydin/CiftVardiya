using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Telefona düşen teklifler, kabul edilen işler, süre takibi, ödeme ve hedef işaretleri.
    /// Gündüz "Paketçi" (yemek), gece "Gölge" (kaçak paket) işleri üretir.
    /// </summary>
    public class JobManager : MonoBehaviour
    {
        public const int MaxFoodOffers = 4, MaxShadyOffers = 3;

        public readonly List<DeliveryJob> offers = new List<DeliveryJob>();
        public readonly List<DeliveryJob> active = new List<DeliveryJob>();

        GameManager gm;
        float offerTimer = 2f;
        readonly Dictionary<int, WorldMarker> markers = new Dictionary<int, WorldMarker>();
        readonly Dictionary<int, PersonRig> clients = new Dictionary<int, PersonRig>();
        readonly System.Random rnd = new System.Random();

        public bool CarryingShady => active.Exists(j => j.IsShady && j.stage == JobStage.ToDropoff);
        public int CarriedShadyRisk
        {
            get
            {
                int r = -1;
                foreach (var j in active) if (j.IsShady && j.stage == JobStage.ToDropoff) r = Mathf.Max(r, j.risk);
                return r;
            }
        }

        public void Init(GameManager g)
        {
            gm = g;
            GameEvents.ShiftChanged += OnShiftChanged;
            gm.player.Crashed += OnCrash;
        }

        void OnDestroy() => GameEvents.ShiftChanged -= OnShiftChanged;

        /// <summary>GPS'in yönlendireceği iş: hedefi oyuncuya en yakın aktif iş.</summary>
        public DeliveryJob Focus
        {
            get
            {
                DeliveryJob best = null;
                float bd = float.MaxValue;
                var p = gm.PlayerPos;
                foreach (var j in active)
                {
                    float d = (j.Target.position - p).sqrMagnitude;
                    if (d < bd) { bd = d; best = j; }
                }
                return best;
            }
        }

        void Update()
        {
            if (gm == null || Time.timeScale == 0) return;
            float dt = Time.deltaTime;
            bool changed = false;

            for (int i = offers.Count - 1; i >= 0; i--)
            {
                offers[i].offerTimeLeft -= dt;
                if (offers[i].offerTimeLeft <= 0) { offers.RemoveAt(i); changed = true; }
            }

            offerTimer -= dt;
            if (offerTimer <= 0)
            {
                offerTimer = gm.time.CurrentShift == Shift.Day ? Random.Range(9f, 18f) : Random.Range(14f, 24f);
                if (TryGenerate()) changed = true;
            }

            foreach (var job in active.ToArray())
            {
                job.timeLeft -= dt;
                if (job.IsShady && job.timeLeft < 0) Fail(job, $"{job.client}: \"Geç kaldın. Bu iş iptal.\"");
                else if (!job.IsShady && job.timeLeft < -job.timeLimit * 0.6f) Fail(job, $"{job.client} siparişi iptal etti (çok geç kaldın).");
            }

            UpdateClients();
            if (changed) GameEvents.RaiseJobsChanged();
        }

        public bool TryGenerate()
        {
            var shift = gm.time.CurrentShift;
            var pos = gm.PlayerPos;
            if (shift == Shift.Day)
            {
                if (offers.FindAll(o => !o.IsShady).Count >= MaxFoodOffers) return false;
                offers.Add(JobFactory.Food(gm.city, rnd, gm.mods, pos));
                if (!gm.phone.IsOpen) AudioSynth.PlayUI(AudioSynth.Ding(), 0.22f, 8f);
                return true;
            }
            if (!gm.profile.shadyUnlocked) return false;
            if (offers.FindAll(o => o.IsShady).Count >= MaxShadyOffers) return false;
            offers.Add(JobFactory.Shady(gm.city, rnd, gm.mods, pos));
            if (!gm.phone.IsOpen) AudioSynth.PlayUI(AudioSynth.Ding(), 0.22f, 8f);
            return true;
        }

        void OnShiftChanged(Shift s)
        {
            offers.RemoveAll(o => o.IsShady == (s == Shift.Day));
            offerTimer = 2f;
            GameEvents.RaiseJobsChanged();
        }

        public bool Accept(DeliveryJob job)
        {
            if (active.Count >= gm.mods.capacity)
            {
                GameEvents.RaiseNotice(gm.mods.capacity > 1 ? "Çantan dolu (en fazla 2 iş)." : "Aynı anda tek iş alabilirsin. (Beceri: Çift Paket)", NoticeType.Bad);
                return false;
            }
            offers.Remove(job);
            job.stage = JobStage.ToPickup;
            // kabulden itibaren süre: yaklaşma mesafesi değişmiş olabilir, yeniden hesapla
            float approach = Mathf.Abs(gm.PlayerPos.x - job.pickup.position.x) + Mathf.Abs(gm.PlayerPos.z - job.pickup.position.z);
            job.timeLimit = ((job.IsShady ? 45f : 30f) + (approach + job.routeLength) / (job.IsShady ? 8.5f : 8f)) * gm.mods.timeMul;
            job.timeLeft = job.timeLimit;
            active.Add(job);
            RefreshMarker(job);
            GameEvents.RaiseNotice(job.IsShady ? $"İş alındı: {job.pickup.name}" : $"Sipariş kabul edildi: {job.pickup.name}", NoticeType.Info);
            GameEvents.RaiseJobsChanged();
            return true;
        }

        public void Cancel(DeliveryJob job)
        {
            if (!active.Remove(job)) return;
            if (job.IsShady) gm.AddTrust(-4);
            else gm.AddRep(-3);
            job.carry = Carry.None;
            RefreshCarry();
            Cleanup(job);
            GameEvents.RaiseNotice("İş iptal edildi.", NoticeType.Bad);
            GameEvents.RaiseJobsChanged();
        }

        /// <summary>Kuryenin elindeki paket (en fazla bir tane).</summary>
        public DeliveryJob HandsJob => active.Find(j => j.carry == Carry.Hands);

        /// <summary>Sepetteki paketlerden, hedefi oyuncuya en yakın olanı.</summary>
        public DeliveryJob NearestBoxJob
        {
            get
            {
                DeliveryJob best = null;
                float bd = float.MaxValue;
                foreach (var j in active)
                {
                    if (j.carry != Carry.Box) continue;
                    float d = (j.dropoff.position - gm.PlayerPos).sqrMagnitude;
                    if (d < bd) { bd = d; best = j; }
                }
                return best;
            }
        }

        /// <summary>Restoranda/depoda paketi eline al.</summary>
        public void Pickup(DeliveryJob job)
        {
            job.stage = JobStage.ToDropoff;
            job.carry = Carry.Hands;
            RefreshMarker(job);
            RefreshCarry();
            AudioSynth.PlayUI(AudioSynth.Ding(), 0.35f);
            GameEvents.RaiseNotice(job.IsShady ? $"Paket elinde. Motora dön, sepete koy." : $"Sipariş elinde: {job.item}. Motora dön, sepete koy.", NoticeType.Info);
            if (job.IsShady) GameEvents.RaiseNotice("Polise dikkat! Üstünde kaçak paket var.", NoticeType.Police);
            GameEvents.RaiseJobsChanged();
        }

        public void PutInBox(DeliveryJob job)
        {
            job.carry = Carry.Box;
            RefreshCarry();
            AudioSynth.PlayUI(AudioSynth.Latch(), 0.3f, 0.05f);
            GameEvents.RaiseNotice("Paket sepette. (F) ile motora bin.", NoticeType.Info);
            GameEvents.RaiseJobsChanged();
        }

        public void TakeFromBox(DeliveryJob job)
        {
            job.carry = Carry.Hands;
            RefreshCarry();
            AudioSynth.PlayUI(AudioSynth.Latch(), 0.3f, 0.05f);
            GameEvents.RaiseJobsChanged();
        }

        /// <summary>Sepetteki ve eldeki paket görsellerini güncel duruma getirir.</summary>
        public void RefreshCarry()
        {
            gm.player.SetPackageVisible(active.Exists(j => j.carry == Carry.Box));
            gm.courier?.RefreshCarry();
        }

        public void Deliver(DeliveryJob job)
        {
            active.Remove(job);
            job.stage = JobStage.Done;
            job.carry = Carry.None;
            RefreshCarry();
            var p = gm.profile;
            var mods = gm.mods;

            if (job.IsShady)
            {
                int pay = job.pay;
                gm.AddMoney(pay, true);
                gm.AddTrust(4 + job.risk * 2);
                gm.AddXp(30 + job.risk * 12);
                p.deliveriesShady++;
                GameEvents.RaiseNotice($"Teslim edildi. +{pay} TL (nakit)", NoticeType.Good);
            }
            else
            {
                float timeFrac = Mathf.Clamp(job.timeLeft / job.timeLimit, -1f, 1f);
                float cond = job.condition / 100f;
                bool late = job.timeLeft < 0;
                int pay = Mathf.RoundToInt((late ? job.pay * 0.6f : job.pay) * (0.6f + 0.4f * cond));
                int tip = late ? 0 : Mathf.RoundToInt(job.pay * (0.08f + 0.35f * timeFrac) * cond * mods.tipMul * (0.5f + p.reputation / 100f));
                gm.AddMoney(pay + tip, false);
                float rep = late ? -4f : cond < 0.5f ? -2f : (1f + 2f * timeFrac) * mods.repGainMul;
                gm.AddRep(rep);
                gm.AddXp(18 + Mathf.RoundToInt(job.routeLength / 35f));
                p.deliveriesFood++;
                int stars = late ? 1 : cond < 0.5f ? 2 : timeFrac > 0.4f ? 5 : 4;
                GameEvents.RaiseNotice(tip > 0 ? $"Teslim edildi! +{pay} TL  +{tip} TL bahşiş" : $"Teslim edildi. +{pay} TL" + (late ? " (geç)" : ""), late ? NoticeType.Bad : NoticeType.Good);
                GameEvents.RaiseNotice($"{job.client} sana {stars}/5 puan verdi.", stars >= 4 ? NoticeType.Good : NoticeType.Bad);
            }
            AudioSynth.PlayUI(AudioSynth.Cash(), 0.4f);
            if (clients.TryGetValue(job.id, out var npc) && npc != null)
            {
                npc.SetWaving(true);
                Destroy(npc.gameObject, 4f);
            }
            clients.Remove(job.id);
            Cleanup(job, false);
            GameEvents.RaiseJobsChanged();
        }

        public void Fail(DeliveryJob job, string reason)
        {
            if (!active.Remove(job)) return;
            job.stage = JobStage.Failed;
            gm.profile.failedJobs++;
            if (job.IsShady) gm.AddTrust(-6);
            else gm.AddRep(-5);
            job.carry = Carry.None;
            RefreshCarry();
            Cleanup(job);
            AudioSynth.PlayUI(AudioSynth.Alert(), 0.35f, 1f);
            GameEvents.RaiseNotice(reason, NoticeType.Bad);
            GameEvents.RaiseJobsChanged();
        }

        /// <summary>Polise yakalanınca üstteki kaçak paketlere el konur.</summary>
        public void ConfiscateShady()
        {
            foreach (var j in active.ToArray())
                if (j.IsShady && j.stage == JobStage.ToDropoff)
                {
                    active.Remove(j);
                    j.stage = JobStage.Failed;
                    j.carry = Carry.None;
                    Cleanup(j);
                }
            RefreshCarry();
            GameEvents.RaiseJobsChanged();
        }

        void OnCrash(float impact)
        {
            bool any = false;
            foreach (var j in active)
            {
                if (j.carry != Carry.Box) continue;
                j.condition = Mathf.Max(0, j.condition - impact * 3.2f * gm.mods.damageMul);
                any = true;
            }
            if (any && impact > 4f)
            {
                var j = active.Find(x => x.carry == Carry.Box);
                if (j != null && !j.IsShady) GameEvents.RaiseNotice($"Paket hasar gördü! Durum: %{Mathf.RoundToInt(j.condition)}", NoticeType.Bad);
            }
        }

        void Cleanup(DeliveryJob job, bool removeClient = true)
        {
            if (markers.TryGetValue(job.id, out var m) && m != null) Destroy(m.gameObject);
            markers.Remove(job.id);
            if (removeClient && clients.TryGetValue(job.id, out var c) && c != null) Destroy(c.gameObject);
            if (removeClient) clients.Remove(job.id);
        }

        void RefreshMarker(DeliveryJob job)
        {
            if (markers.TryGetValue(job.id, out var old) && old != null) Destroy(old.gameObject);
            var t = job.Target;
            Color c = job.IsShady
                ? (job.stage == JobStage.ToPickup ? Mats.Hex("9b59ff") : Mats.Hex("ff3b5c"))
                : (job.stage == JobStage.ToPickup ? Mats.Hex("ff9a1f") : Mats.Hex("2ee676"));
            string text = job.stage == JobStage.ToPickup ? (job.pickup.name ?? "Alış") : (job.IsShady ? (job.dropoff.name ?? "Teslim") : job.client);
            markers[job.id] = WorldMarker.Create(transform, t.position, c, text);
        }

        void UpdateClients()
        {
            var p = gm.PlayerPos;
            foreach (var j in active)
            {
                if (j.stage != JobStage.ToDropoff || clients.ContainsKey(j.id)) continue;
                if ((j.dropoff.position - p).sqrMagnitude > 90f * 90f) continue;
                var pos = j.dropoff.position + j.dropoff.facing * 0.2f;
                float yaw = Mathf.Atan2(j.dropoff.facing.x, j.dropoff.facing.z) * Mathf.Rad2Deg;
                var rig = j.IsShady
                    ? Builders.Person(transform, pos, yaw, rnd, Mats.Hex("1d1f24"), true, Mats.Hex("15161a"))
                    : Builders.Person(transform, pos, yaw, rnd);
                clients[j.id] = rig;
            }
            foreach (var kv in clients)
            {
                if (kv.Value == null) continue;
                kv.Value.Idle(Time.deltaTime);
                var job = active.Find(x => x.id == kv.Key);
                if (job != null) kv.Value.SetWaving(!job.IsShady && (kv.Value.transform.position - p).sqrMagnitude < 25f * 25f);
            }
        }
    }
}
