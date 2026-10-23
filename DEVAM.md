# Laptopta devam etmek için
1. **Unity Hub** kur (unity.com/download), Unity hesabınla giriş yap, ücretsiz Personal lisansı al.
2. Hub → Installs → **Unity 6000.3.26f1** (6.3 LTS) kur. Sürüm aynı olmalı.
3. Projeyi indir: `git clone https://github.com/hasancelalaydin/KuryeOyunu.git`, sonra klasörde
   `git checkout fix/remove-iap-package` (son çalışma bu dalda; main'e henüz birleştirilmedi).
4. Hub → Add → *Add project from disk* → klonlanan klasör. İlk açılış paketleri indirir (birkaç dakika).
5. `Assets/_Kurye/Scenes/Main.unity` açılır → **Play**.
6. Claude ile devam: oturumu bu klasörde aç, "DEVAM.md'den devam et" de.
   - Hızlı derleme kontrolü: `powershell -File Tools\check.ps1 -Editor`
   - Ses analizi: `uv run --no-project --with numpy --with matplotlib python Tools\analyze_audio.py <test klasörü>`
   - MCP for Unity için `uv` gerekir (`.mcp.json` hazır).
   - Hub Microsoft Store sürümüyse ve editör "No valid Unity Editor license" derse: lisans dosyasını
     `%LOCALAPPDATA%\Packages\UnityTechnologies.UnityHub_*\LocalCache\Local\Unity\licenses` → `%LOCALAPPDATA%\Unity\licenses` kopyala.

# Kaldığımız yer (24.10.2026, masaüstü) — dal: fix/remove-iap-package

## 18 maddelik istek (bu oturum)
- Yol: okul önü geçitleri de beyaz; çapraz bulvar kavşaklarında yollar 17 m geriden başlar, arası düz asfalt
  (`DiagTrim`, `DiagJunctionPatch`) — bulvar çizgileri caddelerin üstüne binmiyor.
- Köprü: dere duvarı ve kenar taşı cadde geçişlerinde yolun altında kalıyor (yolda iki şerit görünmüyor).
- Kasis artık tetik bölgesi (`SpeedBump`): sarsıntı + hız %20 düşer, motor hasarı en fazla %5.
- Rögar kapakları: aynı caddede %24-32 ve %68-76, şehirde birbirine 15 m'den yakın kapak yok.
- Havada asılı lamba: ara sokak ampul ipleri avlunun üstünden geçiyordu; artık sadece iki yanında bina olan yerde.
- Polis kovalarken bina/direk içine giremez (`RoadVehicle.solidGuard` + `CheckBox`), doğrudan sürmeden önce
  araç genişliğinde `SphereCast`; takılırsa rota yeniler, 2.5 sn çıkamazsa en yakın şeride alınır.
- Sahil (doğu, `Zone.Sahil`, bloklar x 7-8 / z 3-5): 9-17 katlı kuleler (kaide dükkân ya da camlı lobi, helipad/anten),
  avluda havuz. Kumsalda yürüyüş yolu (yaya halkası), palmiyeler, şemsiye/şezlong, cankurtaran kulesi, voleybol,
  Plaj Büfe (kapıdan alışveriş), iskele ve yelkenliler, güneşlenenler; plaj müşterileri (şemsiye no) ve gece teslim noktaları.
- Trafik 40 → 62 araç: motosiklet, kurye motoru (farklı renk çantalı), pikap, dolmuş eklendi.
- Yakalanma: ceza en az 500 TL; karakola götürülürsün (2 saat geçer), kapının önünde yaya bırakılırsın,
  motor otoparkta sarı MOTOR yerinde (`PoliceStationBlock` blok (5,6), `GameManager.TakeToStation`). Rüşvette yerinde kalırsın.
- Motor itilirken sürücü iner, gidondan tutup yanında yürür (`ScooterController.UpdatePusher`).
- Telefon > Banka: 250/500/1000 kredi (limit 500 + seviye x 250, en çok 3000), borç %20 fazlası; 100/500/tamamı öde.
- Benzinlik: oto yıkama, hava-su, tüp kafesi, buz dolabı, otomat, ATM, yağ rafı, park yerleri, yön okları, ikinci tabela.
- Paket sağ elde bacağın yanında (kolla sallanır). Motor çantası turuncu, beyaz rozet içinde motor logosu (yazısız).
- Harita: sol tık işaret koy (GPS sarı rota, 3D işaret), sağ tık / işarete tık kaldır; varınca kalkar. Karakol simgesi.
- Tamirhane garajı (`MechanicGarage`, bloklar (2,5) ve (6,4)): motorla içeri girilir, lift bölmesinde E ile ustaya
  tamir ettirilir, usta çalışır. Eski vitrinli tamirciler kaldırıldı.
- Ev: Nuri Bey Apt. (blok (1,1) doğu kenarı), 2. kat daire; iki kollu merdiven (rampa çarpışmalı), daire kapısı E ile
  açılır/kapanır (`HomeDoor`), zeminde garaj kapısı.
- Otomatik test yeni kontrolleri: kasis hasarı, itme, paket pozu, çanta logosu, sahil, apartman, kapı ve merdiven,
  tamirhane içi, karakol, banka, harita işareti.

## Önceki oturum (masaüstü PC, RTX 4060)
- Laptoptaki son iki değişiklik test edildi: kask vizörü ve tepe (Yokuş: arazi farkı 0,04 m) düzgün; otomatik test 0 hata.
- Performans (asıl sorun çizim çağrısı sayısıydı, üçgen değil):
  - `Rendering/Palette.cs`: düz renkli (Mats.Lit) tüm geometri tek palet dokusundan renk alır; `BatchSet.Flush` bunları
    yüzey türü başına tek mesh'te birleştirir. Kişiler 12 → 5 parça, hareketli araçlar ~7 → ~3 parça (palet).
  - Aynı renkteki tabelalar ortak neon malzemesi (`CityGenerator.Neon`).
  - Kişiler `Detail` katmanında (11); kalite Orta/Düşük'te uzaktan çizilmez (`camera.layerCullDistances`).
  - Ayarlar → **Grafik kalitesi** Düşük/Orta/Yüksek (`GameSettings`), ilk açılışta ekran kartına göre otomatik
    (tümleşik/<2.5 GB → Düşük, <6 GB → Orta). Düşük: render ölçeği 0.8, gölge yok; Orta: 2 kademe, 32 m gölge.
  - Ölçüm (1080p, sınırsız FPS, `Tools\autotest.ps1 -Uncapped [-Quality 0|1|2]`): sürüşte batch 3155 → 1877,
    FPS Yüksek 318 → 380, gece 318 → 383; Düşük: 458 / 463. Rapor CPU/GPU ms ve görünür yük dağılımını da yazar.
- Oynanacak exe derlendi: `Builds\Windows\CiftVardiya.exe` (git'te yok, her bilgisayarda yeniden derlenir).

## Sıradaki adımlar
1. Laptopta çek, exe'yi derle, oyna: FPS'e bak (önceden sürüş ~77). Gerekirse Ayarlar → Grafik kalitesi Orta/Düşük.
   Laptopta ölçüm: `powershell -File Tools\autotest.ps1 -Out C:\temp\perf -Uncapped`
2. Kalan çizim yükleri: dükkân yazıları (TextMesh, ~55 çizim), kişiler (yakın plan), oyuncu motoru (23 parça).
3. Kullanıcı isterse dalı main'e birleştir.

## Yapılanlar (13 maddelik istek)
- Ana menü yeniden tasarlandı (logo, kayıt kartı, simgeli butonlar, ayarlar, "Nasıl oynanır").
- Telefon: Paketçi açık tema (koyu yazı), uygulamalarda simgeler (`Rendering/Icons.cs`), Çanta uygulaması.
- Harita: tepe (`World/CityTerrain.cs`, kuzeydoğu Bağlar), iki çapraz bulvar (doğu + kuzeybatı sanayi), ara sokaklar,
  dere ve köprüler, okul bölgesi (kasis, "OKUL" yazısı, öğrenciler), inşaat alanı (vinç), trafik ışıkları, yaya geçitleri,
  rögar kapakları, duraklar, park etmiş araçlar, 40 araçlık trafik (otobüs/kamyon/taksi).
- Yol bulma yeniden yazıldı (`World/RoadRouter.cs`): kenar-yön durumlu A*, dönüş maliyeti, Floyd–Warshall sezgisi.
- Dükkânlar: masa/sandalye/şemsiye, vitrin içi, tamirci, içine girilen 4 market (raf, sepet, kasa, kasiyer).
- Nitro bırakınca hız yavaşça düşer; yürürken hız paneli gizli; motor sağlamlığı (%0 çalışmaz, <%10 uzun marş ve stop, itme, tamirci).
- Benzinlikte pompacılar, akşamları daha kalabalık sokak ve restoran masaları.
- Açlık / enerji (uyku) barları, bayılma, ev (yatak, buzdolabı, bilgisayar/garaj).
- Kafa hatası: ikosfer üçgenleri ters sarılıydı (tüm küreler içi dışına görünüyordu) → `MeshBuilder.Icosphere` düzeltildi,
  kafa pürüzsüz (detail 2), göz/kaş/ağız yüze oturuyor, kasklarda vizör bandı.
- Performans: kişilerde LODGroup (~110 m sonra çizilmez), küçük parçalar gölge düşürmez.

## Test
- `powershell -File Tools\autotest.ps1 -Out <klasör>`: derleme kontrolü + test build (`Builds/Test`) + otomatik test (ekran görüntüleri + rapor.txt).
- Oynanacak build: `Unity.exe -batchmode -quit -projectPath <proje> -executeMethod Kurye.EditorTools.KuryeSetup.BatchBuild` → `Builds/Windows/CiftVardiya.exe`.
- Commit ederken yeni .cs dosyalarının .meta dosyalarını da ekle. `Assets/Resources/BillingMode.json` eski IAP paketinin
  artığıdır; git'e eklenmedi, silinebilir.

# Önceki not (19.10.2026 öğlen, kullanıcı ara verdi)

## En son (kodlandı, derleme kontrolü temiz, BUILD/TEST YAPILMADI)
- Motordan inme/binme (F), yürüyen kurye (`Player/Courier.cs`), paket elde → sepeti aç (E) → koy/al,
  elde paketle motora binilemez, marş (Q) + marş sesi (`EngineAudio` cranking), yakıt bitince motor stop.
- Gece sokak lambası/far/siren ışık güçleri URP ters-kare sönüme göre artırıldı; rölanti sesi inceltildi.
- Lisans düzeltmesi: Hub (MSIX) kapalıyken editör lisansı bulamıyordu (çıkış kodu 198). Lisans
  `%LOCALAPPDATA%\Unity\licenses` altına kopyalandı. Build bu düzeltmeden sonra başlatıldı ama kullanıcı isteğiyle durduruldu.
- Sıradaki: build al → otomatik test (yeni akış: 03_restoran_yaya, 04_sepet_acik, 05_musteri_teslim, ses_mars.wav) → sonuçları kontrol et.

# Önceki durum (19.10.2026 gece)

## Bitti
- Unity 6.3 LTS (6000.3.26f1) `C:\Users\hasan\Unity\Editors\6000.3.26f1` altına kuruldu, Unity Hub kurulu, Personal lisans aktif.
- Proje: `C:\Users\hasan\UnityProjects\KuryeOyunu` (URP). Oyun tamamen koddan kuruluyor (bkz. README.md).
- Çalışan sistemler: şehir (9x9 blok, 6 mahalle, 12 restoran), motor sürüşü, telefon (Paketçi / Gölge), sipariş akışı,
  gündüz/gece, polis (şüphe, kovalamaca, yakalanma), beceri ağacı, ev/garaj, benzinlik, mini harita + büyük harita, kayıt.
- Otomatik test (build + `-kuryeTest`): 0 hata, ~144 FPS. Ekran görüntüleri: `C:\Users\hasan\Downloads\KuryeKurulum\autotest2`.

## Ses ve görüntü düzeltmeleri (19.10 sabah test edildi: kırpılma 0, tık 0, sürüşte <60 Hz %1, tek siren; tabelalar düzgün)
Kullanıcı sesleri cızırtılı/baslı ve üst üste binen buldu. Yapılanlar (sonuçlar: `C:\Users\hasan\Downloads\KuryeKurulum\autotest3`):
- Motor sesi gerçek zamanlı sentez (`Core/EngineAudio.cs`): 70 Hz altı kesik, hışırtı filtreli, Doppler kapalı.
- Efektler yumuşatıldı (`Core/AudioSynth.cs`), tek siren, çarpma sesine bekleme süresi, arayüz sesleri seyrek ve kısık.
- Tabela yazıları ağaç/binaların içinden görünüyordu → derinlik testli `Shaders/Text3D.shader`.
- Telefon hız göstergesinin üstüne taşındı; işaretler daha sönük; gece sokak lambaları güçlendi.

## Sıradaki adımlar
1. Son build'i test et: `Builds\Windows\CiftVardiya.exe -kuryeTest -kuryeOut <klasör>` → ekran görüntüleri + `ses_*.wav`.
   Ses analizi: `uv run --no-project --with numpy --with matplotlib python C:\Users\hasan\Downloads\KuryeKurulum\tools\analyze_audio.py <klasör>`
   Hedef: kırpılma 0, tık 0, <60 Hz payı düşük, gaza basınca geniş bant hışırtı yok.
2. Kullanıcıya oyunu Unity'de açtırıp sesi dinlet (Hub → Add project from disk → Play).
3. MCP for Unity'yi Claude'a bağla (oturumu proje klasörüne taşı; `.mcp.json` hazır).
4. Sonra yeni özellikler: daha büyük harita, ev satın alma, motor modelleri, trafik ışıkları, görevler/hikâye.

Hızlı derleme kontrolü (Unity açmadan): `Tools\check.ps1 -Editor`
Build: `Unity.exe -batchmode -projectPath <proje> -buildTarget Win64 -executeMethod Kurye.EditorTools.KuryeSetup.BatchBuild -logFile <log>`
