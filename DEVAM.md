# Laptopta devam etmek için
1. **Unity Hub** kur (unity.com/download), Unity hesabınla giriş yap, ücretsiz Personal lisansı al.
2. Hub → Installs → **Unity 6000.3.26f1** (6.3 LTS) kur. Sürüm aynı olmalı.
3. Projeyi indir: `git clone https://github.com/hasancelalaydin/KuryeOyunu.git`
4. Hub → Add → *Add project from disk* → klonlanan klasör. İlk açılış paketleri indirir (birkaç dakika).
5. `Assets/_Kurye/Scenes/Main.unity` açılır → **Play**.
6. Claude ile devam: oturumu bu klasörde aç, "DEVAM.md'den devam et" de.
   - Hızlı derleme kontrolü: `powershell -File Tools\check.ps1 -Editor`
   - Ses analizi: `uv run --no-project --with numpy --with matplotlib python Tools\analyze_audio.py <test klasörü>`
   - MCP for Unity için `uv` gerekir (`.mcp.json` hazır).
   - Hub Microsoft Store sürümüyse ve editör "No valid Unity Editor license" derse: lisans dosyasını
     `%LOCALAPPDATA%\Packages\UnityTechnologies.UnityHub_*\LocalCache\Local\Unity\licenses` → `%LOCALAPPDATA%\Unity\licenses` kopyala.

# Kaldığımız yer (19.10.2026 öğlen, kullanıcı ara verdi)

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
