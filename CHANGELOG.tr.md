# Değişiklik günlüğü

## [1.1.2]

- Tarayıcı tekrar indirilen dosyayı yeniden adlandırdığında (`BongoCatAutoClaim (1).exe`, `BongoCatAutoClaim (2).exe` gibi) WinUI kaynak dosyasının bulunamaması nedeniyle oluşan açılış çökmesi (`Cannot locate resource from 'ms-appx:///MainWindow.xaml'`) düzeltildi.

## [1.1.1]

- Uygulama farklı bir klasör veya dosya adından çalıştırıldığında sistem tepsisi simgesi GUID çakışması nedeniyle oluşan açılış çökmesi (`TryCreate failed`) düzeltildi ve otomatik kurtarma eklendi.
- Tanılamayı kolaylaştırmak için beklenmeyen XAML hataları yerel oturum günlüklerine kaydedilmeye başlandı.

## [1.1.0]

- Uyumlu Bongo Cat sürümünde Paw Pass ödüllerini toplama (pass açıldığında) ve takas ekranını açmadan arka planda kopyaları otomatik doldurup takas etme seçenekleri eklendi.
- Kozmetik ve emote sandıkları için cihazda saklanan sayaçlar, pencerenin boyutuna uyarlanan açılış geçmişi ve Steam envanter geçmişi bağlantısı eklendi.
- Uygulama içinden güncelleme, indirme doğrulaması, açılış başarısızlığında geri alma ve imzalı yayın desteği eklendi.
- Hakkında ekranına proje bağlantıları, Buy Me a Coffee desteği, sürüm notları ve yerel tanılama eklendi.
- Vurgu rengi seçimi, isteğe bağlı genel kısayollar, duraklatılmış açılış ve tercihleri sıfırlama eklendi.
- Sistem tepsisine sandık süreleri ve istatistiklere doğrudan erişim eklendi.
- Arayüz, kompakt sayaç kartları ve gruplandırılmış ayarlarla yenilendi. Boyutlandırılabilir pencere ana görünümleri kaydırmadan gösteriyor.

## [1.0.0]

- BongoCat AutoClaim’in ilk Windows sürümü yayımlandı. Kozmetik ve emote sandıklarının süreleri canlı olarak gösteriliyor.
- Sistem tepsisi, Steam güncellemesi sonrası yamayı yeniden uygulama ve orijinal oyun dosyasını geri yükleme eklendi.
- Türkçe ve İngilizce arayüz, Windows ile başlatma ve taşınabilir EXE sunuldu.
