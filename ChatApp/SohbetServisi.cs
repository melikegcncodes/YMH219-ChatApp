using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ChatApp
{
    internal sealed class SohbetServisi : IDisposable
    {
        private const string AdOneki = "KIMLIK ";
        private const string MesajOneki = "MESAJ ";
        private const string Mesgul = "MESGUL";
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        private readonly object kilit = new object();
        private Calisma aktif;
        private bool kapali;

        public bool SunucuMu { get { lock (kilit) return aktif?.Dinleyici != null; } }
        public bool Calisiyor { get { lock (kilit) return aktif != null; } }
        public bool Bagli { get { lock (kilit) return aktif?.Hat != null; } }
        public string BagliKisi { get { lock (kilit) return aktif?.Hat?.Kisi ?? string.Empty; } }

        public event Action<string> MesajEklendi;
        public event Action<string> BilgiGeldi;
        public event Action DurumDegisti;

        public void SunucuBaslat(int port, string ad)
        {
            ad = AdDogrula(ad);
            PortDogrula(port);

            Calisma calisma;
            lock (kilit)
            {
                BaslatmayiDogrula();
                TcpListener dinleyici = new TcpListener(IPAddress.Loopback, port);
                try
                {
                    dinleyici.Start();
                }
                catch (SocketException hata)
                {
                    dinleyici.Stop();
                    DurumuBildir("Sunucu başlatılamadı: " + hata.Message);
                    return;
                }

                calisma = new Calisma(ad) { Dinleyici = dinleyici };
                aktif = calisma;
                DurumuBildir("Sunucu istemci bekliyor.");
            }

            _ = DinleAsync(calisma);
        }

        public async Task BaglanAsync(string adres, int port, string ad)
        {
            ad = AdDogrula(ad);
            PortDogrula(port);
            if (string.IsNullOrWhiteSpace(adres))
            {
                throw new ArgumentException("Sunucu adresi boş olamaz.", nameof(adres));
            }

            Calisma calisma;
            TcpClient soket;
            lock (kilit)
            {
                BaslatmayiDogrula();
                soket = new TcpClient(AddressFamily.InterNetwork);
                calisma = new Calisma(ad) { Soket = soket };
                aktif = calisma;
                DurumuBildir("Sunucuya bağlanılıyor.");
            }

            await EslesAsync(calisma, soket, adres.Trim(), port).ConfigureAwait(false);
        }

        public async Task GonderAsync(string metin)
        {
            if (!MesajUygun(metin))
            {
                throw new ArgumentException("Mesaj 1–2000 karakterlik tek satır olmalı.", nameof(metin));
            }

            Calisma calisma;
            Baglanti hat;
            lock (kilit)
            {
                calisma = aktif;
                hat = calisma?.Hat;
                if (hat == null)
                {
                    throw new InvalidOperationException("Önce bağlantı kur.");
                }
            }

            await hat.YazmaKilidi.WaitAsync().ConfigureAwait(false);
            try
            {
                lock (kilit)
                {
                    if (!AyniBaglanti(calisma, hat.Soket)) return;
                }
                await hat.Yazici.WriteLineAsync(MesajOneki + metin).ConfigureAwait(false);
                lock (kilit)
                {
                    if (AyniBaglanti(calisma, hat.Soket)) MesajiBildir(calisma.Ad, metin);
                }
            }
            catch (Exception hata) when (AgHatasi(hata))
            {
                BaglantiyiKapat(calisma, hat.Soket, "Mesaj gönderilemedi: " + hata.Message);
            }
            finally
            {
                hat.YazmaKilidi.Release();
            }
        }

        private async Task DinleAsync(Calisma calisma)
        {
            try
            {
                while (true)
                {
                    TcpClient soket = await calisma.Dinleyici.AcceptTcpClientAsync().ConfigureAwait(false);
                    bool kabul;
                    lock (kilit)
                    {
                        if (aktif != calisma)
                        {
                            soket.Close();
                            return;
                        }

                        kabul = calisma.Soket == null;
                        if (kabul) calisma.Soket = soket;
                    }

                    if (kabul) _ = EslesAsync(calisma, soket, null, 0);
                    else _ = ReddetAsync(soket);
                }
            }
            catch (Exception hata) when (AgHatasi(hata))
            {
                lock (kilit)
                {
                    if (aktif == calisma) CalismayiKapat("Dinleme durdu: " + hata.Message);
                }
            }
        }

        private async Task EslesAsync(Calisma calisma, TcpClient soket, string adres, int port)
        {
            Baglanti hat;
            try
            {
                Task<Baglanti> islem = ElSikismaAsync(soket, calisma.Ad, adres, port);
                using (CancellationTokenSource zamanlayici = new CancellationTokenSource())
                {
                    Task gecikme = Task.Delay(TimeSpan.FromSeconds(5), zamanlayici.Token);
                    if (await Task.WhenAny(islem, gecikme).ConfigureAwait(false) != islem)
                    {
                        soket.Close();
                        _ = islem.ContinueWith(sonuc => sonuc.Exception.Handle(_ => true),
                            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted |
                            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                        throw new TimeoutException("Bağlantı için bekleme süresi doldu.");
                    }

                    zamanlayici.Cancel();
                    hat = await islem.ConfigureAwait(false);
                }

                lock (kilit)
                {
                    if (!AyniBaglanti(calisma, soket)) return;
                    calisma.Hat = hat;
                    DurumuBildir("Bağlandı: " + hat.Kisi);
                }
            }
            catch (Exception hata) when (AgHatasi(hata))
            {
                BaglantiyiKapat(calisma, soket, "Bağlantı kurulamadı: " + hata.Message);
                return;
            }

            _ = OkuAsync(calisma, hat);
        }

        // Sunucu önce adını gönderir. Böylece dolu sunucu doğrudan yanıt verebilir.
        private static async Task<Baglanti> ElSikismaAsync(TcpClient soket, string ad, string adres, int port)
        {
            bool sunucu = adres == null;
            if (!sunucu) await soket.ConnectAsync(adres, port).ConfigureAwait(false);
            soket.NoDelay = true;
            Baglanti hat = new Baglanti(soket);
            if (sunucu) await hat.Yazici.WriteLineAsync(AdOneki + ad).ConfigureAwait(false);

            string satir = await hat.SatirOkuAsync(AdOneki.Length + 32).ConfigureAwait(false);
            if (satir == Mesgul) throw new InvalidDataException("Sunucu dolu. Tek istemci bağlanabilir.");
            if (satir == null || !satir.StartsWith(AdOneki, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Karşı tarafın kullanıcı adı alınamadı.");
            }

            hat.Ad = AdDogrula(satir.Substring(AdOneki.Length));
            hat.Kisi = hat.Ad + " (" + soket.Client.RemoteEndPoint + ")";
            if (!sunucu) await hat.Yazici.WriteLineAsync(AdOneki + ad).ConfigureAwait(false);
            return hat;
        }

        private static async Task ReddetAsync(TcpClient soket)
        {
            using (soket)
            {
                try
                {
                    byte[] yanit = Utf8.GetBytes(Mesgul + "\n");
                    await soket.GetStream().WriteAsync(yanit, 0, yanit.Length).ConfigureAwait(false);
                }
                catch (Exception hata) when (AgHatasi(hata))
                {
                    // Reddedilen istemci soketini daha önce kapatmış olabilir.
                }
            }
        }

        private async Task OkuAsync(Calisma calisma, Baglanti hat)
        {
            string neden = "Karşı taraf bağlantıyı kesti.";
            try
            {
                string satir;
                while ((satir = await hat.SatirOkuAsync(MesajOneki.Length + 2000).ConfigureAwait(false)) != null)
                {
                    if (!satir.StartsWith(MesajOneki, StringComparison.Ordinal))
                        throw new InvalidDataException("Geçersiz mesaj biçimi.");

                    string metin = satir.Substring(MesajOneki.Length);
                    if (!MesajUygun(metin)) throw new InvalidDataException("Geçersiz mesaj.");

                    lock (kilit)
                    {
                        if (!AyniBaglanti(calisma, hat.Soket)) return;
                        MesajiBildir(hat.Ad, metin);
                    }
                }
            }
            catch (Exception hata) when (AgHatasi(hata))
            {
                neden = "Bağlantı kesildi: " + hata.Message;
            }
            finally
            {
                BaglantiyiKapat(calisma, hat.Soket, neden);
            }
        }

        private void BaglantiyiKapat(Calisma calisma, TcpClient soket, string neden)
        {
            lock (kilit)
            {
                if (!AyniBaglanti(calisma, soket)) return;

                calisma.Soket = null;
                calisma.Hat = null;
                soket.Close();
                if (calisma.Dinleyici == null) aktif = null;
                DurumuBildir(neden);
            }
        }

        public void Durdur()
        {
            lock (kilit) CalismayiKapat("Bağlantı durduruldu.");
        }

        public void Dispose()
        {
            lock (kilit)
            {
                kapali = true;
                CalismayiKapat(null);
            }
        }

        private void CalismayiKapat(string neden)
        {
            if (aktif == null) return;
            Calisma onceki = aktif;
            aktif = null;
            onceki.Dinleyici?.Stop();
            onceki.Soket?.Close();
            if (neden != null) DurumuBildir(neden);
        }

        // Aynı sunucu çalışmasındaki eski istemcinin geç gelen sonucu da elenir.
        private bool AyniBaglanti(Calisma calisma, TcpClient soket)
        {
            return aktif == calisma && calisma.Soket == soket;
        }

        private void BaslatmayiDogrula()
        {
            if (kapali) throw new ObjectDisposedException(nameof(SohbetServisi));
            if (aktif != null) throw new InvalidOperationException("Önce mevcut işlemi durdur.");
        }

        private void DurumuBildir(string metin)
        {
            BilgiGeldi?.Invoke(metin);
            DurumDegisti?.Invoke();
        }

        private void MesajiBildir(string ad, string metin)
        {
            MesajEklendi?.Invoke($"[{DateTime.Now:HH:mm:ss}] {ad}: {metin}");
        }

        private static bool AgHatasi(Exception hata)
        {
            return hata is SocketException || hata is IOException || hata is InvalidDataException ||
                hata is InvalidOperationException || hata is TimeoutException || hata is ArgumentException;
        }

        private static string AdDogrula(string ad)
        {
            ad = ad?.Trim();
            if (string.IsNullOrEmpty(ad) || ad.Length > 32)
                throw new ArgumentException("Kullanıcı adı 1–32 karakter olmalı.", nameof(ad));

            foreach (char karakter in ad)
            {
                if (char.IsControl(karakter))
                    throw new ArgumentException("Kullanıcı adı kontrol karakteri içeremez.", nameof(ad));
            }
            return ad;
        }

        private static bool MesajUygun(string metin)
        {
            return !string.IsNullOrWhiteSpace(metin) && metin.Length <= 2000 &&
                metin.IndexOf('\r') < 0 && metin.IndexOf('\n') < 0;
        }

        private static void PortDogrula(int port)
        {
            if (port < 1 || port > 65535) throw new ArgumentOutOfRangeException(nameof(port), "Port 1–65535 olmalı.");
        }

        private sealed class Calisma
        {
            public Calisma(string ad) { Ad = ad; }
            public string Ad { get; }
            public TcpListener Dinleyici { get; set; }
            public TcpClient Soket { get; set; }
            public Baglanti Hat { get; set; }
        }

        private sealed class Baglanti
        {
            private readonly StreamReader okuyucu;
            private readonly char[] tampon = new char[512];
            private int konum;
            private int uzunluk;

            public Baglanti(TcpClient soket)
            {
                Soket = soket;
                NetworkStream akis = soket.GetStream();
                okuyucu = new StreamReader(akis, Utf8, false, 1024, true);
                Yazici = new StreamWriter(akis, Utf8, 1024, true) { AutoFlush = true, NewLine = "\n" };
            }

            public TcpClient Soket { get; }
            public StreamWriter Yazici { get; }
            public SemaphoreSlim YazmaKilidi { get; } = new SemaphoreSlim(1, 1);
            public string Ad { get; set; }
            public string Kisi { get; set; }

            // Karşı taraf satırı bitirmese bile ayrılan bellek sınırlı kalır.
            public async Task<string> SatirOkuAsync(int sinir)
            {
                StringBuilder satir = new StringBuilder();
                while (true)
                {
                    if (konum == uzunluk)
                    {
                        uzunluk = await okuyucu.ReadAsync(tampon, 0, tampon.Length).ConfigureAwait(false);
                        konum = 0;
                        if (uzunluk == 0)
                        {
                            if (satir.Length == 0) return null;
                            throw new InvalidDataException("Karşı taraf eksik satır gönderdi.");
                        }
                    }

                    int ayirac = Array.IndexOf(tampon, '\n', konum, uzunluk - konum);
                    int son = ayirac < 0 ? uzunluk : ayirac;
                    int miktar = son - konum;
                    if (satir.Length + miktar > sinir) throw new InvalidDataException("Gelen satır çok uzun.");
                    satir.Append(tampon, konum, miktar);
                    konum = ayirac < 0 ? son : son + 1;
                    if (ayirac >= 0) return satir.ToString();
                }
            }
        }
    }
}
