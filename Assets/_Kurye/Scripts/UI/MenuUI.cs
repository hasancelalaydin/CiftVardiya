using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kurye
{
    /// <summary>
    /// Ana menü, ayarlar, duraklatma, garaj/bilgisayar, uyku, çanta/buzdolabı, market rafı, kasa, tezgâh alışverişi,
    /// beceri ağacı, yakalanma ekranı ve büyük harita.
    /// </summary>
    public class MenuUI : MonoBehaviour
    {
        public bool MainMenuOpen { get; private set; }
        public bool IsModalOpen => Active(pause) || Active(home) || Active(busted) || Active(skills) || Active(controls) || Active(settings)
                                   || Active(sleep) || Active(inventory) || Active(shelf) || Active(checkout) || Active(counter) || Active(confirm)
                                   || (map != null && map.IsOpen);

        GameManager gm;
        Canvas canvas;
        RectTransform mainMenu, pause, home, busted, skills, controls, settings, sleep, inventory, shelf, checkout, counter, confirm;
        MapScreen map;
        Action onMainMenuStart;
        int openFrame = -1; // E ile açılan pencere aynı karede E ile kapanmasın

        static readonly Color Dark = Mats.Hex("2a2f3a");
        static readonly Color Line = new Color(1, 1, 1, 0.08f);

        static bool Active(RectTransform r) => r != null && r.gameObject.activeSelf;

        public void Build(GameManager g, Canvas c, MapScreen mapScreen)
        {
            gm = g;
            canvas = c;
            map = mapScreen;
            BuildControls();
        }

        void Update()
        {
            if (gm == null) return;
            if (MainMenuOpen)
            {
                gm.camRig.MenuOrbit(gm.city.bounds.center, Time.unscaledTime);
                if (GameInput.PausePressed)
                {
                    if (Active(settings)) Close(settings);
                    else if (Active(controls)) controls.gameObject.SetActive(false);
                    else if (Active(confirm)) Close(confirm);
                }
                return;
            }
            if (GameInput.PausePressed)
            {
                if (Active(controls)) controls.gameObject.SetActive(false);
                else if (Active(settings)) Close(settings);
                else if (map.IsOpen) map.Toggle(false);
                else if (Active(skills)) Close(skills);
                else if (Active(home)) Close(home);
                else if (Active(sleep)) Close(sleep);
                else if (Active(inventory)) Close(inventory);
                else if (Active(shelf)) Close(shelf);
                else if (Active(checkout)) Close(checkout);
                else if (Active(counter)) Close(counter);
                else if (Active(busted)) { }
                else if (gm.phone.IsOpen) gm.phone.Close();
                else TogglePause();
            }
            else if (GameInput.InteractPressed && Time.frameCount > openFrame && (Active(shelf) || Active(inventory) || Active(counter)))
            {
                // E ile açılan pencereler E ile kapanır
                Close(shelf); Close(inventory); Close(counter);
            }
            if (GameInput.MapPressed && !Active(busted) && !Active(pause) && !Active(home) && !Active(sleep) && !Active(checkout))
            {
                if (map.IsOpen) map.Toggle(false);
                else OpenMap();
            }
            bool frozen = Active(pause) || Active(busted) || Active(home) || Active(skills) || map.IsOpen || Active(sleep) || Active(inventory)
                          || Active(shelf) || Active(checkout) || Active(counter) || Active(settings);
            Time.timeScale = frozen ? 0f : 1f;
            AudioListener.pause = Active(pause) || Active(settings);
        }

        // ------------------------------------------------------------------ ortak

        RectTransform Overlay(string name, float dim = 0.6f)
        {
            var bg = UIKit.Image(canvas.transform, name, new Color(0, 0, 0, dim), null, 0);
            bg.raycastTarget = true;
            bg.rectTransform.Fill();
            return bg.rectTransform;
        }

        RectTransform Window(RectTransform overlay, Vector2 size, Color color)
        {
            var w = UIKit.Image(overlay, "Pencere", color, null, 22);
            w.raycastTarget = true;
            return w.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        }

        /// <summary>Başlık şeridi (ikon + başlık + alt başlık) olan pencere.</summary>
        RectTransform Dialog(RectTransform overlay, Vector2 size, string title, string subtitle, Sprite icon, Color accent)
        {
            var w = Window(overlay, size, UIKit.PanelSolid);
            var band = UIKit.Image(w, "Bant", accent, null, 22);
            band.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(size.x, 96));
            var tile = UIKit.Image(band.rectTransform, "Kutu", new Color(0, 0, 0, 0.18f), null, 16);
            tile.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(64, 64));
            if (icon != null) UIKit.Icon(tile.transform, icon, Color.white, 44, Vector2.zero, new Vector2(0.5f, 0.5f));
            UIKit.Text(band.rectTransform, "Baslik", title, 36, Color.white, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform.Fill(106, 12, 20, 0);
            UIKit.Text(band.rectTransform, "Alt", subtitle, 20, new Color(1, 1, 1, 0.92f), TextAnchor.LowerLeft).rectTransform.Fill(108, 0, 20, 12);
            return w;
        }

        void Close(RectTransform r)
        {
            if (r != null) Destroy(r.gameObject);
        }

        Button Btn(Transform parent, string label, Color bg, Action a, Vector2 pos, Vector2 size, int font = 26)
        {
            var b = UIKit.Button(parent, label, bg, Color.white, () => a(), font, 14);
            ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), pos, size);
            return b;
        }

        /// <summary>Kaydırılabilir dikey liste (içerik yüksekliğine göre büyür).</summary>
        RectTransform ScrollList(RectTransform parent, float left, float top, float right, float bottom, float spacing = 8)
        {
            var viewport = UIKit.Rect(parent, "Gorunum").Fill(left, top, right, bottom);
            viewport.gameObject.AddComponent<RectMask2D>();
            var list = UIKit.Rect(viewport, "Liste");
            list.anchorMin = new Vector2(0, 1);
            list.anchorMax = new Vector2(1, 1);
            list.pivot = new Vector2(0.5f, 1);
            list.offsetMin = list.offsetMax = Vector2.zero;
            UIKit.VList(list, spacing);
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.content = list;
            sr.horizontal = false;
            sr.viewport = viewport;
            sr.scrollSensitivity = 30f;
            sr.movementType = ScrollRect.MovementType.Clamped;
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            return list;
        }

        /// <summary>Etiket + değer + çubuk (tokluk, enerji, motor).</summary>
        void StatBar(Transform parent, Vector2 pos, float width, Sprite icon, string label, float value01, Color color)
        {
            var row = UIKit.Rect(parent, "Durum").Place(new Vector2(0, 1), new Vector2(0, 1), pos, new Vector2(width, 40));
            UIKit.Icon(row, icon, color, 26, new Vector2(14, -20), new Vector2(0, 1));
            UIKit.Text(row, "Ad", label, 20, UIKit.Soft, TextAnchor.MiddleLeft).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -4), new Vector2(150, 32));
            UIKit.Text(row, "Deger", $"%{Mathf.RoundToInt(value01 * 100)}", 20, Color.white, TextAnchor.MiddleRight, FontStyle.Bold)
                .rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -4), new Vector2(70, 32));
            UIKit.Bar(row, "Cubuk", new Color(1, 1, 1, 0.12f), color, out var fill).Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(36, 2), new Vector2(width - 36, 8));
            UIKit.SetBar(fill, value01);
        }

        // ------------------------------------------------------------------ ana menü

        static readonly string[] Tips =
        {
            "Akşamları restoranlar dolar, sokaklar kalabalıklaşır. Siparişler de artar.",
            "Kırmızı ışıkta trafik durur; yeşil dalgayı yakalarsan çok daha hızlı gidersin.",
            "Kaza yaptıkça motorun yıpranır. %10'un altında marş zor tutar, tamirciye uğra.",
            "Acıkınca hızın düşer. Marketlerde raflardan seç, kasada öde, çantandan ye.",
            "Uykusuz kalırsan gözlerin kararır. Evde yatağa yat veya bir kahve iç.",
            "Bağlar tepesinin yokuşları zorlu ama kestirme. Çapraz bulvar da doğuya hızlı gider.",
            "Okul bölgesinde yavaş ol: yolda kasisler var.",
            "Para bitince telefondaki Banka'dan kredi çekebilirsin; geri öderken %20 fazlası gider.",
            "Haritaya tıklayıp işaret koy: GPS seni oraya götürür.",
            "Gece yakalanırsan 500 TL ceza ve karakol var. Motorunu karakolun otoparkından alırsın.",
            "Doğudaki Sahil'de plaj ve gökdelenler var; şemsiyedeki müşterilere de paket gider.",
        };

        public void ShowMainMenu(bool hasSave, Action onStart)
        {
            MainMenuOpen = true;
            onMainMenuStart = onStart;
            gm.player.inputEnabled = false;
            gm.camRig.menuMode = true;
            mainMenu = Overlay("AnaMenu", 0f);

            // sol koyu panel + yumuşak geçiş (şehir sağda görünür)
            var shade = UIKit.Image(mainMenu, "Golge", new Color(0.035f, 0.04f, 0.07f, 0.9f), null, 0);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = new Vector2(0, 1);
            shade.rectTransform.pivot = new Vector2(0, 0.5f);
            shade.rectTransform.sizeDelta = new Vector2(700, 0);
            shade.rectTransform.anchoredPosition = Vector2.zero;
            var fade = UIKit.Image(mainMenu, "Gecis", new Color(0.035f, 0.04f, 0.07f, 0.9f), ProcTex.HFade());
            fade.type = Image.Type.Simple;
            fade.rectTransform.anchorMin = Vector2.zero;
            fade.rectTransform.anchorMax = new Vector2(0, 1);
            fade.rectTransform.pivot = new Vector2(0, 0.5f);
            fade.rectTransform.sizeDelta = new Vector2(420, 0);
            fade.rectTransform.anchoredPosition = new Vector2(700, 0);
            var accentLine = UIKit.Image(mainMenu, "Cizgi", UIKit.Accent, null, 0);
            accentLine.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(8, 1080));

            // logo + başlık
            var tile = UIKit.Image(mainMenu, "Logo", UIKit.Accent, null, 26);
            tile.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -96), new Vector2(112, 112));
            UIKit.Icon(tile.transform, Icons.Scooter(), Color.white, 84, Vector2.zero, new Vector2(0.5f, 0.5f));
            var t1 = UIKit.Text(mainMenu, "Baslik1", "ÇİFT", 86, Color.white, TextAnchor.LowerLeft, FontStyle.Bold);
            t1.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(246, -76), new Vector2(600, 96));
            var t2 = UIKit.Text(mainMenu, "Baslik2", "VARDİYA", 86, UIKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            t2.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(246, -160), new Vector2(600, 96));
            var sub = UIKit.Text(mainMenu, "Alt", "Gündüz kurye. Gece... başka işler.", 28, UIKit.Soft, TextAnchor.MiddleLeft, FontStyle.Italic);
            sub.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(112, -266), new Vector2(600, 40));

            float y = -330;
            // kayıt kartı
            if (hasSave)
            {
                var p = gm.profile;
                var card = UIKit.Image(mainMenu, "Kayit", new Color(1, 1, 1, 0.06f), null, 18);
                card.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(112, y), new Vector2(500, 150));
                UIKit.Text(card.rectTransform, "Etiket", "KAYITLI OYUN", 17, UIKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform.Fill(20, 14, 20, 0);
                UIKit.Text(card.rectTransform, "Bilgi", $"Gün {p.day}  ·  {DayNightCycle.Clock(p.hour)}  ·  Seviye {p.level}", 22, Color.white, TextAnchor.UpperLeft)
                    .rectTransform.Fill(20, 40, 20, 0);
                UIKit.Text(card.rectTransform, "Para", UIKit.Money(p.money), 30, p.money < 0 ? UIKit.Bad : Color.white, TextAnchor.UpperRight, FontStyle.Bold)
                    .rectTransform.Fill(20, 30, 20, 0);
                float bw = 145;
                void Mini(float x, Sprite icon, float v, Color c)
                {
                    UIKit.Icon(card.rectTransform, icon, c, 22, new Vector2(x + 11, 30), new Vector2(0, 0));
                    UIKit.Bar(card.rectTransform, "Bar", new Color(1, 1, 1, 0.12f), c, out var f).Place(new Vector2(0, 0), new Vector2(0, 0.5f), new Vector2(x + 28, 30), new Vector2(bw - 40, 8));
                    UIKit.SetBar(f, v);
                }
                Mini(20, Icons.Food(), p.hunger / 100f, Mats.Hex("ffb14a"));
                Mini(20 + bw + 10, Icons.Moon(), p.energy / 100f, Mats.Hex("8fb6ff"));
                Mini(20 + (bw + 10) * 2, Icons.Wrench(), p.scooterHealth / 100f, Mats.Hex("7ee08a"));
                y -= 176;
            }
            else y -= 20;

            void MenuButton(string text, Sprite icon, bool primary, Action a)
            {
                var b = UIKit.Button(mainMenu, "", primary ? UIKit.Accent : Dark, Color.white, () => a(), 30, 16);
                var rt = ((RectTransform)b.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(112, y), new Vector2(500, 76));
                UIKit.Icon(rt, icon, Color.white, 34, new Vector2(42, 0), new Vector2(0, 0.5f));
                UIKit.Text(rt, "Yazi", text, 28, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, false).rectTransform.Fill(80, 0, 10, 0);
                y -= 90;
            }
            if (hasSave) MenuButton("DEVAM ET", Icons.Play(), true, StartFromMenu);
            MenuButton("YENİ OYUN", Icons.Plus(), !hasSave, () =>
            {
                if (hasSave) Confirm("Yeni oyun başlasın mı?", "Kayıtlı oyunun silinecek. Bu geri alınamaz.", "SİL VE BAŞLA", () => gm.NewGame());
                else StartFromMenu();
            });
            MenuButton("NASIL OYNANIR", Icons.Info(), false, () => { controls.gameObject.SetActive(true); controls.SetAsLastSibling(); });
            MenuButton("AYARLAR", Icons.Gear(), false, OpenSettings);
            MenuButton("ÇIKIŞ", Icons.Exit(), false, Quit);

            // ipucu kartı (sağ alt)
            var tip = UIKit.Image(mainMenu, "Ipucu", new Color(0.04f, 0.05f, 0.08f, 0.78f), null, 18);
            tip.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 40), new Vector2(560, 110));
            UIKit.Image(tip.rectTransform, "Serit", UIKit.Accent, null, 4).rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(6, 74));
            UIKit.Text(tip.rectTransform, "Etiket", "İPUCU", 17, UIKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform.Fill(36, 14, 20, 0);
            UIKit.Text(tip.rectTransform, "Metin", Tips[UnityEngine.Random.Range(0, Tips.Length)], 21, Color.white, TextAnchor.UpperLeft).rectTransform.Fill(36, 40, 20, 10);

            var credit = UIKit.Text(mainMenu, "Surum", "Prototip v0.2  ·  Unity 6", 18, UIKit.Soft, TextAnchor.MiddleLeft);
            credit.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(112, 34), new Vector2(600, 30));
            controls.SetAsLastSibling();
        }

        public void StartFromMenu()
        {
            if (!MainMenuOpen) return;
            MainMenuOpen = false;
            Close(mainMenu);
            Close(settings);
            Close(confirm);
            gm.player.inputEnabled = true;
            gm.camRig.menuMode = false;
            onMainMenuStart?.Invoke();
        }

        void Confirm(string title, string text, string yes, Action onYes)
        {
            Close(confirm);
            confirm = Overlay("Onay", 0.7f);
            var w = Window(confirm, new Vector2(640, 300), UIKit.PanelSolid);
            UIKit.Text(w, "Baslik", title, 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(600, 50));
            UIKit.Text(w, "Metin", text, 22, UIKit.Soft, TextAnchor.MiddleCenter).rectTransform
                .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(580, 60));
            Btn(w, yes, Mats.Hex("b03a2e"), () => { Close(confirm); onYes(); }, new Vector2(-140, -190), new Vector2(250, 62), 22);
            Btn(w, "VAZGEÇ", Dark, () => Close(confirm), new Vector2(140, -190), new Vector2(250, 62), 22);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ ayarlar

        void OpenSettings()
        {
            Close(settings);
            settings = Overlay("Ayarlar", 0.65f);
            var w = Dialog(settings, new Vector2(760, 650), "AYARLAR", "Ses, kamera ve görüntü", Icons.Gear(), Mats.Hex("3a4150"));
            float y = -130;
            void Row(string label, string hint)
            {
                UIKit.Text(w, "Ad", label, 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, y), new Vector2(300, 34));
                UIKit.Text(w, "Not", hint, 17, UIKit.Soft, TextAnchor.MiddleLeft).rectTransform
                    .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, y - 30), new Vector2(330, 26));
            }
            Row("Ses düzeyi", "Tüm oyun sesleri");
            var s1 = UIKit.Slider(w, 0f, 1f, GameSettings.Volume, GameSettings.SetVolume);
            ((RectTransform)s1.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, y - 10), new Vector2(320, 40));
            y -= 90;
            Row("Kamera hassasiyeti", "Sağ tıkla etrafa bakarken");
            var s2 = UIKit.Slider(w, 0.3f, 2.5f, GameSettings.MouseSensitivity, GameSettings.SetSensitivity);
            ((RectTransform)s2.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, y - 10), new Vector2(320, 40));
            y -= 90;
            void Toggle(string label, string hint, bool value, Action<bool> set)
            {
                Row(label, hint);
                Button b = null;
                bool v = value;
                b = UIKit.Button(w, v ? "AÇIK" : "KAPALI", v ? UIKit.Good * 0.8f : Dark, Color.white, () =>
                {
                    v = !v;
                    set(v);
                    b.GetComponentInChildren<Text>().text = v ? "AÇIK" : "KAPALI";
                    b.GetComponent<Image>().color = v ? UIKit.Good * 0.8f : Dark;
                }, 22, 12);
                ((RectTransform)b.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, y - 4), new Vector2(180, 52));
                y -= 90;
            }
            // grafik kalitesi: zayıf bilgisayarda kare hızını belirleyen ayar
            Row("Grafik kalitesi", "Düşük: zayıf bilgisayar / laptop için");
            var qButtons = new Button[3];
            string[] qNames = { "DÜŞÜK", "ORTA", "YÜKSEK" };
            void PaintQuality()
            {
                for (int i = 0; i < 3; i++)
                    qButtons[i].GetComponent<Image>().color = (int)GameSettings.Quality == i ? UIKit.Accent : Dark;
            }
            for (int i = 0; i < 3; i++)
            {
                int q = i;
                qButtons[i] = UIKit.Button(w, qNames[i], Dark, Color.white, () =>
                {
                    GameSettings.SetQuality((GameSettings.GraphicsQuality)q);
                    PaintQuality();
                }, 18, 10);
                ((RectTransform)qButtons[i].transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40 - (2 - i) * 112, y - 4), new Vector2(104, 52));
            }
            PaintQuality();
            y -= 90;
            Toggle("Gölgeler", "Kapatmak performansı artırır", GameSettings.Shadows, GameSettings.SetShadows);
            Toggle("Tam ekran", "Pencere / tam ekran", GameSettings.Fullscreen, GameSettings.SetFullscreen);
            Btn(w, "TAMAM", UIKit.Accent, () => Close(settings), new Vector2(0, -576), new Vector2(260, 56));
        }

        // ------------------------------------------------------------------ duraklatma

        void TogglePause()
        {
            if (Active(pause))
            {
                Close(pause);
                return;
            }
            pause = Overlay("Duraklat");
            var w = Window(pause, new Vector2(520, 640), UIKit.PanelSolid);
            UIKit.Text(w, "Baslik", "DURAKLATILDI", 44, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(480, 60));
            float y = -120;
            void B(string t, Color c, Action a) { Btn(w, t, c, a, new Vector2(0, y), new Vector2(400, 66)); y -= 82; }
            B("DEVAM", UIKit.Accent, () => Close(pause));
            B("KAYDET", Mats.Hex("2e6fd6"), () => gm.SaveGame());
            B("NASIL OYNANIR", Dark, () => { controls.gameObject.SetActive(true); controls.SetAsLastSibling(); });
            B("AYARLAR", Dark, OpenSettings);
            B("ANA MENÜ", Dark, () => { gm.SaveGame(); gm.ReloadToMenu(); });
            B("ÇIKIŞ", Mats.Hex("6a2a2a"), () => { gm.SaveGame(); Quit(); });
            controls.SetAsLastSibling();
        }

        void BuildControls()
        {
            controls = Overlay("Kontroller", 0.75f);
            var w = Dialog(controls, new Vector2(1180, 760), "NASIL OYNANIR", "Tuşlar ve temel bilgiler", Icons.Info(), Mats.Hex("3a4150"));
            string[,] keys =
            {
                { "W / S", "Gaz / fren - geri (yürürken ileri / geri)" }, { "A / D", "Sola / sağa dön" }, { "SPACE", "El freni" },
                { "SHIFT", "Nitro (yürürken koş)" }, { "Q", "Marş" }, { "F", "Motordan in / bin" },
                { "E", "Etkileşim: paket, sepet, raf, kasa, yatak..." }, { "TAB", "Telefon (Paketçi, Çanta...)" },
                { "M", "Harita" }, { "V", "Birinci / üçüncü şahıs" }, { "Sağ tık", "Etrafa bak" }, { "H", "Korna" },
                { "R", "Motoru yola geri al" }, { "ESC", "Menü / pencereyi kapat" }
            };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                float y = -126 - i * 40;
                var chip = UIKit.Image(w, "Tus", new Color(1, 1, 1, 0.08f), null, 8);
                chip.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, y), new Vector2(120, 34));
                UIKit.Text(chip.transform, "T", keys[i, 0], 19, Mats.Hex("ffb35a"), TextAnchor.MiddleCenter, FontStyle.Bold, false).rectTransform.Fill();
                UIKit.Text(w, "Is", keys[i, 1], 20, Color.white).rectTransform
                    .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(176, y), new Vector2(420, 34));
            }
            string guide =
                "<b><color=#ffb35a>Gündüz</color></b>  Telefondan (TAB) Paketçi siparişi kabul et. Restoranda motordan in (F), paketi al (E), " +
                "motorun sepetine koy, müşteriye götür.\n\n" +
                "<b><color=#c9a6ff>Gece</color></b>  Gölge uygulaması açılır. Kaçak paketlerle polise görünme; kovalamacada gözden kaybol.\n\n" +
                "<b><color=#7ee08a>Motor</color></b>  Kazalarda yıpranır. %10 altında marş zor tutar ve stop eder; %0'da çalışmaz: " +
                "haritadaki tamirciye it.\n\n" +
                "<b><color=#ffb14a>Açlık ve uyku</color></b>  Marketlerde raflardan seç, kasada öde; Çanta'dan ye. Evde yatakta uyu. " +
                "Aç ya da uykusuz kalırsan yavaşlarsın, sonunda bayılırsın.\n\n" +
                "<b><color=#8fb6ff>Şehir</color></b>  Trafik ışıklarına dikkat. Okul önünde kasis var. Bağlar tepesi yokuşlu, " +
                "çapraz bulvar doğuya kestirme.";
            UIKit.Text(w, "Rehber", guide, 20, UIKit.Soft, TextAnchor.UpperLeft).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(630, -126), new Vector2(510, 560));
            Btn(w, "TAMAM", UIKit.Accent, () => controls.gameObject.SetActive(false), new Vector2(0, -690), new Vector2(260, 52));
            controls.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ garaj / bilgisayar

        public void OpenHome()
        {
            if (Active(home)) return;
            gm.player.Stop();
            home = Overlay("Ev");
            RebuildHome();
        }

        void RebuildHome()
        {
            UIKit.Clear(home);
            var p = gm.profile;
            var w = Dialog(home, new Vector2(1120, 660), "GARAJ VE BİLGİSAYAR", $"Gün {p.day}  ·  {DayNightCycle.Clock(p.hour)}  ·  {UIKit.Money(p.money)}", Icons.Home(), Mats.Hex("2e6fd6"));

            // sol: durum ve kayıt
            var left = UIKit.Image(w, "Sol", new Color(1, 1, 1, 0.04f), null, 16).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -120), new Vector2(430, 440));
            UIKit.Text(left, "Baslik", "DURUM", 24, Mats.Hex("ffb35a"), TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -12), new Vector2(380, 40));
            StatBar(left, new Vector2(20, -62), 390, Icons.Wrench(), "Motor", p.scooterHealth / 100f, Mats.Hex("7ee08a"));
            StatBar(left, new Vector2(20, -112), 390, Icons.Fuel(), "Yakıt", p.fuel / gm.mods.tankLiters, Mats.Hex("ff9a1f"));
            StatBar(left, new Vector2(20, -162), 390, Icons.Food(), "Tokluk", p.hunger / 100f, Mats.Hex("ffb14a"));
            StatBar(left, new Vector2(20, -212), 390, Icons.Moon(), "Enerji", p.energy / 100f, Mats.Hex("8fb6ff"));
            string note = p.scooterHealth < 99.5f
                ? $"Motor tamiri tamircide yapılır (haritada sarı anahtar simgesi): ~{Mathf.CeilToInt((100 - p.scooterHealth) * InteractionSystem.RepairPerPoint)} TL."
                : "Motorun sağlam. Kaza yapmamaya çalış!";
            UIKit.Text(left, "Not", note + $"\nKira her sabah 06:00'da kesilir ({DayNightCycle.Rent} TL).", 18, UIKit.Soft, TextAnchor.UpperLeft)
                .rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -262), new Vector2(390, 90));
            var save = UIKit.Button(left, "OYUNU KAYDET", Mats.Hex("2e6fd6"), Color.white, () => gm.SaveGame(), 22, 12);
            ((RectTransform)save.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(390, 58));

            // sağ: garaj
            var right = UIKit.Image(w, "Sag", new Color(1, 1, 1, 0.04f), null, 16).rectTransform
                .Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -120), new Vector2(600, 440));
            UIKit.Text(right, "Baslik", "MOTOR YÜKSELTMELERİ", 24, Mats.Hex("ffb35a"), TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -12), new Vector2(560, 40));
            for (int i = 0; i < Upgrades.Count; i++)
            {
                var def = Upgrades.Defs[i];
                int lvl = p.UpgradeLevel(i);
                float ry = -66 - i * 118;
                var row = UIKit.Image(right, "Satir", new Color(0, 0, 0, 0.25f), null, 12).rectTransform
                    .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, ry), new Vector2(560, 104));
                UIKit.Text(row, "Ad", $"{def.name}  <color=#c8ccd6>Sv {lvl}/{def.costs.Length}</color>", 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -10), new Vector2(370, 34));
                UIKit.Text(row, "Aciklama", def.desc, 18, UIKit.Soft).rectTransform
                    .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -52), new Vector2(370, 34));
                int index = i;
                if (lvl >= def.costs.Length)
                {
                    UIKit.Text(row, "Max", "TAMAM", 20, UIKit.Good, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                        .Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(150, 56));
                }
                else
                {
                    int cost = def.costs[lvl];
                    bool can = p.money >= cost;
                    var b = UIKit.Button(row, $"{cost} TL", can ? Mats.Hex("1e9e50") : Mats.Hex("44464d"), Color.white, () =>
                    {
                        if (!gm.SpendMoney(cost)) { GameEvents.RaiseNotice("Paran yetmiyor.", NoticeType.Bad); return; }
                        gm.profile.upgrades[index]++;
                        gm.RecalcMods();
                        GameEvents.RaiseNotice($"{def.name} yükseltildi!", NoticeType.Good);
                        AudioSynth.PlayUI(AudioSynth.Cash(), 0.35f);
                        RebuildHome();
                    }, 22, 12);
                    ((RectTransform)b.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(150, 56));
                }
            }
            Btn(w, "KAPAT", UIKit.Accent, () => Close(home), new Vector2(0, -582), new Vector2(320, 58));
        }

        // ------------------------------------------------------------------ uyku

        public void OpenSleep()
        {
            if (Active(sleep)) return;
            gm.player.Stop();
            sleep = Overlay("Uyku", 0.7f);
            var p = gm.profile;
            float Hours(float targetHour)
            {
                float h = (targetHour - p.hour + 24f) % 24f;
                return h < 0.1f ? 24f : h;
            }
            // 07:00 / 20:00'a kadar seçenekleri sadece makul sürede (≤12 saat) ve kısa seçeneklerle çakışmıyorsa
            var opts = new List<(string label, float target)>
            {
                ("2 saat kestir", p.hour + 2f), ("4 saat uyu", p.hour + 4f), ("8 saat uyu", p.hour + 8f)
            };
            if (Hours(7f) > 4.5f && Hours(7f) <= 12f) opts.Add(("Sabaha kadar uyu (07:00)", 7f));
            if (Hours(20f) > 4.5f && Hours(20f) <= 12f) opts.Add(("Akşama kadar uyu (20:00)", 20f));
            float noteY = -240 - (opts.Count - 1) * 70 - 58 - 14;
            float height = -noteY + 30 + 16 + 52 + 30;
            var w = Dialog(sleep, new Vector2(700, height), "UYKU", $"Saat {DayNightCycle.Clock(p.hour)}  ·  Uyurken saat başına +12 enerji", Icons.Moon(), Mats.Hex("3b3f8f"));
            StatBar(w, new Vector2(40, -124), 620, Icons.Moon(), "Enerji", p.energy / 100f, Mats.Hex("8fb6ff"));
            StatBar(w, new Vector2(40, -172), 620, Icons.Food(), "Tokluk", p.hunger / 100f, Mats.Hex("ffb14a"));
            bool busy = gm.jobs.active.Count > 0;
            float y = -240;
            void Option(string label, float targetHour)
            {
                float hours = Hours(targetHour);
                var b = UIKit.Button(w, $"{label}   <color=#c8d6ff>({hours:0.#} saat)</color>", busy ? Mats.Hex("44464d") : Mats.Hex("2e4a9e"), Color.white, () =>
                {
                    if (gm.jobs.active.Count > 0) { GameEvents.RaiseNotice("Elinde iş varken uyuyamazsın.", NoticeType.Bad); return; }
                    gm.time.SkipTo(targetHour % 24f);
                    gm.needs.Slept(hours);
                    gm.SaveGame();
                    GameEvents.RaiseBanner(targetHour % 24f < 12f && targetHour % 24f >= 5f ? "GÜNAYDIN" : "İYİ UYKULAR", Color.white);
                    Close(sleep);
                }, 22, 12);
                ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(620, 58));
                y -= 70;
            }
            foreach (var o in opts) Option(o.label, o.target);
            UIKit.Text(w, "Not", busy ? "Elinde iş varken uyuyamazsın." : $"Uyurken oyun kaydedilir. Kira 06:00'da kesilir ({DayNightCycle.Rent} TL).", 18, UIKit.Soft, TextAnchor.MiddleCenter)
                .rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, noteY), new Vector2(620, 30));
            Btn(w, "VAZGEÇ", Dark, () => Close(sleep), new Vector2(0, noteY - 46), new Vector2(260, 52), 22);
        }

        // ------------------------------------------------------------------ çanta / buzdolabı

        public void OpenInventory(string title = "Çanta")
        {
            if (Active(inventory)) Close(inventory);
            inventory = Overlay("Canta", 0.6f);
            openFrame = Time.frameCount;
            RebuildInventory(title);
        }

        void RebuildInventory(string title)
        {
            UIKit.Clear(inventory);
            var p = gm.profile;
            var w = Dialog(inventory, new Vector2(760, 720), CityGenerator.UpperTR(title), "Yiyecek ve içecekler  ·  E veya ESC ile kapat", Icons.Bag(), Mats.Hex("b5523b"));
            StatBar(w, new Vector2(40, -120), 320, Icons.Food(), "Tokluk", p.hunger / 100f, Mats.Hex("ffb14a"));
            StatBar(w, new Vector2(400, -120), 320, Icons.Moon(), "Enerji", p.energy / 100f, Mats.Hex("8fb6ff"));
            var list = ScrollList(w, 30, 180, 30, 90);
            if (p.inventory.Count == 0)
            {
                var t = UIKit.Text(list, "Bos", "Çantan boş. Marketlerde raflardan seç, kasada öde.\nBenzinlikte ve şehirde marketler var (haritada mor sepet simgesi).", 21, UIKit.Soft, TextAnchor.MiddleCenter);
                UIKit.Height(t, 120);
            }
            foreach (var inv in p.inventory.ToArray())
            {
                var it = ShopCatalog.Get(inv.id);
                if (it == null) continue;
                bool drink = it.category == "İçecekler";
                ItemRow(list, it, $"x{inv.count}", drink ? "İÇ" : "YE", UIKit.Good * 0.8f, () =>
                {
                    gm.market.Eat(it.id);
                    RebuildInventory(title);
                });
            }
            Btn(w, "KAPAT", UIKit.Accent, () => Close(inventory), new Vector2(0, -650), new Vector2(260, 52), 22);
        }

        /// <summary>Ürün satırı: ad, etkisi, sağda bilgi ve buton.</summary>
        void ItemRow(RectTransform list, ShopItem it, string info, string btn, Color btnColor, Action onClick, string btn2 = null, Action onClick2 = null)
        {
            var row = UIKit.Image(list, "Urun", new Color(1, 1, 1, 0.05f), null, 12);
            UIKit.Height(row, 72);
            var rt = row.rectTransform;
            // bilgi sütunu (fiyat, "1 x 12 = 12 TL") tek satıra sığsın: genişliği ada değil bilgiye ver
            float infoRight = btn2 != null ? 236 : 150, infoW = 190, nameInset = infoRight + infoW + 8;
            UIKit.Text(rt, "Ad", it.name, 23, Color.white, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform.Fill(18, 10, nameInset, 0);
            string eff = (it.hunger > 0 ? $"Tokluk +{it.hunger:0}" : "") + (it.energy > 0 ? $"{(it.hunger > 0 ? "  ·  " : "")}Enerji +{it.energy:0}" : "");
            UIKit.Text(rt, "Etki", eff, 18, UIKit.Soft, TextAnchor.LowerLeft).rectTransform.Fill(18, 0, nameInset, 10);
            UIKit.Text(rt, "Bilgi", info, 22, Color.white, TextAnchor.MiddleRight, FontStyle.Bold).rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-infoRight, 0), new Vector2(infoW, 40));
            var b = UIKit.Button(rt, btn, btnColor, Color.white, () => onClick(), 20, 10);
            ((RectTransform)b.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(btn2 != null ? 100 : 120, 48));
            if (btn2 != null)
            {
                var b2 = UIKit.Button(rt, btn2, Dark, Color.white, () => onClick2(), 22, 10);
                ((RectTransform)b2.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-124, 0), new Vector2(100, 48));
            }
        }

        // ------------------------------------------------------------------ market: raf, kasa, tezgâh

        public void OpenShelf(string category)
        {
            Close(shelf);
            shelf = Overlay("Raf", 0.55f);
            openFrame = Time.frameCount;
            RebuildShelf(category);
        }

        void RebuildShelf(string category)
        {
            UIKit.Clear(shelf);
            var mk = gm.market.Inside;
            var w = Dialog(shelf, new Vector2(760, 720), "RAF: " + CityGenerator.UpperTR(category), (mk != null ? mk.name + "  ·  " : "") + "Seç, sonra kasada öde  ·  E ile kapat",
                Icons.Basket(), mk != null ? mk.brand * 0.85f + new Color(0, 0, 0, 1) : Mats.Hex("1f8f4e"));
            var list = ScrollList(w, 30, 120, 30, 150);
            foreach (var it in ShopCatalog.InCategory(category))
            {
                var item = it;
                int n = gm.market.BasketCount(it.id);
                ItemRow(list, it, $"{it.price} TL" + (n > 0 ? $"  <color=#7ee08a>x{n}</color>" : ""), "+ EKLE", UIKit.Accent, () =>
                {
                    gm.market.AddToBasket(item.id);
                    RebuildShelf(category);
                }, n > 0 ? "-" : null, n > 0 ? () => { gm.market.RemoveFromBasket(item.id); RebuildShelf(category); } : null);
            }
            var foot = UIKit.Image(w, "Sepet", new Color(0, 0, 0, 0.3f), null, 14);
            foot.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 76), new Vector2(700, 62));
            UIKit.Icon(foot.transform, Icons.Basket(), UIKit.Accent, 34, new Vector2(34, 0), new Vector2(0, 0.5f));
            UIKit.Text(foot.rectTransform, "Toplam", $"Sepet: {gm.market.basket.Count} ürün  ·  {gm.market.BasketTotal} TL     <color=#c8ccd6>Paran: {UIKit.Money(gm.profile.money)}</color>",
                22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform.Fill(64, 0, 10, 0);
            Btn(w, "TAMAM", UIKit.Accent, () => Close(shelf), new Vector2(0, -652), new Vector2(260, 52), 22);
        }

        public void OpenCheckout()
        {
            Close(checkout);
            checkout = Overlay("Kasa", 0.6f);
            RebuildCheckout();
        }

        void RebuildCheckout()
        {
            UIKit.Clear(checkout);
            var mk = gm.market.Inside;
            var w = Dialog(checkout, new Vector2(760, 740), "KASA", (mk != null ? mk.name : "Market") + "  ·  Kasiyer: \"Hoş geldiniz! Poşet ister misiniz?\"",
                Icons.Wallet(), Mats.Hex("6d4c41"));
            var list = ScrollList(w, 30, 120, 30, 220, 4);
            var grouped = new Dictionary<string, int>();
            foreach (var id in gm.market.basket) grouped[id] = grouped.TryGetValue(id, out int c) ? c + 1 : 1;
            foreach (var kv in grouped)
            {
                var it = ShopCatalog.Get(kv.Key);
                if (it == null) continue;
                var id = kv.Key;
                ItemRow(list, it, $"{kv.Value} x {it.price} = {kv.Value * it.price} TL", "ÇIKAR", Dark, () =>
                {
                    gm.market.RemoveFromBasket(id);
                    if (gm.market.basket.Count == 0) Close(checkout);
                    else RebuildCheckout();
                });
            }
            int total = gm.market.BasketTotal;
            bool can = gm.profile.money >= total;
            var sum = UIKit.Image(w, "Toplam", new Color(0, 0, 0, 0.3f), null, 14);
            sum.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(700, 70));
            UIKit.Text(sum.rectTransform, "T", $"TOPLAM  {total} TL", 30, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform.Fill(20, 0, 10, 0);
            UIKit.Text(sum.rectTransform, "P", $"Paran: {UIKit.Money(gm.profile.money)}", 22, can ? UIKit.Soft : UIKit.Bad, TextAnchor.MiddleRight).rectTransform.Fill(10, 0, 20, 0);
            var pay = UIKit.Button(w, can ? $"ÖDE ({total} TL)" : "PARA YETMİYOR", can ? Mats.Hex("1e9e50") : Mats.Hex("44464d"), Color.white, () =>
            {
                if (gm.market.Checkout()) Close(checkout);
                else RebuildCheckout();
            }, 24, 14);
            ((RectTransform)pay.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-150, 40), new Vector2(330, 64));
            var cancel = UIKit.Button(w, "VAZGEÇ", Dark, Color.white, () => Close(checkout), 22, 14);
            ((RectTransform)cancel.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(190, 40), new Vector2(250, 64));
        }

        public void OpenCounterShop(MarketInfo m)
        {
            Close(counter);
            counter = Overlay("Tezgah", 0.55f);
            openFrame = Time.frameCount;
            RebuildCounter(m);
        }

        void RebuildCounter(MarketInfo m)
        {
            UIKit.Clear(counter);
            var w = Dialog(counter, new Vector2(760, 740), CityGenerator.UpperTR(m.name), $"Tezgâhtan alışveriş  ·  Paran: {UIKit.Money(gm.profile.money)}  ·  E ile kapat",
                Icons.Basket(), m.brand * 0.85f + new Color(0, 0, 0, 1));
            var list = ScrollList(w, 30, 120, 30, 90);
            foreach (var cat in m.categories)
            {
                var head = UIKit.Text(list, "Reyon", CityGenerator.UpperTR(cat), 18, Mats.Hex("ffb35a"), TextAnchor.LowerLeft, FontStyle.Bold);
                UIKit.Height(head, 32);
                foreach (var it in ShopCatalog.InCategory(cat))
                {
                    var item = it;
                    int have = gm.profile.CountOf(it.id);
                    ItemRow(list, it, (have > 0 ? $"<color=#c8ccd6>çantada {have}</color>  " : "") + $"{it.price} TL", "AL", Mats.Hex("1e9e50"), () =>
                    {
                        gm.market.BuyNow(item.id);
                        RebuildCounter(m);
                    });
                }
            }
            Btn(w, "KAPAT", UIKit.Accent, () => Close(counter), new Vector2(0, -672), new Vector2(260, 52), 22);
        }

        // ------------------------------------------------------------------ beceri ağacı

        public void OpenSkills()
        {
            if (Active(skills)) return;
            skills = Overlay("Beceriler", 0.75f);
            RebuildSkills();
        }

        void RebuildSkills()
        {
            UIKit.Clear(skills);
            var p = gm.profile;
            var w = Window(skills, new Vector2(1500, 860), UIKit.PanelSolid);
            UIKit.Text(w, "Baslik", "BECERİ AĞACI", 48, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -22), new Vector2(600, 64));
            UIKit.Text(w, "Puan", $"Beceri puanı: <color=#ffd25a><b>{p.skillPoints}</b></color>   ·   Seviye {p.level}   ·   XP {p.xp}/{PlayerProfile.XpToNext(p.level)}",
                24, Color.white, TextAnchor.MiddleRight).rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -34), new Vector2(800, 40));
            UIKit.Text(w, "Ipucu", "Teslimat yaptıkça XP kazanır, her seviyede 1 beceri puanı alırsın. Bir beceriyi açmak için üzerine tıkla.",
                19, UIKit.Soft, TextAnchor.MiddleLeft).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(42, -84), new Vector2(1400, 30));

            for (int b = 0; b < 3; b++)
            {
                var branch = (SkillBranch)b;
                var color = SkillTree.BranchColors[b];
                float cx = -490 + b * 490;
                var col = UIKit.Image(w, "Dal", new Color(color.r, color.g, color.b, 0.07f), null, 18).rectTransform
                    .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(cx, -130), new Vector2(460, 640));
                UIKit.Text(col, "Ad", SkillTree.BranchNames[b], 30, color, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(440, 44));
                var defs = SkillTree.All.FindAll(s => s.branch == branch);
                var pos = new Vector2[] { new Vector2(-110, -150), new Vector2(110, -150), new Vector2(-110, -340), new Vector2(110, -340), new Vector2(0, -530) };
                for (int i = 0; i < defs.Count; i++)
                {
                    if (defs[i].requires == null) continue;
                    foreach (var req in defs[i].requires)
                    {
                        int ri = defs.FindIndex(d => d.id == req);
                        if (ri < 0) continue;
                        Vector2 a = pos[ri], c = pos[i];
                        var line = UIKit.Image(col, "Cizgi", p.HasSkill(req) ? color : new Color(1, 1, 1, 0.15f), null, 0);
                        var d = c - a;
                        line.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), (a + c) / 2, new Vector2(d.magnitude, 5));
                        line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    }
                }
                for (int i = 0; i < defs.Count && i < pos.Length; i++) SkillNode(col, defs[i], pos[i], color);
            }
            Btn(w, "KAPAT", UIKit.Accent, () => Close(skills), new Vector2(0, -786), new Vector2(300, 56));
        }

        void SkillNode(RectTransform parent, SkillDef s, Vector2 pos, Color color)
        {
            var p = gm.profile;
            bool owned = p.HasSkill(s.id);
            bool can = SkillTree.CanUnlock(p, s, out string reason);
            Color bg = owned ? color * 0.75f : can ? new Color(0.16f, 0.17f, 0.21f) : new Color(0.11f, 0.11f, 0.13f);
            bg.a = 1;
            var b = UIKit.Button(parent, "", bg, Color.white, () =>
            {
                if (owned) return;
                if (SkillTree.Unlock(gm.profile, s))
                {
                    gm.RecalcMods();
                    GameEvents.RaiseNotice($"Beceri açıldı: {s.name}", NoticeType.Good);
                    AudioSynth.PlayUI(AudioSynth.Ding(), 0.35f);
                    GameEvents.RaiseStatsChanged();
                }
                else GameEvents.RaiseNotice(reason, NoticeType.Bad);
                RebuildSkills();
            }, 18, 14);
            var rt = ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), pos, new Vector2(200, 150));
            if (can && !owned)
            {
                var o = b.gameObject.AddComponent<Outline>();
                o.effectColor = color;
                o.effectDistance = new Vector2(3, -3);
            }
            float a = owned || can ? 1f : 0.55f;
            UIKit.Text(rt, "Ad", s.name, 21, new Color(1, 1, 1, a), TextAnchor.UpperCenter, FontStyle.Bold, false).rectTransform.Fill(8, 12, 8, 0);
            UIKit.Text(rt, "Aciklama", s.desc, 16, new Color(0.85f, 0.87f, 0.9f, a), TextAnchor.MiddleCenter, FontStyle.Normal, false).rectTransform.Fill(10, 44, 10, 36);
            UIKit.Text(rt, "Durum", owned ? "AÇIK" : $"{s.cost} puan", 17, owned ? Color.white : Mats.Hex("ffd25a"), TextAnchor.LowerCenter, FontStyle.Bold, false).rectTransform.Fill(8, 0, 8, 10);
        }

        // ------------------------------------------------------------------ harita

        public void OpenMap() => map.Toggle(true);

        // ------------------------------------------------------------------ yakalanma

        public void ShowBusted(int fine, int bribe, bool canBribe, Action<bool> onChoice)
        {
            Close(busted);
            busted = Overlay("Yakalandin", 0.7f);
            var w = Window(busted, new Vector2(820, 470), Mats.Hex("2a0b0f"));
            UIKit.Text(w, "Baslik", "YAKALANDIN!", 64, Mats.Hex("ff4d4d"), TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(760, 80));
            string text = canBribe
                ? "Polis motorunu aradı ve çantadaki paketi buldu.\nAma memurlardan biri tanıdık çıktı..."
                : "Polis motorunu aradı ve çantadaki paketi buldu.\nPakete el konuldu, ceza kesildi.";
            UIKit.Text(w, "Metin", text, 24, Color.white, TextAnchor.MiddleCenter).rectTransform
                .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(740, 90));
            UIKit.Text(w, "Ceza", $"Ceza: {fine} TL   ·   İtibar ve güven düşer", 22, Mats.Hex("ffb3b3"), TextAnchor.MiddleCenter).rectTransform
                .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -228), new Vector2(740, 40));
            if (canBribe)
            {
                Btn(w, $"Rüşvet ver ({bribe} TL), paket sende kalsın", Mats.Hex("8a6a10"), () => { Close(busted); onChoice(true); }, new Vector2(0, -290), new Vector2(620, 60), 22);
                Btn(w, $"Teslim ol ({fine} TL ceza)", Mats.Hex("5a1a1a"), () => { Close(busted); onChoice(false); }, new Vector2(0, -366), new Vector2(620, 60), 22);
            }
            else Btn(w, $"Cezayı öde ({fine} TL)", Mats.Hex("8a2a2a"), () => { Close(busted); onChoice(false); }, new Vector2(0, -320), new Vector2(520, 66), 24);
        }
    }
}
