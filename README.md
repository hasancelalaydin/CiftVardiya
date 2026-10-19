# Çift Vardiya — Kurye Oyunu (Unity 6.3 LTS, URP)

Gündüz yemek uygulamasında (**Paketçi**) kurye, gece şüpheli bir uygulamada (**Gölge**) kaçak paket taşıyan bir motor kuryesi.

## Nasıl açılır / oynanır
1. Unity Hub → **Add project from disk** → bu klasör (`C:\Users\hasan\UnityProjects\KuryeOyunu`).
2. Editör `Assets/_Kurye/Scenes/Main.unity` sahnesini açar. **Play**'e bas.
3. Kontroller: `W A S D` sür, `SPACE` fren, `SHIFT` boost, `TAB` telefon, `E` etkileşim, `M` harita, `V` kamera, `R` motoru yola al, `H` korna, `ESC` menü.

Menü **Kurye**:
- *Projeyi Kur* — sahne + taban malzemeleri yeniden oluşturur.
- *Windows Build Al* — `Builds/Windows/CiftVardiya.exe`.
- *Otomatik Test (Play)* — oyun kendini oynar, ekran görüntüsü + `rapor.txt` yazar
  (`%USERPROFILE%\AppData\LocalLow\KuryeStudio\Çift Vardiya\autotest`).

## Oyun döngüsü
- **Gündüz (06:00–20:00):** Telefon → Paketçi → siparişi kabul et → restorana git (turuncu) → `E` ile al → müşteriye (yeşil) götür → `E` teslim.
  Hızlı ve hasarsız teslimat = bahşiş + itibar. Geç kalırsan ücret düşer, çok geç kalırsan iptal.
- **Gece (20:00–06:00):** İlk gece "Bilinmeyen Numara" Gölge uygulamasını açar. Depodan (mor) paket al, teslim noktasına (kırmızı) götür.
  Üstünde paket varken polis seni görürse **şüphe** dolar → kovalamaca. Görüş alanından çıkıp süre dolana kadar saklanırsan kaçarsın;
  polisin yanında durursan yakalanırsın (ceza, pakete el konur).
- **Ev (mavi):** uyu (saat atla + kayıt), garajda motor yükselt. **Benzinlik (kırmızı):** yakıt.
- **Kira:** her sabah 06:00'da 120 TL.
- **Beceri ağacı:** XP → seviye → beceri puanı. Dallar: Sürüş, Kuryelik, Gölge.

## Kod yapısı (`Assets/_Kurye/Scripts`)
| Klasör | İçerik |
|---|---|
| `Core/` | `GameManager` (kurucu + ekonomi), `GameEvents` (olaylar), `GameInput`, `SaveSystem`, `AudioSynth` (prosedürel sesler) |
| `World/` | `CityGenerator` (ızgara şehir, mahalleler), `CityData` (`RoadGraph`, `ServicePoint`), `DayNightCycle`, `Builders` (insan/araba/motor) |
| `Player/` | `ScooterController` (arcade sürüş, yakıt, boost), `CameraRig` (1./3. şahıs) |
| `Delivery/` | `DeliveryJob` + `JobFactory`, `JobManager`, `InteractionSystem`, `GpsRoute`, `WorldMarker` |
| `NPC/` | `RoadVehicle` + `TrafficManager`, `PoliceCar` + `PoliceManager`, `Pedestrians` |
| `Progress/` | `PlayerProfile` + `Modifiers`, `SkillTree`, `Upgrades` |
| `UI/` | `UIKit`, `HUD`, `PhoneUI`, `MapUI` (mini + büyük harita), `MenuUI` |
| `Rendering/` | `Mats`, `ProcTex`, `MeshBuilder` (low-poly mesh birleştirme) |
| `Editor/` | `KuryeSetup` (kurulum, build, test menüsü) |
| `Debug/` | `AutoPilot` (otomatik test) |

Her şey koddan üretilir (sahne sadece `GameManager` içerir). Şehir malzeme başına birleştirilmiş mesh'lerle çizilir,
sokak lambalarında gerçek ışık sadece oyuncuya en yakın 14 lambada yanar — performans için.

## Claude ile çalışma (MCP for Unity)
`com.coplaydev.unity-mcp` paketi kurulu. Unity açıkken **Window → MCP for Unity** penceresinden sunucu başlatılır;
`.mcp.json` Claude Code'u `http://localhost:8080/mcp` adresine bağlar.
