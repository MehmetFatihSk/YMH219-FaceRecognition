# YMH219-FaceRecognition

**Ad Soyad:** Mehmet Fatih Şık  
**Öğrenci No:** 220541021

Nesne Tabanlı Programlama (YMH 219) dersi kapsamında geliştirilen, OpenCV tabanlı yüz algılama ve tanıma uygulamasıdır. Kameradan veya seçilen bir görüntü dosyasından alınan görüntüdeki yüzler dikdörtgen ile işaretlenir. Gönüllü yerel örneklerle eğitilen model ile her yüz için tahmin edilen etiket ve güven skoru gösterilir.

> **Kapsam ve güvenlik sınırı:** Bu çalışma yalnızca ders kapsamında, yerel ve gönüllü örneklerle yapılmıştır. Örnek görüntüler yalnızca kullanıcının bilgisayarında saklanır, hiçbir yere gönderilmez. Kamuya açık alanlarda izinsiz kimlik takibi, gizli görüntü toplama veya uzaktan izleme amacıyla kullanılmamalıdır.

## Kullanılan Teknolojiler

- C# / .NET 8 (`net8.0-windows`, x64)
- Windows Forms (`PictureBox`, `ListView`)
- NuGet paketleri:
  - [`OpenCvSharp4`](https://www.nuget.org/packages/OpenCvSharp4) 4.10.0 — OpenCV için .NET sarmalayıcısı
  - [`OpenCvSharp4.runtime.win`](https://www.nuget.org/packages/OpenCvSharp4.runtime.win) 4.10.0 — Windows yerel OpenCV kütüphaneleri (contrib modülleri dahil)
  - [`OpenCvSharp4.Extensions`](https://www.nuget.org/packages/OpenCvSharp4.Extensions) 4.10.0 — `Mat` / `Bitmap` dönüşümü
- Yüz algılama: Haar Cascade (`haarcascade_frontalface_default.xml`, OpenCV deposundan alınmıştır)
- Yüz tanıma: LBPH (Local Binary Patterns Histograms) — `OpenCvSharp.Face.LBPHFaceRecognizer`

## Proje Yapısı

```
FaceRecognition/
  Program.cs                    Uygulama giriş noktası
  MainForm.cs                   Ana pencere, kamera/görüntü işlemleri, eğitim arayüzü
  FaceOverlayRenderer.cs        Yüz çerçevelerinin ve etiketlerin görüntüye çizilmesi
  Models/
    haarcascade_frontalface_default.xml   Yüz algılama modeli
  Vision/
    CameraService.cs            Kameradan arka planda kare okuma
    FaceDetector.cs             Haar Cascade ile yüz algılama
    FacePreprocessor.cs         Yüzü kesme, griye çevirme, boyutlandırma, histogram eşitleme
    FaceDataset.cs              Etiket klasörlerinden oluşan yerel örnek veri kümesi
    FaceRecognizerService.cs    LBPH modeli ile eğitim ve tahmin
    FaceAnalyzer.cs             Algılama ve tanıma adımlarının birleştirilmesi
```

## Nesne Tabanlı Tasarım

- **Tek sorumluluk:** Kamera okuma (`CameraService`), yüz algılama (`FaceDetector`), ön işleme (`FacePreprocessor`), veri kümesi (`FaceDataset`) ve tanıma (`FaceRecognizerService`) ayrı sınıflarda tutulur.
- **Birleştirme (composition):** `FaceAnalyzer`, algılayıcı ve tanıyıcı nesnelerini bir araya getirerek tek bir analiz işlemi sunar.
- **Kaynak yönetimi:** OpenCV nesneleri kullanan sınıflar `IDisposable` arayüzünü uygular ve kullanılan bellek serbest bırakılır.
- **Kayıt (record) türleri:** Analiz sonuçları değiştirilemez `FaceResult` ve `FacePrediction` kayıtlarıyla taşınır.

## Kurulum ve Çalıştırma

1. .NET 8 SDK veya Visual Studio 2022 (".NET masaüstü geliştirme" iş yükü) kurulu olmalıdır. 64 bit Windows gereklidir.
2. Depo klonlanır:
   ```
   git clone https://github.com/MehmetFatihSk/YMH219-FaceRecognition.git
   ```
3. Visual Studio ile `YMH219-FaceRecognition.sln` açılır ve `F5` ile çalıştırılır. NuGet paketleri otomatik olarak geri yüklenir.
4. Komut satırından çalıştırmak için:
   ```
   cd YMH219-FaceRecognition
   dotnet run --project FaceRecognition
   ```

## Kullanım

1. **Kamerayı Başlat** ile kamera açılır veya **Görüntü Seç...** ile bir resim dosyası yüklenir. Algılanan yüzler mavi dikdörtgen ile işaretlenir.
2. **Etiket (kişi)** alanına bir ad yazılır ve **Seçili Yüzü Örnek Olarak Ekle** butonuna basılır. Sonuç listesinden bir yüz seçilirse o yüz, seçilmezse görüntüdeki en büyük yüz eklenir. Her kişi için farklı açı ve ışıkta 10-20 örnek eklenmesi önerilir.
3. En az iki farklı etiket için örnek eklendikten sonra **Modeli Eğit** butonuna basılır.
4. Model eğitildikten sonra tanınan yüzler yeşil çerçeve, etiket ve güven skoru ile gösterilir. Eşik değerinin üzerindeki yüzler turuncu renkte "Bilinmiyor" olarak işaretlenir.

Örnekler `%LOCALAPPDATA%\YMH219-FaceRecognition\Faces\<etiket>\` klasöründe saklanır ve uygulama açılırken model otomatik olarak yeniden eğitilir.

## Temel Özellikler

- Kamera görüntüsünün veya seçilen resmin uygulama içinde gösterilmesi
- Kamera Başlat / Durdur ve Görüntü Seç işlevleri; birden fazla kamera için kamera numarası seçimi
- Algılanan yüzlerin dikdörtgen ile işaretlenmesi
- Aynı karede birden fazla yüzün işaretlenmesi (isteğe bağlı geliştirme)
- LBPH ile etiket tahmini; etiket, güven skoru ve mesafe değerinin arayüzde gösterilmesi
- Basit eğitim / veri ekleme ekranı: etiket ekleme, örnek sayıları, etiket silme, modeli eğitme (isteğe bağlı geliştirme)
- Ayarlanabilir tanıma eşiği
- Algılanan yüzleri ayrı bir klasöre kaydetme (isteğe bağlı geliştirme)
- Kamera açılamadığında, bağlantı koptuğunda veya model dosyası bulunamadığında uygulama kapanmadan hata bildirimi

### Güven Skoru Hakkında

LBPH yöntemi bir **mesafe** değeri üretir; değer ne kadar küçükse yüz, eğitim örneklerine o kadar benzer. Arayüzdeki güven yüzdesi `100 - mesafe` olarak yaklaşık hesaplanmıştır. Mesafe, eşik değerinden (varsayılan 60) büyükse yüz "Bilinmiyor" olarak gösterilir.

## Ekran Görüntüleri

**Başlangıç ekranı**

![Başlangıç ekranı](docs/screenshots/01-baslangic.png)

**Birden fazla yüzün algılanması ve tanıma** (model tek etiketle eğitildi: eğitilen yüz yeşil ve güven skoruyla, diğer yüzler "Bilinmiyor" olarak gösterilir)

![Yüz algılama](docs/screenshots/02-yuz-algilama.png)

> Görüntü kaynağı: NASA, Apollo 11 mürettebat portresi (S69-31740), kamu malı (public domain).
## Bilinen Sınırlamalar / Geliştirme Notları

- Haar Cascade yalnızca kameraya önden bakan yüzleri iyi algılar; yandan bakan veya kısmen kapalı yüzlerde başarı düşer.
- LBPH yöntemi ışık ve açı değişimlerine karşı hassastır; az sayıda örnekle tanıma doğruluğu sınırlıdır.
- Güven yüzdesi, mesafe değerinden türetilmiş yaklaşık bir değerdir ve gerçek bir olasılık değildir.
