using System;
using UnityEngine;
using UnityEngine.UI;

namespace Kurye
{
    /// <summary>Ana menü, duraklatma, ev/garaj, beceri ağacı, yakalanma ekranı ve büyük harita.</summary>
    public class MenuUI : MonoBehaviour
    {
        public bool MainMenuOpen { get; private set; }
        public bool IsModalOpen => Active(pause) || Active(home) || Active(busted) || Active(skills) || Active(controls) || (map != null && map.IsOpen);

        GameManager gm;
        Canvas canvas;
        RectTransform mainMenu, pause, home, busted, skills, controls;
        MapScreen map;
        Action onMainMenuStart;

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
                return;
            }
            if (GameInput.PausePressed)
            {
                if (Active(controls)) controls.gameObject.SetActive(false);
                else if (map.IsOpen) map.Toggle(false);
                else if (Active(skills)) Close(skills);
                else if (Active(home)) Close(home);
                else if (Active(busted)) { }
                else if (gm.phone.IsOpen) gm.phone.Close();
                else TogglePause();
            }
            if (GameInput.MapPressed && !Active(busted) && !Active(pause) && !Active(home))
            {
                if (map.IsOpen) map.Toggle(false);
                else OpenMap();
            }
            bool frozen = Active(pause) || Active(busted) || Active(home) || Active(skills) || map.IsOpen;
            Time.timeScale = frozen ? 0f : 1f;
            AudioListener.pause = Active(pause);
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

        // ------------------------------------------------------------------ ana menü

        public void ShowMainMenu(bool hasSave, Action onStart)
        {
            MainMenuOpen = true;
            onMainMenuStart = onStart;
            gm.player.inputEnabled = false;
            gm.camRig.menuMode = true;
            mainMenu = Overlay("AnaMenu", 0.35f);
            var shade = UIKit.Image(mainMenu, "Golge", new Color(0.03f, 0.03f, 0.06f, 0.75f), null, 0);
            shade.rectTransform.anchorMin = new Vector2(0, 0);
            shade.rectTransform.anchorMax = new Vector2(0.42f, 1);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;

            var title = UIKit.Text(mainMenu, "Baslik", "ÇİFT VARDİYA", 104, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -150), new Vector2(900, 130));
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.5f);
            var sub = UIKit.Text(mainMenu, "Alt", "Gündüz kurye. Gece... başka işler.", 34, Mats.Hex("ffb35a"), TextAnchor.MiddleLeft, FontStyle.Italic);
            sub.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(116, -270), new Vector2(900, 50));

            float y = -400;
            void MenuButton(string text, Color c, Action a)
            {
                var b = UIKit.Button(mainMenu, text, c, Color.white, () => a(), 30, 16);
                ((RectTransform)b.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(116, y), new Vector2(460, 74));
                y -= 92;
            }
            if (hasSave)
                MenuButton($"DEVAM ET  ·  Gün {gm.profile.day}, {UIKit.Money(gm.profile.money)}", Mats.Hex("ff8a1f"), StartFromMenu);
            MenuButton("YENİ OYUN", hasSave ? Mats.Hex("3a3f4a") : Mats.Hex("ff8a1f"), () =>
            {
                if (hasSave) gm.NewGame();
                else StartFromMenu();
            });
            MenuButton("KONTROLLER", Mats.Hex("3a3f4a"), () => controls.gameObject.SetActive(true));
            MenuButton("ÇIKIŞ", Mats.Hex("3a3f4a"), Quit);

            var credit = UIKit.Text(mainMenu, "Surum", "Prototip v0.1  ·  Unity 6", 18, UIKit.Muted, TextAnchor.MiddleLeft);
            credit.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(116, 40), new Vector2(600, 30));
            controls.SetAsLastSibling();
        }

        public void StartFromMenu()
        {
            if (!MainMenuOpen) return;
            MainMenuOpen = false;
            Close(mainMenu);
            gm.player.inputEnabled = true;
            gm.camRig.menuMode = false;
            onMainMenuStart?.Invoke();
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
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
            var w = Window(pause, new Vector2(520, 560), UIKit.PanelSolid);
            UIKit.Text(w, "Baslik", "DURAKLATILDI", 44, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(480, 60));
            float y = -120;
            void B(string t, Color c, Action a) { Btn(w, t, c, a, new Vector2(0, y), new Vector2(400, 66)); y -= 82; }
            B("DEVAM", Mats.Hex("ff8a1f"), () => Close(pause));
            B("KAYDET", Mats.Hex("2e6fd6"), () => gm.SaveGame());
            B("KONTROLLER", Mats.Hex("3a3f4a"), () => controls.gameObject.SetActive(true));
            B("ANA MENÜ", Mats.Hex("3a3f4a"), () => { gm.SaveGame(); gm.ReloadToMenu(); });
            B("ÇIKIŞ", Mats.Hex("6a2a2a"), () => { gm.SaveGame(); Quit(); });
            controls.SetAsLastSibling();
        }

        void BuildControls()
        {
            controls = Overlay("Kontroller", 0.7f);
            var w = Window(controls, new Vector2(700, 700), UIKit.PanelSolid);
            UIKit.Text(w, "Baslik", "KONTROLLER", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(600, 56));
            string[,] keys =
            {
                { "W / S", "Gaz / fren - geri" }, { "A / D", "Sola / sağa dön" }, { "SPACE", "El freni" },
                { "SHIFT", "Boost (nitro)" }, { "E", "Paket al / teslim et / eve gir / yakıt" }, { "TAB", "Telefon" },
                { "M", "Harita" }, { "V", "Birinci / üçüncü şahıs kamera" }, { "Sağ tık", "Etrafa bak" },
                { "Tekerlek", "Kamera uzaklığı" }, { "H", "Korna" }, { "R", "Motoru yola geri al" }, { "ESC", "Menü" }
            };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                float y = -100 - i * 40;
                UIKit.Text(w, "Tus", keys[i, 0], 22, Mats.Hex("ffb35a"), TextAnchor.MiddleRight, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(-30, y), new Vector2(240, 36));
                UIKit.Text(w, "Is", keys[i, 1], 22, Color.white).rectTransform
                    .Place(new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(0, y), new Vector2(380, 36));
            }
            Btn(w, "TAMAM", Mats.Hex("ff8a1f"), () => controls.gameObject.SetActive(false), new Vector2(0, -620), new Vector2(260, 56));
            controls.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ ev ve garaj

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
            var w = Window(home, new Vector2(1100, 640), UIKit.PanelSolid);
            UIKit.Text(w, "Baslik", "EVİN", 48, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -24), new Vector2(400, 64));
            UIKit.Text(w, "Durum", $"Gün {p.day}  ·  {DayNightCycle.Clock(p.hour)}  ·  {UIKit.Money(p.money)}", 24, UIKit.Muted, TextAnchor.MiddleRight).rectTransform
                .Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -34), new Vector2(600, 40));

            // sol: dinlen
            var left = UIKit.Image(w, "Sol", new Color(1, 1, 1, 0.04f), null, 16).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -110), new Vector2(430, 420));
            UIKit.Text(left, "Baslik", "DİNLEN", 26, Mats.Hex("ffb35a"), TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -12), new Vector2(380, 40));
            bool busy = gm.jobs.active.Count > 0;
            float y = -70;
            void Sleep(string label, float hour)
            {
                var b = UIKit.Button(left, label, busy ? Mats.Hex("44464d") : Mats.Hex("2e6fd6"), Color.white, () =>
                {
                    if (gm.jobs.active.Count > 0) { GameEvents.RaiseNotice("Önce elindeki işi bitir.", NoticeType.Bad); return; }
                    gm.time.SkipTo(hour);
                    gm.SaveGame();
                    GameEvents.RaiseBanner(hour < 12 ? "GÜNAYDIN" : "İYİ AKŞAMLAR", Color.white);
                    RebuildHome();
                }, 22, 12);
                ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(390, 62));
                y -= 76;
            }
            Sleep("Sabaha kadar uyu (07:00)", 7f);
            Sleep("Akşama kadar uyu (20:00)", 20f);
            var save = UIKit.Button(left, "Oyunu kaydet", Mats.Hex("3a3f4a"), Color.white, () => gm.SaveGame(), 22, 12);
            ((RectTransform)save.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(390, 62));
            UIKit.Text(left, "Not", busy ? "Elinde iş varken uyuyamazsın." : $"Kira her sabah 06:00'da kesilir ({DayNightCycle.Rent} TL).\nUyurken oyun kaydedilir.", 18, UIKit.Muted, TextAnchor.UpperLeft)
                .rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, 14), new Vector2(390, 80));

            // sağ: garaj
            var right = UIKit.Image(w, "Sag", new Color(1, 1, 1, 0.04f), null, 16).rectTransform
                .Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -110), new Vector2(580, 420));
            UIKit.Text(right, "Baslik", "GARAJ  ·  MOTOR YÜKSELTMELERİ", 26, Mats.Hex("ffb35a"), TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -12), new Vector2(540, 40));
            for (int i = 0; i < Upgrades.Count; i++)
            {
                var def = Upgrades.Defs[i];
                int lvl = p.UpgradeLevel(i);
                float ry = -70 - i * 112;
                var row = UIKit.Image(right, "Satir", new Color(0, 0, 0, 0.25f), null, 12).rectTransform
                    .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, ry), new Vector2(540, 100));
                UIKit.Text(row, "Ad", $"{def.name}  <color=#ffffff88>Sv {lvl}/{def.costs.Length}</color>", 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -10), new Vector2(360, 34));
                UIKit.Text(row, "Aciklama", def.desc, 18, UIKit.Muted).rectTransform
                    .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -50), new Vector2(360, 34));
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
            Btn(w, "DIŞARI ÇIK", Mats.Hex("ff8a1f"), () => Close(home), new Vector2(0, -560), new Vector2(320, 60));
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
                19, UIKit.Muted, TextAnchor.MiddleLeft).rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(42, -84), new Vector2(1400, 30));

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
                // bağlantı çizgileri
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
            Btn(w, "KAPAT", Mats.Hex("ff8a1f"), () => Close(skills), new Vector2(0, -786), new Vector2(300, 56));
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
            UIKit.Text(rt, "Aciklama", s.desc, 16, new Color(1, 1, 1, 0.75f * a), TextAnchor.MiddleCenter, FontStyle.Normal, false).rectTransform.Fill(10, 44, 10, 36);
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
