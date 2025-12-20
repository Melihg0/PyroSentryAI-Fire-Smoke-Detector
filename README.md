# PyroSentryAI

## Özet
PyroSentryAI, WPF tabanlı bir yangın/duman tespit istemcisidir. RTSP kameralarından alınan görüntüler LibVLC ile oynatılır, görüntü kareleri bellekte ImageSharp üzerinden ONNX (YOLO) modeline beslenir ve tespitler gerçek zamanlı gösterilir. Uygulama MVVM ve Dependency Injection (Generic Host) ile yapılandırılmıştır.

## Temel Bileşenler
- **LibVLC + VideoFrameGrabber**: RTSP akışını oynatır, kareleri disk I/O olmadan callback’ler üzerinden bellekte yakalar.
- **ONNX + ImageSharp**: `AIAnalysisService` kareleri ONNX modeline vererek fire/smoke tespiti yapar.
- **Entity Framework Core**: SQL Server bağlantısı `appsettings.json` altındaki `DefaultConnection` ile sağlanır; DbContext factory aracılığıyla yaşam döngüsü yönetilir.
- **Messaging (CommunityToolkit.Mvvm)**: Alarm, kamera ve ayar değişiklikleri IMessenger ile ViewModel’ler arasında iletilir.
- **Auth**: PBKDF2 tabanlı parola doğrulama; eski düz-metın parolalar ilk başarılı girişte otomatik PBKDF2’ye yükseltilir.

## Başlangıç
1) `appsettings.json` içindeki `DefaultConnection` için geçerli SQL Server bağlantı dizesi sağlayın.
2) `AppSettings` bölümünde `ModelPath`, `UseGpu`, `DefaultAnalysisFps` ve `DefaultConfidenceThreshold` değerlerini ortamınıza göre ayarlayın.
2) `best.onnx` ve medya/ikon dosyalarının proje çıktısına kopyalandığından emin olun (csproj CopyToOutput ayarı mevcut).
3) `dotnet restore` ve `dotnet build` komutlarıyla projeyi derleyin.
4) Çalıştırdığınızda önce `LoginView`, ardından `MainView` açılır; aktif kameralar yüklenir ve analiz başlar.

## Akış
1) Uygulama başlarken DI container kurulup servisler kaydedilir.
2) Login’de başarı sağlanırsa ana pencere açılır; `HomeView` aktif kameraları yükler.
3) Her kamera için `CameraViewModel` LibVLC’yi başlatır, kareyi `VideoFrameGrabber` ile yakalar, ONNX’e yollar ve alarm durumunu mesaj olarak yayınlar.
4) `MainView` ve `HomeView` alarm bantları/çerçeveleri günceller; `SettingsView` FPS ve eşik ayarlarını günceller ve kameraları aktif/pasif yapar.

## Güvenlik Notları
- Connection string kod içine gömülü değildir; yoksa uygulama fail-fast yapar.
- Parolalar PBKDF2 (SHA256, varsayılan 100k iterasyon) ile doğrulanır; düz-metın kayıtlar ilk girişte otomatik migrate edilir.
- Disk üzerinde snapshot tutulmaz; kareler bellek üzerinden alınır, I/O ve sızıntı riski azaltılır.
- Kapsamlı giriş doğrulaması ve yapılandırma kontrolleri sistem güvenilirliğini artırır.

## Kod Kalitesi ve Bakım
- **Defansif Programlama**: Giriş noktalarında kapsamlı doğrulama; yanlış yapılandırmalar anlaşılır hata mesajlarıyla erken tespit edilir.
- **Sabit Değerler**: Magic number'lar merkezi sabitlere taşınmış (AIConstants, VideoConstants), kodun anlaşılabilirliğini ve bakımını kolaylaştırır.
- **XML Dokümantasyon**: Tüm public API'ler için eksiksiz dokümantasyon; geliştiricilere yol gösterir.
- **Thread Safety**: Kritik noktalar thread-safe olarak tasarlanmış; volatile alanlar ve lock'lar uygun şekilde kullanılır.
- **Disposal Patterns**: Kaynaklar açıkça temizlenir; bellek sızıntıları önlenir.

## Bilinen Gereksinimler
- .NET 9.0 (WPF)
- LibVLC 3.x (VideoLAN.LibVLC.Windows, LibVLCSharp.WPF)
- ONNX Runtime GPU (veya CPU fallback)
- SQL Server için erişilebilir `DefaultConnection`
