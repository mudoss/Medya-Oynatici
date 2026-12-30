# Medya Oynatıcı (Windows 10 / 11)

**libmpv** (mpv oynatıcısının motoru) üzerine kurulu, hafif, hızlı ve koyu temalı bir video oynatıcı. Codec kurmadan K-Lite'ın oynattığı
her şeyi oynatır: H.264, HEVC/H.265, AV1, VP9, MPEG-2, VC-1 ve diğerleri; MKV, MP4, AVI, MOV, WebM, TS... Donanım hızlandırmalıdır.
Pencere, kontrol çubuğu, menüler ve pencereler Windows 10 ya da Windows 11 görünümünde ve **sistem vurgu renginizle** çizilir.
Arayüz ve ekrandaki mesajlar (OSD) Windows diline göre Türkçe ya da İngilizcedir.

## İndirme

En son sürümü [Releases](https://github.com/mudoss/Medya-Oynatici/releases) sayfasından indirin:

| Dosya | Ne işe yarar |
|---|---|
| `MedyaOynatici-Setup.exe` | Kurulum: Program Files'a kurar, Başlat menüsü (+ isteğe bağlı masaüstü) kısayolu, "Birlikte aç" kaydı, Ayarlar > Uygulamalar'dan kaldırma. |
| `MedyaOynatici-Portable.exe` | Kurulum yok: tek dosya, ayarları yanındaki `MedyaOynatici-Veri` klasöründe tutar (derleme çıktısında ve eski sürümlerde bulunur). |

Gereksinimler: 64 bit Windows 10 veya 11.

---

## Derleme: setup ve portable exe

`build.bat` dosyasına çift tıklayın. İlk seferde internet gerekir (oynatıcı motoru `libmpv-2.dll`, ~30 MB, indirilir).
Windows ile gelen C# derleyicisi kullanılır; Visual Studio gerekmez. Sonuç `dist` klasöründedir:

| Dosya | Ne işe yarar |
|---|---|
| `MedyaOynatici-Setup.exe` | Kurulum: Program Files'a kurar, Başlat menüsü (+ isteğe bağlı masaüstü) kısayolu, "Birlikte aç" ve "Varsayılan uygulamalar" kaydı, Ayarlar > Uygulamalar'dan kaldırma. `/S` = sessiz kurulum. |
| `MedyaOynatici-Portable.exe` | Tek dosya, kurulum yok. Motor exe'nin içindedir; ilk açılışta yanındaki `MedyaOynatici-Veri` klasörüne çıkarılır. Ayarlar da oradaki `MedyaOynatici.ini` dosyasında tutulur. |

Windows varsayılan oynatıcıyı programların sessizce değiştirmesine izin vermez: kurulumdan sonra **Ayarlar > Uygulamalar > Varsayılan uygulamalar**
sayfasında *Medya Oynatıcı*'yı seçin (kurulum bu sayfayı açar).

Gereksinimler: 64 bit Windows 10 veya 11, .NET Framework 4.5+ (Windows 10/11'de zaten var) ve `vulkan-1.dll` sağlayan bir ekran kartı sürücüsü.

## Kısayollar

Ayarlar penceresindeki (F4) **Kısayollar** sekmesinde tüm klavye kısayolları listelenir. Bir satırı seç, **Değiştir** (tuşların yerine yenisi) ya da
**Ekle** (bir tuş daha) ile yeni tuşa bas; Esc iptal eder. **Temizle** satırın tuşlarını siler, **Varsayılan** o satırı, **Tümünü sıfırla** hepsini
varsayılana döndürür. Bir tuş başka bir işlemdeyse ondan alınır (pencerede yazar). Değişiklikler hemen geçerlidir; ayara `KeyMap` olarak kaydedilir.
Harf tuşları yazılan karaktere göre eşleşir (Türkçe ğ / ü dahil her klavyede çalışır).

## Motor güncellemesi (libmpv)

Program, oynatıcı motorunu (libmpv-2.dll) **haftada bir** arka planda kontrol eder (GitHub: shinchiro/mpv-winbuild-cmake). Daha yeni sürüm varsa
indirir ve **programın bir sonraki açılışında** kullanır (açık bir DLL değiştirilemez); indirildiğinde ekranda kısa bir mesaj çıkar.
Güncel motor `%APPDATA%\MedyaOynatici\engine` içinde durur (portable sürümde `MedyaOynatici-Veri\engine`). Güncellenmiş motor açılışta video
penceresini açamazsa bir sonraki açılışta silinir ve programın içindeki motora dönülür; o sürüm bir daha indirilmez.
Kapatmak için ayar değeri `EngineAutoUpdate=0` (kurulu sürümde `HKCU\Software\MedyaOynatici`, portable sürümde `MedyaOynatici.ini`).
Derleme sırasında 7zr.exe (resmî 7-Zip konsol programı) indirilip exe'nin içine konur; indirilen motor arşivi onunla açılır.

## Kontrol çubuğu

Üstte tam genişlikte ilerleme çubuğu; altında solda **altyazı**, **keskinlik** ve **bilgi** butonları ile süre, ortada önceki / oynat / sonraki,
en sağda ses. Ses kapatılınca hoparlörün yanındaki çarpı ve ses çubuğu yumuşak bir kırmızıya döner. Ses en fazla %100'dür.

## Kısayollar

| İşlem | Tuş / fare |
|---|---|
| Oynat / duraklat | Boşluk, P, oynat butonu |
| İleri / geri sar | Sol / Sağ = 5 sn, Shift = 1 sn (tam), Ctrl = 30 sn, Home = başa (Page Up / Page Down boş) |
| Ses | Yukarı / Aşağı, fare tekerleği, M = sessiz |
| Önceki / sonraki video | **B / N** (klasördeki diğer videolar sıraya alınır) |
| Tam ekran | çift tıklama, F, F11, Enter; Esc çıkar. Çubuk fare durunca gizlenir |
| Altyazı | Çubuktaki CC butonu: **tıklayınca altyazı açılır / kapanır**, **sağ tık** parçalar menüsünü açar (seçili olan işaretli; altında **Altyazı indir**). Altyazı dosyası açmak için dosyayı pencereye sürükleyin; ana menüde (sağ tık > Altyazı) "dosyadan aç" de durur. V göster/gizle, J sonraki parça, F2 / F3 = 250 ms erken / geç, D = indir |
| Keskinleştirme / HDR | S = aç / kapat. Çubuktaki odak simgeli buton: aç / kapat ve **güç** (%5 - %200); aynı pencerenin altında **Pozlama** (HDR parlaklığı) ayarı |
| Medya bilgisi | I ya da çubuktaki (i) butonu: çözünürlük, uzantı, fps, kodekler, ses kanalları (stereo / 5.1 / 7.1) |
| Video boyutu | ğ küçült, ü büyüt (diğer klavyelerde `-` ve `+`), Ctrl+0 sıfırla |
| Döndür | R sağa, Shift+R sola |
| Ses parçası / gecikme | A sonraki parça, Ctrl+Yukarı / Ctrl+Aşağı |
| Hız | `[` yavaş, `]` hızlı, Backspace = 1x |
| Kare kare | `.` ileri, `,` geri |
| Aç / ekran görüntüsü / her zaman üstte | O, Ctrl+S, T |
| Altyazı ve OSD ayarları | F4 ya da sağ tık menüsü |

Dosya açmak için videoyu (birden fazla video ya da bir altyazı dosyası da olur) pencereye **sürükleyip bırakın**.

## Varsayılan ses ve altyazı dili

Bir videoda birden fazla ses ya da altyazı parçası varsa sıra **önce Türkçe, sonra İngilizce**dir (`alang` / `slang` = `tr,tur,en,eng`). İkisi de yoksa videonun kendi varsayılan parçası kullanılır. Parçayı yine de CC menüsünden / **A** ve **J** tuşlarıyla değiştirebilirsiniz.

## Altyazı dosyası ikonları

Kurulum `.srt .ass .ssa .sub .vtt .sup .idx` dosyalarına `altyazi.ico` (SRT yazılı) simgesini verir. Dosyaları açan program aynı kalır. "Her zaman bununla aç" seçimi simgeyi ezdiği için kurulum bu seçimi kaldırır ve aynı açma komutunu kendi dosya türüne taşır (Store uygulamalarında Not Defteri). Kaldırınca eski kayıtlar geri konur.

## Pozlama (HDR içerik)

HDR videolar SDR ekranda otomatik olarak SDR'ye çevrilir (tone mapping). Keskinleştir butonunun penceresinin altındaki **Pozlama** kutucuğu ve **Parlaklık** kaydırıcısı (0 - 400 nit) bu çevrimin parlaklığını ayarlar: kutucuk kapalıyken oynatıcı kendi değerini kullanır, kaydırıcıyı oynatınca kutucuk kendiliğinden açılır. Değer ekranınızın tepe parlaklığı gibi çalışır: **düştükçe görüntü aydınlanır**, yükseldikçe kararır (motor en az 10 nit kabul eder, kaydırıcının 0 ucu 10 nit olarak uygulanır). Sol alttaki soluk yuvarlak ok simgesi ayarı kapatıp başlangıç değerine (200 nit) döndürür. Ayarlar `HdrOn` ve `HdrNits` olarak kaydedilir; SDR videoları etkilemez.

Video oynarken kaydırıcılar takılmasın diye pozlama ve keskinleştirme değişiklikleri motora arka planda (asenkron) ve en çok saniyede ~5 kez gönderilir; kaydırıcı bırakıldığında son değer mutlaka uygulanır.

## Ses parçası butonu

Altyazı butonunun yanındaki konuşan kafa simgeli buton, videodaki ses parçalarını listeler (çalan işaretli). Butona tekrar tıklayınca menü kapanır. A tuşu parçaları sırayla değiştirmeye devam eder.

## Altyazı indirme (OpenSubtitles.com)

CC butonu > **Altyazı indir**, sağ tık > Altyazı > Altyazı indir ya da **D**. Pencere açılınca dosya adından bir arama metni çıkarılır ve
arama kendiliğinden başlar: önce dosyanın kendisiyle (hash) birebir eşleşenler, sonra adına göre bulunanlar. Varsayılan dil yalnızca **Türkçe**;
"Diller" butonundan başkaları eklenebilir. İndirilen altyazı videonun yanına `Video.tr.srt` adıyla kaydedilir ve hemen yüklenir.
Kullanıcı yalnızca OpenSubtitles.com **kullanıcı adı ve şifresiyle** giriş yapar (şifre Windows hesabınıza bağlı olarak şifreli saklanır).

**API anahtarı:** OpenSubtitles.com her program için bir API anahtarı ister. Anahtarı ya giriş penceresindeki "API anahtarı" alanına yazın
(ücretsiz: https://www.opensubtitles.com/consumers > New consumer) ya da `build.bat`'ın yanındaki `opensubtitles-anahtar.txt` dosyasına tek satır olarak yazıp
yeniden derleyin; o zaman anahtar exe'nin içine girer ve kullanıcıdan hiç istenmez.

## Stil

Sağ tık > Stil: **Windows 11** (dolgulu Fluent ikonlar, yuvarlak oynat butonu, halkalı slider'lar, yuvarlak köşeli ve ikonlu sağ tık menüsü,
Segoe UI Variable) ya da **Windows 10** (ince MDL2 ikonları, 2 px çizgi + dikdörtgen tutamaklı native slider'lar, köşeli ve sade menüler).
Varsayılan olarak Windows sürümünüze uyar. Vurgu rengi Windows'tan okunur ve değişirse anında uygulanır.

## Notlar

- Motor kaynak kodda yoktur; `libmpv-2.dll` derleme sırasında github.com/shinchiro/mpv-winbuild-cmake adresinden indirilir (mpv ve FFmpeg derlemeleri, GPL/LGPL).
  Bu projenin kendi kodu **PolyForm Noncommercial License 1.0.0** ile lisanslıdır (bkz. [LICENSE](LICENSE)).
- Günlükler: kurulu sürümde `%APPDATA%\MedyaOynatici`, portable sürümde `MedyaOynatici-Veri` klasörü (`app.log`, `mpv.log`, `errors.log`).
- Eski "Video Player Dark" ayarları ilk açılışta otomatik olarak alınır; kurulum eski kaydı da temizler.
- Microsoft, mpv ya da OpenSubtitles ile bağlantısı olmayan bağımsız, açık kaynak bir projedir.

## Explorer küçük resimleri (Icaros)

Windows, mkv gibi biçimler için küçük resim üretemez. Programın içinde Icaros'un küçük resim sağlayıcısı var (`redist\Icaros`, değiştirilmemiş 64 bit dosyalar ve lisansları; bkz. `redist\README.txt`). `build.ps1` bunu kurulum paketine koyar. Kurulumda "küçük resimler" kutusu işaretliyse dosyalar `<program klasörü>\Icaros\64-bit` altına kopyalanır ve `regsvr32 /s` ile kaydedilir; ayrı bir "Uygulamalar ve özellikler" kaydı yoktur. Kullanıcının kendi Icaros'u (K-Lite dahil) varsa ona dokunulmaz, o kullanılır. Program kaldırılırken `regsvr32 /u /s` ile kayıt silinir ve klasör kaldırılır.

## Lisans

Bu proje **PolyForm Noncommercial License 1.0.0** ile lisanslıdır — bkz. [LICENSE](LICENSE) veya <https://polyformproject.org/licenses/noncommercial/1.0.0>.

- **İzin verilen:** kişisel ve diğer ticari olmayan kullanım (inceleme, hobi projeleri, özel eğlence, araştırma, ticari olmayan kuruluşlar).
- **Yasak:** ticari kullanım, ticari dağıtım ve programın satılması.

Copyright (c) 2026 mudoss. Ticari lisans için yazarla iletişime geçin.
