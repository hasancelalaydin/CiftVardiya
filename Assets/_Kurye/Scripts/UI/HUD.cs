using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kurye
{
    /// <summary>Ekran göstergeleri: para/itibar, saat, aktif iş ve süre, hız/yakıt/boost, istem, bildirimler, polis.</summary>
    public class HUD : MonoBehaviour
    {
        GameManager gm;
        RectTransform canvasRt;
        CanvasGroup rootGroup;

        Text money, rep, level, clock, shiftLabel, speed, prompt, banner, hint;
        Image repFill, xpFill, fuelFill, boostFill;
        RectTransform jobPanel, promptPanel, policePanel, notices;
        Text jobTimer, jobTitle, jobTarget, policeText;
        Image jobArrow, suspicionFill, jobIcon;
        CanvasGroup bannerGroup;
        float bannerTime;
        Image[] wantedPips;

        class Toast { public RectTransform rt; public CanvasGroup cg; public float t; }
        readonly List<Toast> toasts = new List<Toast>();

        public void Build(GameManager g, Canvas canvas)
        {
            gm = g;
            canvasRt = (RectTransform)canvas.transform;
            rootGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            rootGroup.interactable = false;
            rootGroup.blocksRaycasts = false;
            var c = canvas.transform;

            // --- sol üst: para, itibar, seviye
            var tl = UIKit.Image(c, "SolUst", UIKit.Panel, null, 18).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -24), new Vector2(380, 150));
            var coin = UIKit.Image(tl, "Para", Mats.Hex("f4c20d"), ProcTex.Circle(64));
            coin.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -14), new Vector2(46, 46));
            UIKit.Text(coin.transform, "TL", "TL", 18, Mats.Hex("4a3600"), TextAnchor.MiddleCenter, FontStyle.Bold, false).rectTransform.Fill();
            money = UIKit.Text(tl, "ParaYazi", "0 TL", 38, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            money.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(74, -10), new Vector2(300, 54));
            rep = UIKit.Text(tl, "Itibar", "İtibar", 20, UIKit.Muted);
            rep.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -70), new Vector2(150, 28));
            UIKit.Bar(tl, "ItibarBar", new Color(1, 1, 1, 0.12f), Mats.Hex("ffcc33"), out repFill).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(170, -78), new Vector2(190, 12));
            level = UIKit.Text(tl, "Seviye", "Seviye 1", 20, UIKit.Muted);
            level.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -106), new Vector2(150, 28));
            UIKit.Bar(tl, "XpBar", new Color(1, 1, 1, 0.12f), Mats.Hex("3fa9ff"), out xpFill).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(170, -114), new Vector2(190, 12));

            // --- sağ üst: saat
            var tr = UIKit.Image(c, "SagUst", UIKit.Panel, null, 18).rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -24), new Vector2(300, 104));
            clock = UIKit.Text(tr, "Saat", "07:30", 46, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            clock.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(280, 56));
            shiftLabel = UIKit.Text(tr, "Vardiya", "GÜN 1 · GÜNDÜZ", 20, Mats.Hex("ffd25a"), TextAnchor.MiddleCenter, FontStyle.Bold);
            shiftLabel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -64), new Vector2(280, 30));

            notices = UIKit.Rect(c, "Bildirimler").Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -142), new Vector2(440, 400));

            // --- üst orta: aktif iş
            var jp = UIKit.Image(c, "Is", UIKit.Panel, null, 18);
            jobPanel = jp.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(600, 112));
            jobIcon = UIKit.Image(jobPanel, "Ikon", UIKit.Accent, ProcTex.Circle(64));
            jobIcon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(78, 78));
            jobArrow = UIKit.Image(jobIcon.transform, "Ok", Color.white, ProcTex.Arrow(64));
            jobArrow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44));
            jobTimer = UIKit.Text(jobPanel, "Sure", "0:00", 40, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            jobTimer.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -6), new Vector2(150, 50));
            jobTitle = UIKit.Text(jobPanel, "Baslik", "", 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            jobTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(106, -10), new Vector2(340, 40));
            jobTarget = UIKit.Text(jobPanel, "Hedef", "", 20, UIKit.Muted);
            jobTarget.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(106, -54), new Vector2(480, 50));

            // --- polis
            var pp = UIKit.Image(c, "Polis", new Color(0.25f, 0.03f, 0.05f, 0.82f), null, 16);
            policePanel = pp.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -146), new Vector2(460, 70));
            policeText = UIKit.Text(policePanel, "Yazi", "ŞÜPHE", 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            policeText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -6), new Vector2(330, 32));
            UIKit.Bar(policePanel, "Bar", new Color(1, 1, 1, 0.15f), Mats.Hex("ff3b3b"), out suspicionFill).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(428, 14));
            wantedPips = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                wantedPips[i] = UIKit.Image(policePanel, "Pip", Color.white, null, 4);
                wantedPips[i].rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16 - i * 26, -12), new Vector2(20, 20));
            }

            // --- sağ alt: hız, yakıt, boost
            var br = UIKit.Image(c, "Hiz", UIKit.Panel, null, 18).rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-26, 26), new Vector2(330, 176));
            speed = UIKit.Text(br, "Hiz", "0", 76, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            speed.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-96, -4), new Vector2(220, 86));
            UIKit.Text(br, "Birim", "km/h", 24, UIKit.Muted, TextAnchor.MiddleLeft).rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -40), new Vector2(70, 30));
            UIKit.Text(br, "YakitL", "YAKIT", 17, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 52), new Vector2(80, 24));
            UIKit.Bar(br, "Yakit", new Color(1, 1, 1, 0.12f), Mats.Hex("ff9a1f"), out fuelFill).Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(100, 58), new Vector2(210, 12));
            UIKit.Text(br, "BoostL", "BOOST", 17, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 20), new Vector2(80, 24));
            UIKit.Bar(br, "Boost", new Color(1, 1, 1, 0.12f), Mats.Hex("33e0ff"), out boostFill).Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(100, 26), new Vector2(210, 12));

            // --- alt orta: etkileşim istemi
            var pr = UIKit.Image(c, "Istem", new Color(0, 0, 0, 0.7f), null, 14);
            promptPanel = pr.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(620, 58));
            prompt = UIKit.Text(promptPanel, "Yazi", "", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            prompt.rectTransform.Fill(10, 0, 10, 0);

            hint = UIKit.Text(c, "Ipucu", "W A S D sür/yürü  ·  Q marş  ·  F in/bin  ·  E etkileşim  ·  SHIFT boost/koş  ·  SPACE fren  ·  TAB telefon  ·  M harita  ·  V kamera  ·  ESC menü",
                17, new Color(1, 1, 1, 0.55f), TextAnchor.MiddleCenter);
            hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(1400, 26));

            // --- orta: büyük duyuru
            banner = UIKit.Text(c, "Duyuru", "", 66, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            banner.rectTransform.Place(new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 110));
            var outline = banner.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.7f);
            outline.effectDistance = new Vector2(3, -3);
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0;

            GameEvents.Notice += OnNotice;
            GameEvents.Banner += OnBanner;
        }

        void OnDestroy()
        {
            GameEvents.Notice -= OnNotice;
            GameEvents.Banner -= OnBanner;
        }

        void OnBanner(string text, Color color)
        {
            banner.text = text;
            banner.color = color;
            bannerTime = 3f;
        }

        void OnNotice(string text, NoticeType type)
        {
            Color stripe = type == NoticeType.Good ? UIKit.Good : type == NoticeType.Bad ? UIKit.Bad : type == NoticeType.Police ? Mats.Hex("3b6bff") : UIKit.Accent;
            var bg = UIKit.Image(notices, "Bildirim", UIKit.Panel, null, 12);
            var rt = bg.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, new Vector2(440, 58));
            var s = UIKit.Image(rt, "Serit", stripe, null, 4);
            s.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(6, 40));
            var t = UIKit.Text(rt, "Yazi", text, 20, Color.white);
            t.rectTransform.Fill(24, 4, 12, 4);
            var cg = bg.gameObject.AddComponent<CanvasGroup>();
            toasts.Insert(0, new Toast { rt = rt, cg = cg, t = 5f });
            while (toasts.Count > 5)
            {
                Destroy(toasts[toasts.Count - 1].rt.gameObject);
                toasts.RemoveAt(toasts.Count - 1);
            }
        }

        void Update()
        {
            if (gm == null) return;
            float udt = Time.unscaledDeltaTime;
            var p = gm.profile;
            bool menu = gm.menu != null && gm.menu.MainMenuOpen;
            rootGroup.alpha = menu ? 0f : 1f;
            if (menu) return;

            money.text = UIKit.Money(p.money);
            money.color = p.money < 0 ? UIKit.Bad : Color.white;
            rep.text = $"İtibar  %{Mathf.RoundToInt(p.reputation)}";
            UIKit.SetBar(repFill, p.reputation / 100f);
            level.text = p.skillPoints > 0 ? $"Seviye {p.level}  <color=#ffd25a>(+{p.skillPoints})</color>" : $"Seviye {p.level}";
            UIKit.SetBar(xpFill, p.xp / (float)PlayerProfile.XpToNext(p.level));

            clock.text = DayNightCycle.Clock(p.hour);
            bool night = gm.time.CurrentShift == Shift.Night;
            shiftLabel.text = $"GÜN {p.day}  ·  " + (night ? "GECE" : "GÜNDÜZ");
            shiftLabel.color = night ? Mats.Hex("b48cff") : Mats.Hex("ffd25a");

            speed.text = Mathf.RoundToInt(gm.PlayerSpeedKmh).ToString();
            speed.color = gm.player.Boosting ? Mats.Hex("33e0ff") : Color.white;
            float fuel = p.fuel / gm.mods.tankLiters;
            UIKit.SetBar(fuelFill, fuel);
            fuelFill.color = fuel < 0.2f && (Time.unscaledTime * 3f) % 2f < 1f ? UIKit.Bad : Mats.Hex("ff9a1f");
            UIKit.SetBar(boostFill, gm.player.boost / gm.player.BoostCapacity);

            UpdateJob();
            UpdatePolice();

            // istem (E) + ipucu (F / Q)
            var pr = gm.interact.Prompt;
            var hi = gm.interact.Hint;
            bool hasPr = !string.IsNullOrEmpty(pr), hasHi = !string.IsNullOrEmpty(hi);
            promptPanel.gameObject.SetActive(hasPr || hasHi);
            if (hasPr || hasHi)
            {
                string main = hasPr ? (gm.interact.PromptBlocked ? $"<color=#ffffffaa>{pr}</color>" : pr) : "";
                string sub = hasHi ? $"<size=21><color=#ffd25a>{hi}</color></size>" : "";
                prompt.text = hasPr && hasHi ? main + "\n" + sub : main + sub;
                promptPanel.sizeDelta = new Vector2(640, hasPr && hasHi ? 92 : 58);
            }

            // bildirimler
            float y = 0;
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                var t = toasts[i];
                t.t -= udt;
                if (t.t <= 0)
                {
                    Destroy(t.rt.gameObject);
                    toasts.RemoveAt(i);
                }
            }
            foreach (var t in toasts)
            {
                t.cg.alpha = Mathf.Clamp01(t.t / 0.6f);
                t.rt.anchoredPosition = Vector2.Lerp(t.rt.anchoredPosition, new Vector2(0, -y), udt * 12f);
                y += 64;
            }

            if (bannerTime > 0)
            {
                bannerTime -= udt;
                bannerGroup.alpha = Mathf.Clamp01(Mathf.Min(bannerTime / 0.5f, (3f - bannerTime) / 0.3f));
            }
            else bannerGroup.alpha = 0;
        }

        void UpdateJob()
        {
            var job = gm.jobs.Focus;
            jobPanel.gameObject.SetActive(job != null);
            if (job == null) return;
            var color = job.IsShady ? (job.stage == JobStage.ToPickup ? UIKit.Shady : Mats.Hex("ff3b5c"))
                                    : (job.stage == JobStage.ToPickup ? UIKit.Accent : UIKit.Good);
            jobIcon.color = color;
            jobTimer.text = DeliveryJob.Time(job.timeLeft);
            jobTimer.color = job.timeLeft < 0 ? UIKit.Bad : job.timeLeft < 20f && (Time.unscaledTime * 2f) % 2f < 1f ? Mats.Hex("ffcc33") : Color.white;
            string name = job.stage == JobStage.ToPickup ? job.pickup.name : (job.IsShady ? (job.dropoff.name ?? job.client) : job.client);
            jobTitle.text = job.StageText + ":  " + name;
            int dist = Mathf.RoundToInt(gm.gps.Distance);
            string extra = gm.jobs.active.Count > 1 ? $"   (+{gm.jobs.active.Count - 1} iş)" : "";
            string cond = job.stage == JobStage.ToDropoff && !job.IsShady ? $"   ·   Paket %{Mathf.RoundToInt(job.condition)}" : "";
            jobTarget.text = $"{job.Target.Address}   ·   {dist} m{cond}{extra}";

            // ok: bir sonraki dönüş noktasına, kameraya göre
            var cam = gm.camRig.transform;
            var to = gm.gps.NextPoint - gm.PlayerPos;
            to.y = 0;
            float camYaw = cam.eulerAngles.y;
            float targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            jobArrow.rectTransform.localRotation = Quaternion.Euler(0, 0, -(targetYaw - camYaw));
        }

        void UpdatePolice()
        {
            var pol = gm.police;
            bool show = pol.Chasing || pol.Suspicion > 0.5f;
            policePanel.gameObject.SetActive(show);
            if (!show) return;
            if (pol.Chasing)
            {
                float left = Mathf.Max(0, pol.EscapeTime - pol.LostSightTime);
                bool flash = (Time.unscaledTime * 3f) % 2f < 1f;
                policeText.text = pol.PlayerSeen ? "POLİS PEŞİNDE! Gözden kaybol!" : $"Gözden kayboldun... {left:0} sn";
                policeText.color = flash || !pol.PlayerSeen ? Color.white : Mats.Hex("ff8080");
                UIKit.SetBar(suspicionFill, pol.PlayerSeen ? 1f : 1f - pol.LostSightTime / pol.EscapeTime);
            }
            else
            {
                policeText.text = pol.PlayerSeen ? "ŞÜPHE ARTIYOR" : "Şüphe";
                policeText.color = Color.white;
                UIKit.SetBar(suspicionFill, pol.Suspicion / 100f);
            }
            for (int i = 0; i < 3; i++)
                wantedPips[i].color = pol.Chasing && pol.Wanted > i ? Mats.Hex("ff3b3b") : new Color(1, 1, 1, 0.18f);
        }
    }
}
