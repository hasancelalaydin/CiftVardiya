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

        Text money, rep, level, clock, shiftLabel, speed, prompt, banner, hint, hungerText, energyText, healthText, basketText;
        Image repFill, xpFill, fuelFill, boostFill, hungerFill, energyFill, healthFill, fadeImg, drowsyImg;
        RectTransform jobPanel, promptPanel, policePanel, notices, speedPanel, basketPanel;
        float fadeTime, fadeDur;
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

            // --- ekran kararması (uykusuzluk) ve geçiş karartması (bayılma); en altta, panellerin arkasında
            drowsyImg = UIKit.Image(c, "Uyku", Color.black, null, 0);
            drowsyImg.rectTransform.Fill();
            drowsyImg.color = new Color(0, 0, 0, 0);

            // --- sol üst: para, itibar, seviye, tokluk, enerji
            var tl = UIKit.Image(c, "SolUst", UIKit.Panel, null, 18).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -24), new Vector2(380, 222));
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
            UIKit.Image(tl, "Ayrac", new Color(1, 1, 1, 0.08f), null, 0).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -140), new Vector2(344, 2));
            UIKit.Icon(tl, Icons.Food(), Mats.Hex("ffb14a"), 24, new Vector2(30, -166), new Vector2(0, 1));
            hungerText = UIKit.Text(tl, "Tokluk", "Tokluk", 20, UIKit.Soft);
            hungerText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -152), new Vector2(120, 28));
            UIKit.Bar(tl, "TokBar", new Color(1, 1, 1, 0.12f), Mats.Hex("ffb14a"), out hungerFill).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(170, -160), new Vector2(190, 12));
            UIKit.Icon(tl, Icons.Moon(), Mats.Hex("8fb6ff"), 24, new Vector2(30, -198), new Vector2(0, 1));
            energyText = UIKit.Text(tl, "Enerji", "Enerji", 20, UIKit.Soft);
            energyText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -184), new Vector2(120, 28));
            UIKit.Bar(tl, "EnerjiBar", new Color(1, 1, 1, 0.12f), Mats.Hex("8fb6ff"), out energyFill).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(170, -192), new Vector2(190, 12));

            // --- sağ üst: saat
            var tr = UIKit.Image(c, "SagUst", UIKit.Panel, null, 18).rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -24), new Vector2(300, 104));
            clock = UIKit.Text(tr, "Saat", "07:30", 46, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            clock.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(280, 56));
            shiftLabel = UIKit.Text(tr, "Vardiya", "GÜN 1 · GÜNDÜZ", 20, Mats.Hex("ffd25a"), TextAnchor.MiddleCenter, FontStyle.Bold);
            shiftLabel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -64), new Vector2(280, 30));

            notices = UIKit.Rect(c, "Bildirimler").Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -142), new Vector2(440, 400));

            // --- üst orta: aktif iş
            var jp = UIKit.Image(c, "Is", UIKit.Panel, null, 18);
            jobPanel = jp.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(680, 112));
            jobIcon = UIKit.Image(jobPanel, "Ikon", UIKit.Accent, ProcTex.Circle(64));
            jobIcon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(78, 78));
            jobArrow = UIKit.Image(jobIcon.transform, "Ok", Color.white, ProcTex.Arrow(64));
            jobArrow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44));
            jobTimer = UIKit.Text(jobPanel, "Sure", "0:00", 40, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            jobTimer.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -6), new Vector2(130, 50));
            // uzun restoran/müşteri adları alt satıra taşıp adresin üstüne binmesin: tek satıra sığacak kadar küçülür
            jobTitle = UIKit.Text(jobPanel, "Baslik", "", 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            jobTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(106, -10), new Vector2(424, 36));
            jobTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            jobTitle.resizeTextForBestFit = true;
            jobTitle.resizeTextMinSize = 15;
            jobTitle.resizeTextMaxSize = 24;
            jobTarget = UIKit.Text(jobPanel, "Hedef", "", 20, UIKit.Muted);
            jobTarget.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(106, -52), new Vector2(560, 52));

            // --- polis
            var pp = UIKit.Image(c, "Polis", new Color(0.25f, 0.03f, 0.05f, 0.82f), null, 16);
            policePanel = pp.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -146), new Vector2(560, 70));
            policeText = UIKit.Text(policePanel, "Yazi", "ŞÜPHE", 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            policeText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -6), new Vector2(430, 32));
            UIKit.Bar(policePanel, "Bar", new Color(1, 1, 1, 0.15f), Mats.Hex("ff3b3b"), out suspicionFill).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(528, 14));
            wantedPips = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                wantedPips[i] = UIKit.Image(policePanel, "Pip", Color.white, null, 4);
                wantedPips[i].rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16 - i * 26, -12), new Vector2(20, 20));
            }

            // --- sağ alt: hız, yakıt, nitro, motor sağlığı (yürürken gizli)
            var br = UIKit.Image(c, "Hiz", UIKit.Panel, null, 18).rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-26, 26), new Vector2(330, 208));
            speedPanel = br;
            speed = UIKit.Text(br, "Hiz", "0", 76, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            speed.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-96, -4), new Vector2(220, 86));
            UIKit.Text(br, "Birim", "km/h", 24, UIKit.Soft, TextAnchor.MiddleLeft).rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -40), new Vector2(70, 30));
            void Row(float y, Sprite icon, Color col, string label, out Image fill, out Text text)
            {
                UIKit.Icon(br, icon, col, 20, new Vector2(26, y + 6), new Vector2(0, 0));
                text = UIKit.Text(br, label, label, 16, UIKit.Soft, TextAnchor.MiddleLeft, FontStyle.Bold);
                text.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(42, y - 6), new Vector2(80, 24));
                UIKit.Bar(br, label + "Bar", new Color(1, 1, 1, 0.12f), col, out fill).Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(118, y), new Vector2(192, 12));
            }
            Row(86, Icons.Fuel(), Mats.Hex("ff9a1f"), "YAKIT", out fuelFill, out _);
            Row(54, Icons.Bolt(), Mats.Hex("33e0ff"), "NİTRO", out boostFill, out _);
            Row(22, Icons.Wrench(), Mats.Hex("7ee08a"), "MOTOR", out healthFill, out healthText);

            // --- markette sepet
            var bp = UIKit.Image(c, "Sepet", UIKit.Panel, null, 14);
            basketPanel = bp.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 352), new Vector2(330, 56));
            UIKit.Icon(basketPanel, Icons.Basket(), UIKit.Accent, 30, new Vector2(30, 0), new Vector2(0, 0.5f));
            basketText = UIKit.Text(basketPanel, "Yazi", "", 21, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            basketText.rectTransform.Fill(56, 0, 10, 0);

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

            fadeImg = UIKit.Image(c, "Karartma", Color.black, null, 0);
            fadeImg.rectTransform.Fill();
            fadeImg.color = new Color(0, 0, 0, 0);
            banner.transform.SetAsLastSibling();

            GameEvents.Notice += OnNotice;
            GameEvents.Banner += OnBanner;
        }

        /// <summary>Ekranı siyaha karartıp yavaşça açar (bayılma, uyanma).</summary>
        public void Fade(float duration)
        {
            fadeDur = Mathf.Max(0.1f, duration);
            fadeTime = fadeDur;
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

            bool blink = (Time.unscaledTime * 3f) % 2f < 1f;
            hungerText.text = $"Tokluk %{Mathf.RoundToInt(p.hunger)}";
            UIKit.SetBar(hungerFill, p.hunger / 100f);
            hungerFill.color = p.hunger < 15f && blink ? UIKit.Bad : Mats.Hex("ffb14a");
            energyText.text = $"Enerji %{Mathf.RoundToInt(p.energy)}";
            UIKit.SetBar(energyFill, p.energy / 100f);
            energyFill.color = p.energy < 15f && blink ? UIKit.Bad : Mats.Hex("8fb6ff");

            // hız paneli sadece motordayken
            speedPanel.gameObject.SetActive(!gm.OnFoot);
            speed.text = Mathf.RoundToInt(gm.PlayerSpeedKmh).ToString();
            speed.color = gm.player.Boosting ? Mats.Hex("33e0ff") : Color.white;
            float fuel = p.fuel / gm.mods.tankLiters;
            UIKit.SetBar(fuelFill, fuel);
            fuelFill.color = fuel < 0.2f && blink ? UIKit.Bad : Mats.Hex("ff9a1f");
            UIKit.SetBar(boostFill, gm.player.boost / gm.player.BoostCapacity);
            float hp = p.scooterHealth / 100f;
            UIKit.SetBar(healthFill, hp);
            healthFill.color = hp < 0.3f ? (blink ? UIKit.Bad : Mats.Hex("ff9a5a")) : Color.Lerp(Mats.Hex("ffcc33"), Mats.Hex("7ee08a"), (hp - 0.3f) / 0.7f);
            healthText.text = $"%{Mathf.CeilToInt(p.scooterHealth)}";

            // sepet (markette)
            int bc = gm.market != null ? gm.market.basket.Count : 0;
            basketPanel.gameObject.SetActive(bc > 0);
            if (bc > 0) basketText.text = $"Sepet: {bc} ürün  ·  {gm.market.BasketTotal} TL";

            // uyku bastırması ve karartma
            drowsyImg.color = new Color(0, 0, 0, gm.needs != null ? gm.needs.Drowsy * 0.85f : 0f);
            if (fadeTime > 0)
            {
                fadeTime -= udt;
                fadeImg.color = new Color(0, 0, 0, Mathf.Clamp01(fadeTime / fadeDur * 1.4f));
            }
            else fadeImg.color = new Color(0, 0, 0, 0);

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

            // bildirimler (telefon açıkken telefonun soluna kayar, arkasında kalmasın)
            notices.anchoredPosition = new Vector2(gm.phone != null && gm.phone.IsOpen ? -476 : -26, -142);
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
            bool waypoint = job == null && gm.Waypoint != null && gm.gps.HasRoute;
            jobPanel.gameObject.SetActive(job != null || waypoint);
            if (job == null && !waypoint) return;
            int dist = Mathf.RoundToInt(gm.gps.Distance);
            if (waypoint)
            {
                // haritada koyulan işaret
                jobIcon.color = Mats.Hex("ffd43b");
                jobTimer.text = "";
                jobTitle.text = "İşaret:  haritadaki nokta";
                jobTarget.text = $"{dist} m  ·  kaldırmak için haritada sağ tık";
            }
            else
            {
                var color = job.IsShady ? (job.stage == JobStage.ToPickup ? UIKit.Shady : Mats.Hex("ff3b5c"))
                                        : (job.stage == JobStage.ToPickup ? UIKit.Accent : UIKit.Good);
                jobIcon.color = color;
                jobTimer.text = DeliveryJob.Time(job.timeLeft);
                jobTimer.color = job.timeLeft < 0 ? UIKit.Bad : job.timeLeft < 20f && (Time.unscaledTime * 2f) % 2f < 1f ? Mats.Hex("ffcc33") : Color.white;
                string name = job.stage == JobStage.ToPickup ? job.pickup.name : (job.IsShady ? (job.dropoff.name ?? job.client) : job.client);
                jobTitle.text = job.StageText + ":  " + name;
                string extra = gm.jobs.active.Count > 1 ? $"   (+{gm.jobs.active.Count - 1} iş)" : "";
                string cond = job.stage == JobStage.ToDropoff && !job.IsShady ? $"  ·  Paket %{Mathf.RoundToInt(job.condition)}" : "";
                jobTarget.text = $"{job.Target.Address}  ·  {dist} m{cond}{extra}";
            }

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
