using UnityEngine;
using UnityEngine.UI;

namespace Kurye
{
    /// <summary>
    /// Kuryenin telefonu (TAB). Gündüz "Paketçi" uygulamasından sipariş, gece "Gölge"den kaçak iş kabul edilir.
    /// Çanta: marketten alınanları ye. Harita ve Beceriler büyük ekran açar.
    /// Okunabilirlik: açık zeminde koyu düz renk yazı (yarı saydam gri yok), koyu zeminde açık düz renk.
    /// </summary>
    public class PhoneUI : MonoBehaviour
    {
        public enum Screen { Home, Paketci, Golge, Cuzdan, Mesajlar, Canta, Banka }

        public bool IsOpen { get; private set; }
        public int Unread { get; private set; }

        GameManager gm;
        Screen screen = Screen.Home;
        RectTransform phone, content;
        Image screenBg;
        Text statusTime, statusRight;
        float refreshTimer;
        bool dirty = true;
        // hız göstergesinin (sağ alt, üstü 234) üstünde, saat panelinin (sağ üst, altı 1080-128) altında durur
        const float W = 400, H = 696, Bottom = 244;

        static readonly Color Orange = Mats.Hex("ff7a1a");
        static readonly Color PaperBg = Mats.Hex("f3f1ee");
        static readonly Color Card = Color.white;
        static readonly Color ShadyBg = Mats.Hex("0f0d14");
        static readonly Color ShadyCard = Mats.Hex("1f1a2b");
        static readonly Color ShadyText = Mats.Hex("ece6f7");
        static readonly Color ShadySoft = Mats.Hex("b7a9d1");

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
            statusTime = UIKit.Text(scr, "Saat", "07:30", 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, false);
            statusTime.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -6), new Vector2(120, 26));
            statusRight = UIKit.Text(scr, "Sinyal", "5G   %87", 16, Color.white, TextAnchor.MiddleRight, FontStyle.Bold, false);
            statusRight.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -6), new Vector2(140, 26));
            UIKit.Image(scr, "Centik", Color.black, null, 10).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(110, 24));

            content = UIKit.Rect(scr, "Icerik").Fill(0, 38, 0, 58);

            // alt gezinme
            var homeBtn = UIKit.Button(scr, "", new Color(0.5f, 0.5f, 0.55f, 0.75f), Color.white, () => Show(Screen.Home), 18, 8);
            ((RectTransform)homeBtn.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(140, 14));
            var close = UIKit.Button(scr, "KAPAT", new Color(0.35f, 0.36f, 0.4f, 0.9f), Color.white, Close, 14, 8);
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
            if (homeClock != null) homeClock.text = statusTime.text;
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
                case Screen.Home: screenBg.color = night ? Mats.Hex("15122a") : Mats.Hex("1d4f7c"); BuildHome(night); break;
                case Screen.Paketci: screenBg.color = PaperBg; BuildPaketci(night); break;
                case Screen.Golge: screenBg.color = ShadyBg; BuildGolge(night); break;
                case Screen.Cuzdan: screenBg.color = Mats.Hex("14202b"); BuildWallet(); break;
                case Screen.Mesajlar: screenBg.color = Mats.Hex("0f1f1c"); BuildMessages(); break;
                case Screen.Canta: screenBg.color = Mats.Hex("2a1d18"); BuildBag(); break;
                case Screen.Banka: screenBg.color = Mats.Hex("0f2430"); BuildBank(); break;
            }
            listScreen = screen;
            if (currentList != null) currentList.anchoredPosition = new Vector2(0, keepY);
            // açık renkli ekranda durum çubuğu koyu olsun
            var statusColor = screen == Screen.Paketci ? UIKit.Ink : Color.white;
            statusTime.color = statusRight.color = statusColor;
        }

        Text homeClock;

        void BuildHome(bool night)
        {
            var clock = homeClock = UIKit.Text(content, "BuyukSaat", DayNightCycle.Clock(gm.profile.hour), 76, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            clock.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(380, 90));
            var date = UIKit.Text(content, "Tarih", $"Gün {gm.profile.day}  ·  {(night ? "Gece vardiyası" : "Gündüz vardiyası")}", 20, Mats.Hex("dbe4f0"), TextAnchor.MiddleCenter);
            date.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -102), new Vector2(380, 30));

            var grid = UIKit.Rect(content, "Uygulamalar").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -156), new Vector2(360, 440));
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(104, 128);
            gl.spacing = new Vector2(14, 8);
            gl.childAlignment = TextAnchor.UpperCenter;

            App(grid, "Paketçi", Icons.Scooter(), Orange, () => Show(Screen.Paketci), gm.time.CurrentShift == Shift.Day ? CountOffers(false) : 0);
            if (gm.profile.shadyUnlocked)
                App(grid, "Gölge", Icons.Ghost(), Mats.Hex("4b2a7a"), () => Show(Screen.Golge), night ? CountOffers(true) : 0, !night);
            App(grid, "Harita", Icons.Pin(), Mats.Hex("2e9e57"), () => { Close(); gm.menu.OpenMap(); }, 0);
            App(grid, "Beceriler", Icons.Star(), Mats.Hex("2e6fd6"), () => { Close(); gm.menu.OpenSkills(); }, gm.profile.skillPoints);
            App(grid, "Cüzdan", Icons.Wallet(), Mats.Hex("d4a017"), () => Show(Screen.Cuzdan), 0);
            App(grid, "Mesajlar", Icons.Chat(), Mats.Hex("17a589"), () => Show(Screen.Mesajlar), Unread);
            int items = 0;
            foreach (var it in gm.profile.inventory) items += it.count;
            App(grid, "Çanta", Icons.Bag(), Mats.Hex("b5523b"), () => Show(Screen.Canta), gm.profile.hunger < 30f && items > 0 ? items : 0);
            App(grid, "Banka", Icons.Bank(), Mats.Hex("1f7a8c"), () => Show(Screen.Banka), gm.profile.money < 0 ? 1 : 0);

            var tipBg = UIKit.Image(content, "IpucuBg", new Color(0, 0, 0, 0.28f), null, 14);
            tipBg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(350, 58));
            string tip = gm.profile.hunger < 25f ? "Acıktın! Çanta'dan ye veya marketten bir şey al."
                : gm.profile.energy < 25f ? "Yorgunsun. Evde uyu ya da kahve iç."
                : night && gm.profile.shadyUnlocked ? "Gece işleri iyi para ama polise dikkat."
                : "Sipariş kabul et, restorandan al, müşteriye götür.";
            UIKit.Text(tipBg.transform, "Ipucu", tip, 17, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal, false).rectTransform.Fill(10, 0, 10, 0);
        }

        int CountOffers(bool shady) => gm.jobs.offers.FindAll(o => o.IsShady == shady).Count;

        void App(RectTransform grid, string name, Sprite glyph, Color color, UnityEngine.Events.UnityAction onClick, int badge, bool locked = false)
        {
            var cell = UIKit.Rect(grid, "App_" + name);
            var icon = UIKit.Button(cell, "", color, Color.white, onClick, 40, 24);
            var irt = ((RectTransform)icon.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(92, 92));
            // hafif parlaklık: üst yarı daha açık
            var gloss = UIKit.Image(irt, "Parlak", new Color(1, 1, 1, 0.12f), null, 24);
            gloss.rectTransform.anchorMin = new Vector2(0, 0.5f);
            gloss.rectTransform.anchorMax = Vector2.one;
            gloss.rectTransform.offsetMin = gloss.rectTransform.offsetMax = Vector2.zero;
            UIKit.Icon(irt, glyph, Color.white, 60, Vector2.zero, new Vector2(0.5f, 0.5f));
            var label = UIKit.Text(cell, "Ad", name, 18, Color.white, TextAnchor.MiddleCenter);
            label.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(110, 28));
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

        /// <summary>Kaydırılabilir liste alanı (başlık yüksekliği kadar aşağıdan başlar).</summary>
        RectTransform ListArea(float top)
        {
            var viewport = UIKit.Rect(content, "Gorunum").Fill(10, top, 10, 4);
            viewport.gameObject.AddComponent<RectMask2D>();
            var list = UIKit.Rect(viewport, "Liste");
            list.anchorMin = new Vector2(0, 1);
            list.anchorMax = new Vector2(1, 1);
            list.pivot = new Vector2(0.5f, 1);
            list.offsetMin = list.offsetMax = Vector2.zero;
            UIKit.VList(list, 10);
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

        /// <summary>Uygulama başlığı (logo + ad + alt satır). Liste alanını döndürür.</summary>
        RectTransform AppFrame(string title, string subtitle, Color headerColor, Color titleColor, Sprite logo, float extraTop = 0)
        {
            var header = UIKit.Image(content, "Baslik", headerColor, null, 0);
            header.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(W - 24, 78));
            if (logo != null) UIKit.Icon(header.transform, logo, titleColor, 42, new Vector2(36, 0), new Vector2(0, 0.5f));
            float lx = logo != null ? 66 : 20;
            UIKit.Text(header.transform, "Ad", title, 28, titleColor, TextAnchor.UpperLeft, FontStyle.Bold, false).rectTransform.Fill(lx, 10, 10, 0);
            UIKit.Text(header.transform, "Alt", subtitle, 16, titleColor, TextAnchor.LowerLeft, FontStyle.Normal, false).rectTransform.Fill(lx + 1, 0, 10, 10);
            return ListArea(86 + extraTop);
        }

        Text Label(RectTransform list, string text, int size, Color color, float height, FontStyle style = FontStyle.Normal, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var t = UIKit.Text(list, "Etiket", text, size, color, anchor, style, false);
            UIKit.Height(t, height);
            return t;
        }

        // ---------------- Paketçi (açık tema, okunaklı)

        void BuildPaketci(bool night)
        {
            var p = gm.profile;
            var list = AppFrame("Paketçi", "Kurye paneli", Orange, Color.white, Icons.Scooter());
            // çevrimiçi rozeti
            var pill = UIKit.Image(content, "Durum", night ? Mats.Hex("6b6f78") : Mats.Hex("1e9e50"), null, 12);
            pill.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -24), new Vector2(110, 28));
            UIKit.Text(pill.transform, "T", night ? "KAPALI" : "ÇEVRİMİÇİ", 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false).rectTransform.Fill();

            // özet kartları
            var stats = UIKit.Rect(list, "Ozet");
            UIKit.Height(stats, 74);
            var hl = stats.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8;
            hl.childForceExpandWidth = true;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            int stars10 = Mathf.RoundToInt((1f + p.reputation / 25f) * 10f);
            Stat(stats, "BUGÜN", UIKit.Money(p.earnedToday));
            Stat(stats, "TESLİMAT", p.deliveriesFood.ToString());
            Stat(stats, "PUAN", $"{stars10 / 10f:0.0} / 5");

            foreach (var j in gm.jobs.active)
                if (!j.IsShady) ActiveCard(list, j);
            if (night)
            {
                EmptyState(list, Icons.Moon(), "Gece servisi kapalı", "Yeni siparişler sabah 06:00'da açılır.");
                return;
            }
            var offers = gm.jobs.offers.FindAll(o => !o.IsShady);
            Label(list, offers.Count > 0 ? $"YENİ SİPARİŞLER  ·  {offers.Count}" : "YENİ SİPARİŞLER", 15, UIKit.InkSoft, 28, FontStyle.Bold);
            if (offers.Count == 0) EmptyState(list, Icons.Scooter(), "Sipariş bekleniyor...", "Birkaç saniye içinde yenileri düşer.");
            foreach (var o in offers) OfferCard(list, o);
        }

        void Stat(RectTransform parent, string label, string value)
        {
            var c = UIKit.Image(parent, "Kart", Card, null, 14);
            UIKit.Text(c.transform, "L", label, 13, UIKit.InkSoft, TextAnchor.UpperCenter, FontStyle.Bold, false).rectTransform.Fill(4, 10, 4, 0);
            UIKit.Text(c.transform, "V", value, 21, UIKit.Ink, TextAnchor.LowerCenter, FontStyle.Bold, false).rectTransform.Fill(4, 0, 4, 10);
        }

        void EmptyState(RectTransform list, Sprite icon, string title, string text)
        {
            var box = UIKit.Rect(list, "Bos");
            UIKit.Height(box, 150);
            UIKit.Icon(box, icon, new Color(0.75f, 0.73f, 0.7f), 64, new Vector2(0, -44), new Vector2(0.5f, 1));
            UIKit.Text(box, "B", title, 20, UIKit.InkSoft, TextAnchor.MiddleCenter, FontStyle.Bold, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -86), new Vector2(340, 28));
            UIKit.Text(box, "T", text, 16, UIKit.InkSoft, TextAnchor.MiddleCenter, FontStyle.Normal, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -114), new Vector2(340, 24));
        }

        static string Initial(string s) => string.IsNullOrEmpty(s) ? "?" : CityGenerator.UpperTR(s.Substring(0, 1));

        void OfferCard(RectTransform list, DeliveryJob o)
        {
            var card = UIKit.Image(list, "Teklif", Card, null, 16);
            UIKit.Height(card, 172);
            var rt = card.rectTransform;
            // restoran avatarı (marka rengi + baş harf)
            var av = UIKit.Image(rt, "Avatar", o.pickup.brand, ProcTex.Circle(64));
            av.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -14), new Vector2(46, 46));
            UIKit.Text(av.transform, "H", Initial(o.pickup.name), 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false).rectTransform.Fill();
            UIKit.Text(rt, "Ad", o.pickup.name, 20, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -12), new Vector2(210, 26));
            UIKit.Text(rt, "Urun", o.item, 16, UIKit.InkSoft, TextAnchor.MiddleLeft, FontStyle.Normal, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -38), new Vector2(220, 22));
            UIKit.Text(rt, "Ucret", $"{o.pay} TL", 26, Mats.Hex("138a43"), TextAnchor.MiddleRight, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -12), new Vector2(110, 32));
            UIKit.Text(rt, "Bahsis", "+ bahşiş", 13, UIKit.InkSoft, TextAnchor.MiddleRight, FontStyle.Normal, false).rectTransform
                .Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -42), new Vector2(110, 18));
            UIKit.Text(rt, "Hedef", $"→  {o.dropoff.Neighborhood}, {o.dropoff.street}", 16, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Normal, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -70), new Vector2(350, 22));
            float dist = Vector3.Distance(gm.PlayerPos, o.pickup.position) + o.routeLength;
            var chips = UIKit.Rect(rt, "Cipler").Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -98), new Vector2(350, 26));
            float cx = 0;
            void Chip(string text, Color bg, Color fg)
            {
                float w = 18 + text.Length * 8.2f;
                var c = UIKit.Image(chips, "Cip", bg, null, 10);
                c.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(cx, 0), new Vector2(w, 26));
                UIKit.Text(c.transform, "T", text, 14, fg, TextAnchor.MiddleCenter, FontStyle.Bold, false).rectTransform.Fill();
                cx += w + 6;
            }
            Chip($"{dist / 1000f:0.0} km", Mats.Hex("eceae6"), UIKit.Ink);
            Chip($"süre {DeliveryJob.Time(o.timeLimit)}", Mats.Hex("eceae6"), UIKit.Ink);
            Chip($"{Mathf.CeilToInt(o.offerTimeLeft)} sn", o.offerTimeLeft < 20f ? Mats.Hex("ffe0d6") : Mats.Hex("eceae6"), o.offerTimeLeft < 20f ? Mats.Hex("b5361f") : UIKit.Ink);
            var job = o;
            var btn = UIKit.Button(rt, "KABUL ET", Orange, Color.white, () => gm.jobs.Accept(job), 19, 12);
            ((RectTransform)btn.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(350, 38));
        }

        void ActiveCard(RectTransform list, DeliveryJob j)
        {
            var card = UIKit.Image(list, "Aktif", Card, null, 16);
            UIKit.Height(card, 184);
            var rt = card.rectTransform;
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = Orange;
            outline.effectDistance = new Vector2(2, -2);
            UIKit.Text(rt, "Durum", "AKTİF SİPARİŞ", 14, Orange, TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -8), new Vector2(200, 22));
            UIKit.Text(rt, "Sure", DeliveryJob.Time(j.timeLeft), 24, j.timeLeft < 0 ? UIKit.Bad : UIKit.Ink, TextAnchor.MiddleRight, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -6), new Vector2(100, 30));
            // adımlar: restoran -> paket elde/sepette -> müşteri
            int step = j.stage == JobStage.ToPickup ? 0 : j.carry == Carry.Box ? 2 : 1;
            string[] steps = { "Restoran", "Paket", "Müşteri" };
            for (int i = 0; i < 3; i++)
            {
                bool done = i < step, cur = i == step;
                var s = UIKit.Image(rt, "Adim", done ? Mats.Hex("1e9e50") : cur ? Orange : Mats.Hex("dcdad6"), null, 10);
                s.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16 + i * 118, -36), new Vector2(110, 26));
                UIKit.Text(s.transform, "T", steps[i], 14, done || cur ? Color.white : UIKit.InkSoft, TextAnchor.MiddleCenter, FontStyle.Bold, false).rectTransform.Fill();
            }
            UIKit.Text(rt, "Is", $"{j.item}  →  {j.client}", 18, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -70), new Vector2(350, 24));
            string place = j.stage == JobStage.ToPickup ? $"Al: {j.pickup.name}, {j.pickup.Address}" : $"Teslim: {j.dropoff.Address}";
            UIKit.Text(rt, "Yer", place, 15, UIKit.InkSoft, TextAnchor.MiddleLeft, FontStyle.Normal, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -96), new Vector2(350, 22));
            if (!string.IsNullOrEmpty(j.note))
                UIKit.Text(rt, "Not", $"\"{j.note}\"", 15, UIKit.InkSoft, TextAnchor.MiddleLeft, FontStyle.Italic, false).rectTransform
                    .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -120), new Vector2(250, 22));
            UIKit.Text(rt, "Paket", $"Paket %{Mathf.RoundToInt(j.condition)}", 15, j.condition < 50 ? UIKit.Bad : UIKit.InkSoft, TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 12), new Vector2(160, 22));
            var job = j;
            var cancel = UIKit.Button(rt, "İPTAL", Mats.Hex("b5361f"), Color.white, () => gm.jobs.Cancel(job), 15, 8);
            ((RectTransform)cancel.transform).Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(80, 30));
        }

        // ---------------- Gölge (koyu tema)

        void BuildGolge(bool night)
        {
            var list = AppFrame("GÖLGE", night ? "şifreli bağlantı  ·  güven %" + Mathf.RoundToInt(gm.profile.shadowTrust) : "bağlantı yok",
                Mats.Hex("1c1428"), Mats.Hex("d6c2ff"), Icons.Ghost());
            foreach (var j in gm.jobs.active)
                if (j.IsShady) ShadyActive(list, j);
            if (!night)
            {
                Label(list, "Sistem gündüz kapalı. 20:00'de tekrar bağlan.", 18, ShadySoft, 60);
                return;
            }
            var offers = gm.jobs.offers.FindAll(o => o.IsShady);
            Label(list, offers.Count > 0 ? $"AÇIK İŞLER  ·  {offers.Count}" : "İş bekleniyor...", 15, ShadySoft, 30, FontStyle.Bold);
            foreach (var o in offers) ShadyOffer(list, o);
        }

        void ShadyOffer(RectTransform list, DeliveryJob o)
        {
            var card = UIKit.Image(list, "Teklif", ShadyCard, null, 14);
            UIKit.Height(card, 156);
            var rt = card.rectTransform;
            UIKit.Image(rt, "Serit", UIKit.Shady, null, 4).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(6, 156));
            UIKit.Text(rt, "Ad", o.item, 21, ShadyText, TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -8), new Vector2(240, 28));
            UIKit.Text(rt, "Ucret", $"{o.pay} TL", 22, Mats.Hex("c79bff"), TextAnchor.MiddleRight, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -8), new Vector2(110, 28));
            UIKit.Text(rt, "Alis", $"Alış: {o.pickup.name}", 16, ShadySoft, TextAnchor.MiddleLeft, FontStyle.Normal, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -38), new Vector2(350, 22));
            var to = UIKit.Text(rt, "Hedef", $"Teslim: {o.dropoff.name ?? o.dropoff.Neighborhood}  ·  Risk: {DeliveryJob.RiskText(o.risk)}", 16,
                o.risk == 2 ? Mats.Hex("ff7b7b") : ShadySoft, TextAnchor.MiddleLeft, FontStyle.Normal, false);
            to.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -62), new Vector2(360, 22));
            float dist = Vector3.Distance(gm.PlayerPos, o.pickup.position) + o.routeLength;
            UIKit.Text(rt, "Bilgi", $"{dist / 1000f:0.0} km  ·  süre {DeliveryJob.Time(o.timeLimit)}  ·  {Mathf.CeilToInt(o.offerTimeLeft)} sn", 15, ShadySoft,
                TextAnchor.MiddleLeft, FontStyle.Normal, false).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -86), new Vector2(360, 22));
            var job = o;
            var btn = UIKit.Button(rt, "KABUL ET", UIKit.Shady, Color.white, () => gm.jobs.Accept(job), 19, 10);
            ((RectTransform)btn.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(340, 36));
        }

        void ShadyActive(RectTransform list, DeliveryJob j)
        {
            var card = UIKit.Image(list, "Aktif", ShadyCard, null, 14);
            UIKit.Height(card, 118);
            var rt = card.rectTransform;
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = UIKit.Shady;
            outline.effectDistance = new Vector2(2, -2);
            UIKit.Text(rt, "Durum", "AKTİF  ·  " + j.StageText.ToUpperInvariant(), 15, Mats.Hex("c79bff"), TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -6), new Vector2(260, 22));
            UIKit.Text(rt, "Sure", DeliveryJob.Time(j.timeLeft), 22, j.timeLeft < 0 ? UIKit.Bad : ShadyText, TextAnchor.MiddleRight, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -4), new Vector2(100, 28));
            UIKit.Text(rt, "Is", $"{j.item}  →  {j.client}", 18, ShadyText, TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -32), new Vector2(360, 26));
            UIKit.Text(rt, "Not", string.IsNullOrEmpty(j.note) ? j.Target.Address : $"\"{j.note}\"", 15, ShadySoft, TextAnchor.MiddleLeft, FontStyle.Italic, false).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -58), new Vector2(270, 22));
            var job = j;
            var cancel = UIKit.Button(rt, "İPTAL", new Color(0.6f, 0.2f, 0.2f, 1f), Color.white, () => gm.jobs.Cancel(job), 15, 8);
            ((RectTransform)cancel.transform).Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(80, 30));
        }

        // ---------------- Cüzdan, Mesajlar, Çanta

        void BuildWallet()
        {
            var p = gm.profile;
            var list = AppFrame("Cüzdan", "Kurye hesabı", Mats.Hex("d4a017"), Mats.Hex("2a1e00"), Icons.Wallet());
            Label(list, UIKit.Money(p.money), 46, p.money < 0 ? UIKit.Bad : Color.white, 64, FontStyle.Bold);
            Label(list, $"Bugün kazanılan: {UIKit.Money(p.earnedToday)}", 19, Color.white, 30);
            Label(list, $"Yemek teslimatı: {p.deliveriesFood}   ·   {UIKit.Money(p.earnedFood)}", 17, UIKit.Soft, 26);
            if (p.shadyUnlocked) Label(list, $"Gece işleri: {p.deliveriesShady}   ·   {UIKit.Money(p.earnedShady)}", 17, Mats.Hex("d6c2ff"), 26);
            Label(list, $"Başarısız iş: {p.failedJobs}   ·   Yakalanma: {p.busts}", 17, UIKit.Soft, 26);
            Label(list, $"Yakıt: {p.fuel:0.0} / {gm.mods.tankLiters:0.0} L   ·   {InteractionSystem.FuelPrice:0} TL/L", 17, UIKit.Soft, 26);
            Label(list, $"Motor: %{Mathf.CeilToInt(p.scooterHealth)}   ·   Tamir ~{Mathf.CeilToInt((100 - p.scooterHealth) * InteractionSystem.RepairPerPoint)} TL", 17,
                p.scooterHealth < 30 ? Mats.Hex("ff9a7a") : UIKit.Soft, 26);
            Label(list, $"Kira: {DayNightCycle.Rent} TL, her sabah 06:00'da kesilir.", 17, Mats.Hex("ffcc66"), 26);
            if (p.loanDebt > 0) Label(list, $"Banka borcu: {UIKit.Money(p.loanDebt)}  (Banka uygulaması)", 17, Mats.Hex("ff9a7a"), 26);
            var save = UIKit.Button(list, "OYUNU KAYDET", Mats.Hex("2e6fd6"), Color.white, () => gm.SaveGame(), 20, 10);
            UIKit.Height(save, 48);
        }

        void BuildMessages()
        {
            var list = AppFrame("Mesajlar", gm.profile.messages.Count + " mesaj", Mats.Hex("17a589"), Color.white, Icons.Chat());
            var msgs = gm.profile.messages;
            if (msgs.Count == 0) Label(list, "Henüz mesaj yok.", 18, UIKit.Soft, 40);
            for (int i = msgs.Count - 1; i >= 0 && i >= msgs.Count - 10; i--)
            {
                var m = msgs[i];
                var card = UIKit.Image(list, "Mesaj", m.shady ? Mats.Hex("2a1f3d") : Mats.Hex("1e3e38"), null, 16);
                var le = card.gameObject.AddComponent<LayoutElement>();
                int lines = Mathf.CeilToInt(m.text.Length / 36f);
                le.preferredHeight = 46 + lines * 22;
                UIKit.Text(card.rectTransform, "Kim", m.from + "   <color=#b9c4c2>" + m.time + "</color>", 16, m.shady ? Mats.Hex("d6c2ff") : Mats.Hex("8ff0d6"),
                    TextAnchor.UpperLeft, FontStyle.Bold, false).rectTransform.Fill(14, 8, 14, 0);
                UIKit.Text(card.rectTransform, "Metin", m.text, 17, Color.white, TextAnchor.UpperLeft, FontStyle.Normal, false).rectTransform.Fill(14, 32, 14, 6);
            }
        }

        void BuildBag()
        {
            var p = gm.profile;
            var list = AppFrame("Çanta", $"Tokluk %{Mathf.RoundToInt(p.hunger)}  ·  Enerji %{Mathf.RoundToInt(p.energy)}", Mats.Hex("b5523b"), Color.white, Icons.Bag());
            if (p.inventory.Count == 0)
            {
                Label(list, "Çantan boş.", 20, Color.white, 34, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(list, "Marketlerde raflardan seç, kasada öde.\nBenzinlikte ve şehirde marketler var\n(haritada mor sepet simgesi).", 17, UIKit.Soft, 80, FontStyle.Normal, TextAnchor.MiddleCenter);
                return;
            }
            foreach (var inv in p.inventory.ToArray())
            {
                var it = ShopCatalog.Get(inv.id);
                if (it == null) continue;
                var row = UIKit.Image(list, "Urun", Mats.Hex("3a2a22"), null, 14);
                UIKit.Height(row, 70);
                var rt = row.rectTransform;
                UIKit.Text(rt, "Ad", $"{it.name}  <color=#e0c9b8>x{inv.count}</color>", 19, Color.white, TextAnchor.UpperLeft, FontStyle.Bold, false).rectTransform.Fill(14, 10, 110, 0);
                string eff = (it.hunger > 0 ? $"Tokluk +{it.hunger:0}" : "") + (it.energy > 0 ? $"  Enerji +{it.energy:0}" : "");
                UIKit.Text(rt, "Etki", eff, 15, Mats.Hex("e0c9b8"), TextAnchor.LowerLeft, FontStyle.Normal, false).rectTransform.Fill(14, 0, 110, 10);
                var id = it.id;
                var b = UIKit.Button(rt, it.category == "İçecekler" ? "İÇ" : "YE", Mats.Hex("1e9e50"), Color.white, () => { gm.market.Eat(id); dirty = true; }, 18, 10);
                ((RectTransform)b.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(84, 44));
            }
        }

        // ---------------- Banka: kredi çek, %20 fazlasıyla geri öde

        void BuildBank()
        {
            var p = gm.profile;
            var list = AppFrame("Kent Bankası", "Kredi  ·  geri ödeme %20 fazlası", Mats.Hex("1f7a8c"), Color.white, Icons.Bank());
            Label(list, "HESAP", 14, Mats.Hex("8fc9d6"), 20, FontStyle.Bold);
            Label(list, UIKit.Money(p.money), 40, p.money < 0 ? UIKit.Bad : Color.white, 52, FontStyle.Bold);
            Label(list, p.loanDebt > 0 ? $"Kredi borcun: {UIKit.Money(p.loanDebt)}" : "Kredi borcun yok.", 20, p.loanDebt > 0 ? Mats.Hex("ffb199") : Mats.Hex("9be7b4"), 30, FontStyle.Bold);
            Label(list, $"Kredi limiti: {UIKit.Money(p.LoanLimit)}   ·   çekilebilir: {UIKit.Money(p.LoanAvailable)}", 16, UIKit.Soft, 24);
            Label(list, "Limit seviye atladıkça artar. Çektiğin her 100 TL için 120 TL geri ödersin.", 15, UIKit.Soft, 40);

            Label(list, "KREDİ ÇEK", 14, Mats.Hex("8fc9d6"), 24, FontStyle.Bold);
            var take = Row(list);
            foreach (int amt in new[] { 250, 500, 1000 })
            {
                int a = amt;
                bool ok = a <= p.LoanAvailable;
                var btn = UIKit.Button(take, $"+{a} TL", ok ? Mats.Hex("1e9e50") : Mats.Hex("4a5560"), Color.white, () => { if (gm.TakeLoan(a)) dirty = true; }, 18, 10);
                btn.interactable = ok;
                var sub = UIKit.Text(btn.transform, "Geri", $"öde {Mathf.RoundToInt(a * (1f + PlayerProfile.LoanInterest))}", 12, new Color(1, 1, 1, 0.85f), TextAnchor.LowerCenter, FontStyle.Normal, false);
                sub.rectTransform.Fill(0, 0, 0, 3);
            }

            Label(list, "BORÇ ÖDE", 14, Mats.Hex("8fc9d6"), 24, FontStyle.Bold);
            var pay = Row(list);
            bool canPay = p.loanDebt > 0 && p.money > 0;
            void PayBtn(string label, int amount)
            {
                var btn = UIKit.Button(pay, label, canPay ? Mats.Hex("2e6fd6") : Mats.Hex("4a5560"), Color.white, () => { gm.RepayLoan(amount); dirty = true; }, 18, 10);
                btn.interactable = canPay;
            }
            PayBtn("100 TL", 100);
            PayBtn("500 TL", 500);
            PayBtn("TAMAMI", int.MaxValue);
            if (p.loanDebt > 0 && p.money < p.loanDebt)
                Label(list, $"Tamamını kapatmak için {UIKit.Money(p.loanDebt - Mathf.Max(0, p.money))} daha gerekli.", 15, UIKit.Soft, 26);
        }

        /// <summary>Eşit genişlikte yan yana düğmeler için satır.</summary>
        RectTransform Row(RectTransform list)
        {
            var row = UIKit.Rect(list, "Satir");
            UIKit.Height(row, 54);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            return row;
        }
    }
}
