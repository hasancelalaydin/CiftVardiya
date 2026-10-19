using UnityEngine;
using UnityEngine.UI;

namespace Kurye
{
    /// <summary>
    /// Kuryenin telefonu (TAB). Gündüz "Paketçi" uygulamasından sipariş, gece "Gölge"den kaçak iş kabul edilir.
    /// Harita ve Beceriler büyük ekran açar.
    /// </summary>
    public class PhoneUI : MonoBehaviour
    {
        public enum Screen { Home, Paketci, Golge, Cuzdan, Mesajlar }

        public bool IsOpen { get; private set; }
        public int Unread { get; private set; }

        GameManager gm;
        Screen screen = Screen.Home;
        RectTransform phone, content;
        Image screenBg;
        Text statusTime, statusRight;
        float refreshTimer;
        bool dirty = true;
        // hız göstergesinin (sağ alt) üstünde durur
        const float W = 400, H = 730, Bottom = 216;

        public void Build(GameManager g, Canvas canvas)
        {
            gm = g;
            var bezel = UIKit.Image(canvas.transform, "Telefon", Mats.Hex("0d0e10"), null, 44);
            bezel.raycastTarget = true;
            phone = bezel.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(W + 80, Bottom), new Vector2(W, H));
            var frame = UIKit.Image(phone, "Kenar", Mats.Hex("2a2c31"), ProcTex.RoundedRect(44));
            frame.type = UnityEngine.UI.Image.Type.Sliced;
            frame.rectTransform.Fill(-3, -3, -3, -3);
            frame.transform.SetAsFirstSibling();
            screenBg = UIKit.Image(phone, "Ekran", Mats.Hex("1b2a3a"), null, 30);
            screenBg.rectTransform.Fill(12, 12, 12, 12);
            var scr = screenBg.rectTransform;

            // durum çubuğu
            statusTime = UIKit.Text(scr, "Saat", "07:30", 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            statusTime.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -6), new Vector2(120, 26));
            statusRight = UIKit.Text(scr, "Sinyal", "5G   %87", 16, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            statusRight.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -6), new Vector2(140, 26));
            UIKit.Image(scr, "Centik", Color.black, null, 10).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(110, 24));

            content = UIKit.Rect(scr, "Icerik").Fill(0, 38, 0, 58);

            // alt gezinme
            var homeBtn = UIKit.Button(scr, "", new Color(0.5f, 0.5f, 0.55f, 0.7f), Color.white, () => Show(Screen.Home), 18, 8);
            ((RectTransform)homeBtn.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(140, 14));
            var close = UIKit.Button(scr, "KAPAT", new Color(0.5f, 0.5f, 0.55f, 0.55f), Color.white, Close, 14, 8);
            ((RectTransform)close.transform).Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 12), new Vector2(80, 28));

            GameEvents.JobsChanged += MarkDirty;
            GameEvents.StatsChanged += MarkDirty;
            GameEvents.ShiftChanged += OnShift;
            GameEvents.MessageReceived += OnMessage;
        }

        void OnDestroy()
        {
            GameEvents.JobsChanged -= MarkDirty;
            GameEvents.StatsChanged -= MarkDirty;
            GameEvents.ShiftChanged -= OnShift;
            GameEvents.MessageReceived -= OnMessage;
        }

        void MarkDirty() => dirty = true;
        void OnShift(Shift s) => dirty = true;

        void OnMessage(PhoneMessage m)
        {
            Unread++;
            dirty = true;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open(screen == Screen.Home ? DefaultScreen() : screen);
        }

        Screen DefaultScreen()
        {
            if (Unread > 0) return Screen.Mesajlar;
            if (gm.time.CurrentShift == Shift.Night && gm.profile.shadyUnlocked) return Screen.Golge;
            return gm.time.CurrentShift == Shift.Day ? Screen.Paketci : Screen.Home;
        }

        public void Open(Screen s)
        {
            IsOpen = true;
            Show(s);
            AudioSynth.PlayUI(AudioSynth.Ding(), 0.15f);
        }

        public void Close() => IsOpen = false;

        public void Show(Screen s)
        {
            screen = s;
            if (s == Screen.Mesajlar) Unread = 0;
            dirty = true;
        }

        void Update()
        {
            if (gm == null) return;
            if (GameInput.PhonePressed && !gm.menu.IsModalOpen && !gm.menu.MainMenuOpen) Toggle();
            float target = IsOpen ? -36f : W + 80f;
            var pos = phone.anchoredPosition;
            pos.x = Mathf.Lerp(pos.x, target, Time.unscaledDeltaTime * 14f);
            phone.anchoredPosition = pos;
            phone.gameObject.SetActive(IsOpen || pos.x < W + 60f);
            if (!IsOpen) return;

            statusTime.text = DayNightCycle.Clock(gm.profile.hour);
            refreshTimer -= Time.unscaledDeltaTime;
            if (dirty || refreshTimer <= 0)
            {
                dirty = false;
                refreshTimer = 1f;
                Rebuild();
            }
        }

        // ------------------------------------------------------------------ ekranlar

        RectTransform currentList;
        Screen listScreen;

        void Rebuild()
        {
            // aynı ekran yenileniyorsa kaydırma konumunu koru
            float keepY = currentList != null && listScreen == screen ? currentList.anchoredPosition.y : 0f;
            currentList = null;
            UIKit.Clear(content);
            bool night = gm.time.CurrentShift == Shift.Night;
            switch (screen)
            {
                case Screen.Home: screenBg.color = night ? Mats.Hex("161328") : Mats.Hex("1f4f7a"); BuildHome(night); break;
                case Screen.Paketci: screenBg.color = Mats.Hex("f4f1ec"); BuildPaketci(night); break;
                case Screen.Golge: screenBg.color = Mats.Hex("0f0d14"); BuildGolge(night); break;
                case Screen.Cuzdan: screenBg.color = Mats.Hex("14202b"); BuildWallet(); break;
                case Screen.Mesajlar: screenBg.color = Mats.Hex("10221f"); BuildMessages(); break;
            }
            listScreen = screen;
            if (currentList != null) currentList.anchoredPosition = new Vector2(0, keepY);
            // açık renkli ekranda durum çubuğu koyu olsun
            var statusColor = screen == Screen.Paketci ? Mats.Hex("3a2a1a") : Color.white;
            statusTime.color = statusRight.color = statusColor;
        }

        void BuildHome(bool night)
        {
            var clock = UIKit.Text(content, "BuyukSaat", DayNightCycle.Clock(gm.profile.hour), 76, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            clock.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(380, 90));
            var date = UIKit.Text(content, "Tarih", $"Gün {gm.profile.day}  ·  {(night ? "Gece vardiyası" : "Gündüz vardiyası")}", 20, UIKit.Muted, TextAnchor.MiddleCenter);
            date.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(380, 30));

            var grid = UIKit.Rect(content, "Uygulamalar").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(360, 340));
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(104, 132);
            gl.spacing = new Vector2(14, 10);
            gl.childAlignment = TextAnchor.UpperCenter;

            App(grid, "Paketçi", "P", Mats.Hex("ff8a1f"), () => Show(Screen.Paketci), gm.time.CurrentShift == Shift.Day ? CountOffers(false) : 0);
            if (gm.profile.shadyUnlocked)
                App(grid, "Gölge", "G", Mats.Hex("4b2a7a"), () => Show(Screen.Golge), night ? CountOffers(true) : 0, !night);
            App(grid, "Harita", "H", Mats.Hex("2e9e57"), () => { Close(); gm.menu.OpenMap(); }, 0);
            App(grid, "Beceriler", "B", Mats.Hex("2e6fd6"), () => { Close(); gm.menu.OpenSkills(); }, gm.profile.skillPoints);
            App(grid, "Cüzdan", "TL", Mats.Hex("d4a017"), () => Show(Screen.Cuzdan), 0);
            App(grid, "Mesajlar", "M", Mats.Hex("17a589"), () => Show(Screen.Mesajlar), Unread);

            var tip = UIKit.Text(content, "Ipucu", night && gm.profile.shadyUnlocked
                    ? "Gece işleri iyi para ama polise dikkat."
                    : "Sipariş kabul et, restorandan al, müşteriye götür.", 17, UIKit.Muted, TextAnchor.MiddleCenter);
            tip.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(360, 50));
        }

        int CountOffers(bool shady) => gm.jobs.offers.FindAll(o => o.IsShady == shady).Count;

        void App(RectTransform grid, string name, string glyph, Color color, UnityEngine.Events.UnityAction onClick, int badge, bool locked = false)
        {
            var cell = UIKit.Rect(grid, "App_" + name);
            var icon = UIKit.Button(cell, glyph, color, Color.white, onClick, 40, 24);
            ((RectTransform)icon.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(92, 92));
            var label = UIKit.Text(cell, "Ad", name, 18, Color.white, TextAnchor.MiddleCenter);
            label.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(110, 28));
            if (locked)
            {
                var l = UIKit.Image(icon.transform, "Kilit", new Color(0, 0, 0, 0.55f), null, 24);
                l.rectTransform.Fill();
                UIKit.Text(l.transform, "Saat", "20:00", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform.Fill();
            }
            if (badge > 0)
            {
                var b = UIKit.Image(icon.transform, "Rozet", Mats.Hex("ff3b3b"), ProcTex.Circle(32));
                b.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-6, -6), new Vector2(30, 30));
                UIKit.Text(b.transform, "N", badge.ToString(), 16, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false).rectTransform.Fill();
            }
        }

        /// <summary>Başlık + kaydırılabilir liste alanı döndürür.</summary>
        RectTransform AppFrame(string title, string subtitle, Color headerColor, Color titleColor)
        {
            var header = UIKit.Image(content, "Baslik", headerColor, null, 0);
            header.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(W - 24, 76));
            UIKit.Text(header.transform, "Ad", title, 30, titleColor, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform.Fill(20, 8, 10, 0);
            UIKit.Text(header.transform, "Alt", subtitle, 16, new Color(titleColor.r, titleColor.g, titleColor.b, 0.75f), TextAnchor.LowerLeft).rectTransform.Fill(20, 0, 10, 8);

            var viewport = UIKit.Rect(content, "Gorunum").Fill(10, 84, 10, 4);
            viewport.gameObject.AddComponent<RectMask2D>();
            var list = UIKit.Rect(viewport, "Liste");
            list.anchorMin = new Vector2(0, 1);
            list.anchorMax = new Vector2(1, 1);
            list.pivot = new Vector2(0.5f, 1);
            list.offsetMin = list.offsetMax = Vector2.zero;
            UIKit.VList(list, 8);
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.content = list;
            sr.horizontal = false;
            sr.viewport = viewport;
            sr.scrollSensitivity = 30f;
            sr.movementType = ScrollRect.MovementType.Clamped;
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            currentList = list;
            return list;
        }

        Text Label(RectTransform list, string text, int size, Color color, float height, FontStyle style = FontStyle.Normal)
        {
            var t = UIKit.Text(list, "Etiket", text, size, color, TextAnchor.MiddleLeft, style, false);
            UIKit.Height(t, height);
            return t;
        }

        void BuildPaketci(bool night)
        {
            var list = AppFrame("Paketçi", "Kurye paneli  ·  " + gm.profile.deliveriesFood + " teslimat  ·  İtibar %" + Mathf.RoundToInt(gm.profile.reputation),
                Mats.Hex("ff8a1f"), Color.white);
            var dark = Mats.Hex("222222");
            foreach (var j in gm.jobs.active)
                if (!j.IsShady) ActiveCard(list, j, Color.white, dark, UIKit.Accent);
            if (night)
            {
                Label(list, "Gece servisi kapalı. Yeni siparişler 06:00'da.", 18, Mats.Hex("7a5a3a"), 60);
                return;
            }
            var offers = gm.jobs.offers.FindAll(o => !o.IsShady);
            Label(list, offers.Count > 0 ? $"YENİ SİPARİŞLER ({offers.Count})" : "Yeni sipariş bekleniyor...", 16, Mats.Hex("8a7a6a"), 30, FontStyle.Bold);
            foreach (var o in offers) OfferCard(list, o, Color.white, dark, Mats.Hex("1e9e50"), UIKit.Accent);
        }

        void BuildGolge(bool night)
        {
            var list = AppFrame("GÖLGE", night ? "şifreli bağlantı  ·  güven %" + Mathf.RoundToInt(gm.profile.shadowTrust) : "bağlantı yok",
                Mats.Hex("1c1428"), Mats.Hex("c9a6ff"));
            var light = Mats.Hex("e8e0f5");
            foreach (var j in gm.jobs.active)
                if (j.IsShady) ActiveCard(list, j, Mats.Hex("1d1828"), light, UIKit.Shady);
            if (!night)
            {
                Label(list, "Sistem gündüz kapalı. 20:00'de tekrar bağlan.", 18, Mats.Hex("8a7aa5"), 60);
                return;
            }
            var offers = gm.jobs.offers.FindAll(o => o.IsShady);
            Label(list, offers.Count > 0 ? $"AÇIK İŞLER ({offers.Count})" : "İş bekleniyor...", 16, Mats.Hex("8a7aa5"), 30, FontStyle.Bold);
            foreach (var o in offers) OfferCard(list, o, Mats.Hex("1d1828"), light, Mats.Hex("b57bff"), UIKit.Shady);
        }

        void OfferCard(RectTransform list, DeliveryJob o, Color bg, Color fg, Color payColor, Color accent)
        {
            var card = UIKit.Image(list, "Teklif", bg, null, 14);
            UIKit.Height(card, 150);
            var rt = card.rectTransform;
            var stripe = UIKit.Image(rt, "Serit", accent, null, 4);
            stripe.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(6, 150));
            var name = UIKit.Text(rt, "Ad", o.IsShady ? o.item : o.pickup.name, 21, fg, TextAnchor.MiddleLeft, FontStyle.Bold, false);
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -8), new Vector2(250, 28));
            var pay = UIKit.Text(rt, "Ucret", o.IsShady ? $"{o.pay} TL" : $"~{o.pay} TL", 22, payColor, TextAnchor.MiddleRight, FontStyle.Bold, false);
            pay.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -8), new Vector2(110, 28));
            string line2 = o.IsShady ? $"Alış: {o.pickup.name}" : o.item;
            UIKit.Text(rt, "Urun", line2, 17, new Color(fg.r, fg.g, fg.b, 0.8f), TextAnchor.MiddleLeft, FontStyle.Normal, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -38), new Vector2(350, 24));
            string to = o.IsShady ? $"Teslim: {o.dropoff.name ?? o.dropoff.Neighborhood}  ·  Risk: {DeliveryJob.RiskText(o.risk)}" : $"→ {o.dropoff.Neighborhood}, {o.dropoff.street}";
            var toT = UIKit.Text(rt, "Hedef", to, 16, new Color(fg.r, fg.g, fg.b, 0.7f), TextAnchor.MiddleLeft, FontStyle.Normal, false);
            toT.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -62), new Vector2(360, 24));
            if (o.IsShady && o.risk == 2) toT.color = Mats.Hex("ff6b6b");
            float dist = Vector3.Distance(gm.PlayerPos, o.pickup.position) + o.routeLength;
            UIKit.Text(rt, "Bilgi", $"{dist / 1000f:0.0} km  ·  süre {DeliveryJob.Time(o.timeLimit)}  ·  {Mathf.CeilToInt(o.offerTimeLeft)} sn", 15,
                new Color(fg.r, fg.g, fg.b, 0.55f), TextAnchor.MiddleLeft, FontStyle.Normal, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -86), new Vector2(360, 22));
            var job = o;
            var btn = UIKit.Button(rt, "KABUL ET", accent, Color.white, () => gm.jobs.Accept(job), 20, 10);
            ((RectTransform)btn.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(340, 36));
        }

        void ActiveCard(RectTransform list, DeliveryJob j, Color bg, Color fg, Color accent)
        {
            var card = UIKit.Image(list, "Aktif", bg, null, 14);
            UIKit.Height(card, 112);
            var rt = card.rectTransform;
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = accent;
            outline.effectDistance = new Vector2(2, -2);
            UIKit.Text(rt, "Durum", "AKTİF  ·  " + j.StageText.ToUpperInvariant(), 15, accent, TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -6), new Vector2(260, 22));
            UIKit.Text(rt, "Sure", DeliveryJob.Time(j.timeLeft), 22, j.timeLeft < 0 ? UIKit.Bad : fg, TextAnchor.MiddleRight, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -4), new Vector2(100, 28));
            string what = j.IsShady ? $"{j.item}  →  {j.client}" : $"{j.item}  →  {j.client}";
            UIKit.Text(rt, "Is", what, 18, fg, TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -30), new Vector2(360, 26));
            string note = string.IsNullOrEmpty(j.note) ? j.Target.Address : $"\"{j.note}\"";
            UIKit.Text(rt, "Not", note, 15, new Color(fg.r, fg.g, fg.b, 0.65f), TextAnchor.MiddleLeft, FontStyle.Italic, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -56), new Vector2(270, 22));
            var job = j;
            var cancel = UIKit.Button(rt, "İPTAL", new Color(0.6f, 0.2f, 0.2f, 0.9f), Color.white, () => gm.jobs.Cancel(job), 15, 8);
            ((RectTransform)cancel.transform).Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(80, 30));
        }

        void BuildWallet()
        {
            var p = gm.profile;
            var list = AppFrame("Cüzdan", "Kurye hesabı", Mats.Hex("d4a017"), Mats.Hex("2a1e00"));
            Label(list, UIKit.Money(p.money), 46, p.money < 0 ? UIKit.Bad : Color.white, 64, FontStyle.Bold);
            Label(list, $"Bugün kazanılan: {UIKit.Money(p.earnedToday)}", 19, Color.white, 30);
            Label(list, $"Yemek teslimatı: {p.deliveriesFood}   ·   {UIKit.Money(p.earnedFood)}", 17, UIKit.Muted, 26);
            if (p.shadyUnlocked) Label(list, $"Gece işleri: {p.deliveriesShady}   ·   {UIKit.Money(p.earnedShady)}", 17, Mats.Hex("c9a6ff"), 26);
            Label(list, $"Başarısız iş: {p.failedJobs}   ·   Yakalanma: {p.busts}", 17, UIKit.Muted, 26);
            Label(list, $"Yakıt: {p.fuel:0.0} / {gm.mods.tankLiters:0.0} L   ·   {InteractionSystem.FuelPrice:0} TL/L", 17, UIKit.Muted, 26);
            Label(list, $"Kira: {DayNightCycle.Rent} TL, her sabah 06:00'da kesilir.", 17, Mats.Hex("ffcc66"), 26);
            var save = UIKit.Button(list, "OYUNU KAYDET", Mats.Hex("2e6fd6"), Color.white, () => gm.SaveGame(), 20, 10);
            UIKit.Height(save, 48);
        }

        void BuildMessages()
        {
            var list = AppFrame("Mesajlar", gm.profile.messages.Count + " mesaj", Mats.Hex("17a589"), Color.white);
            var msgs = gm.profile.messages;
            if (msgs.Count == 0) Label(list, "Henüz mesaj yok.", 18, UIKit.Muted, 40);
            for (int i = msgs.Count - 1; i >= 0 && i >= msgs.Count - 10; i--)
            {
                var m = msgs[i];
                var card = UIKit.Image(list, "Mesaj", m.shady ? Mats.Hex("241a33") : Mats.Hex("1c3a35"), null, 14);
                var le = card.gameObject.AddComponent<LayoutElement>();
                int lines = Mathf.CeilToInt(m.text.Length / 38f);
                le.preferredHeight = 44 + lines * 22;
                UIKit.Text(card.rectTransform, "Kim", m.from + "   <color=#ffffff88>" + m.time + "</color>", 16, m.shady ? Mats.Hex("c9a6ff") : Mats.Hex("7fe0c8"),
                    TextAnchor.UpperLeft, FontStyle.Bold, false).rectTransform.Fill(14, 8, 14, 0);
                UIKit.Text(card.rectTransform, "Metin", m.text, 17, Color.white, TextAnchor.UpperLeft, FontStyle.Normal, false).rectTransform.Fill(14, 32, 14, 6);
            }
        }
    }
}
