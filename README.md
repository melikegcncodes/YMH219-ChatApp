# Melike’nin Sohbet Odası

YMH219 Nesne Tabanlı Programlama dersi için geliştirilen C# Windows Forms sohbet uygulamasıdır. Aynı uygulama iki kez açılır. Bir örnek sunucu, diğer örnek istemci olarak çalışır. Kullanıcılar TCP üzerinden karşılıklı mesaj gönderir.

## Derlenmiş Release sürümü

**v1.0.0 · Windows · AnyCPU**: [Derlenmiş Release ZIP’ini indir](https://github.com/melikegcncodes/YMH219-ChatApp/releases/download/v1.0.0/YMH219-ChatApp-Release-Windows-AnyCPU.zip).

1. ZIP dosyasının tamamını bir klasöre çıkarın.
2. İçindeki `ChatApp.exe` dosyasını çalıştırın.
3. EXE ile birlikte gelen `.config`, DLL ve varsa `Models` klasörünü aynı dosya düzeninde tutun.

Gereksinimler: Windows ve **.NET Framework 4.7.2** veya uyumlu daha yeni sürümü. Hazır paketi çalıştırmak için Visual Studio kurulumu gerekmez.

[Sürüm ayrıntıları ve SHA-256 doğrulama dosyası](https://github.com/melikegcncodes/YMH219-ChatApp/releases/tag/v1.0.0).

Sohbeti aynı bilgisayarda denemek için `ChatApp.exe` dosyasını iki kez açın; bir pencerede sunucu, diğerinde istemci rolünü seçin.

## Kullanılan teknolojiler

- C# ve Windows Forms
- .NET Framework 4.7.2
- Visual Studio
- `System.Net.Sockets`, `System.IO` ve `async` / `await`
- Ek NuGet paketi kullanılmaz.

## Kurulum ve çalıştırma

1. Depoyu indirin veya klonlayın.
2. Windows üzerinde Visual Studio’nun **.NET masaüstü geliştirme** iş yükünün ve .NET Framework 4.7.2 hedefleme araçlarının kurulu olduğundan emin olun.
3. `ChatApp.slnx` çözümünü açın. `.slnx` biçimi Visual Studio 2022 sürüm 17.13 ve sonrasında açılır. Daha eski bir sürüm kullanıyorsanız `ChatApp/ChatApp.csproj` proje dosyasını açın.
4. **Build → Build Solution** ile derleyin.
5. Derlemeden sonra `ChatApp/bin/Debug/ChatApp.exe` dosyasını iki kez açın.

## Kullanım

1. İlk pencerede **Sunucu** rolünü seçin. Kullanıcı adı yazın, portu `5050` bırakın ve **Sunucuyu Başlat** düğmesine basın.
2. İkinci pencerede **İstemci** rolünü seçin. Farklı bir kullanıcı adı yazın. Sunucu adresi `127.0.0.1`, port `5050` olsun. **Bağlan** düğmesine basın.
3. Bağlantı kurulunca mesaj kutusuna yazıp **Gönder** düğmesine veya Enter tuşuna basın.
4. Her iki pencere de mesajları `[HH:mm:ss] Kullanıcı: Mesaj` biçiminde gösterir. Bağlı kişinin adı ve bağlantı adresi sağdaki listede görünür. Bu liste sunucuda **Bağlı istemciler**, istemcide **Bağlı sunucu** başlığını taşır.
5. **Bağlantıyı Kes** düğmesi o pencerenin bağlantısını durdurur. İstemci ayrıldığında sunucu yeni bir istemci beklemeyi sürdürür. Sunucu durdurulursa istemcinin bağlantısı da kapanır.

## Özellikler

- Sunucu ve istemci rollerinin tek uygulamada seçilmesi
- Kullanıcı adıyla bağlantı kurulması
- İki yönde saat bilgili, Türkçe karakter destekli mesajlaşma
- Sunucuda bağlı istemcinin kullanıcı adı ve adresinin listelenmesi
- Bağlantı durumuna göre alanların ve düğmelerin etkinleştirilmesi
- Boş kullanıcı adı, geçersiz adres ve boş mesaj kontrolü
- Kapalı sunucu, dolu port, zaman aşımı ve bağlantı kopması bilgilerinin Mesajlar alanında gösterilmesi
- İstemci ayrıldıktan sonra yeniden bağlanma
- Pencere kapatıldığında ağ kaynaklarının kapatılması

## Sınıf yapısı

- **Form1** arayüzü ve kullanıcı işlemlerini yönetir. Ağdan gelen olayları UI iş parçacığına aktarır.
- **SohbetServisi** TCP dinleme, bağlantı, kullanıcı adı alışverişi, mesaj gönderme/alma ve bağlantının kapanmasını yönetir.
- SohbetServisi içindeki **Calisma** bir sunucu veya istemci çalışmasını, **Baglanti** ise karşı tarafın akışlarını ve bilgilerini tutar.

## Deneme adımları

- İstemciyi sunucu kapalıyken bağlamayı deneyin. Uygulama kapanmadan hata bilgisi göstermelidir.
- Sunucuyu başlatıp istemciyi bağlayın. Bağlı istemci adı ve adresi görünmelidir.
- Her iki taraftan Türkçe karakter içeren mesajlar gönderin. Mesajlar iki pencerede de birer kez ve saat bilgisiyle görünmelidir.
- İstemci bağlantısını kesip yeniden bağlanın. Sunucu çalışmaya devam etmelidir.
- Aynı portta ikinci bir sunucu başlatmayı deneyin. Port kullanıldığı bilgisi gösterilmelidir.

## Ekran görüntüleri

Sunucu penceresi: Talha adlı istemciyle karşılıklı mesajlaşma, yeniden bağlanma ve sağdaki listede bağlı istemcinin adı ile adresi:

![Sunucu penceresinde mesajlaşma ve bağlı istemci](docs/sohbet.png)

İstemci penceresi: Sunucu kapatıldıktan sonra yapılan bağlantı denemesinin hatası Mesajlar alanında gösterilir, uygulama açık kalır:

![İstemcide bağlantı hatası](docs/baglanti-hatasi.png)

## Bilinen sınırlamalar

- Bu sürüm aynı Windows bilgisayarda çalışan iki uygulama örneği için hazırlanmıştır. Sunucu yalnızca `127.0.0.1` adresini dinler.
- Sunucu aynı anda bir istemci kabul eder. İkinci istemciye sunucunun dolu olduğu bildirilir.
- Kullanıcı adı en fazla 32, mesaj en fazla 2000 karakterdir. Mesajlar tek satırdır.
- Sunucu adresi alanına IP adresi yazılır. `localhost` gibi bir ad yerine `127.0.0.1` kullanılmalıdır.
- Mesaj geçmişi bellekte tutulur. Uygulama kapanınca geçmiş saklanmaz.
- Ağ hatalarının ayrıntısı Windows’un sistem dilinde gelir. İngilizce Windows’ta bu açıklama İngilizce görünür. Uzun hata satırı yatay kaydırma çubuğuyla okunabilir.

## Öğrenci

- **Ad Soyad:** Melike Gücin
- **Öğrenci No:** 240541081
