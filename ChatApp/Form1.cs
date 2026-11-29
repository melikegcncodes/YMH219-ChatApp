using System;
using System.Drawing;
using System.Net;
using System.Windows.Forms;

namespace ChatApp
{
    public partial class Form1 : Form
    {
        private readonly SohbetServisi servis = new SohbetServisi();
        private bool baglaniyor;
        private bool gonderiliyor;
        private bool kapaniyor;

        public Form1()
        {
            InitializeComponent();

            BackColor = Color.LightSkyBlue;
            foreach (Button buton in new[] { btnBaglan, btnBaglantiKes, btnGonder })
            {
                buton.UseVisualStyleBackColor = false;
                buton.BackColor = Color.SteelBlue;
                buton.ForeColor = Color.White;
                buton.FlatStyle = FlatStyle.Flat;
            }

            cmbRol.Items.Clear();
            cmbRol.Items.AddRange(new object[] { "Sunucu", "İstemci" });
            cmbRol.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRol.SelectedIndex = 0;
            txtKullaniciAdi.MaxLength = 32;
            txtMesaj.MaxLength = 2000;
            lstMesajlar.Items.Clear();
            lstIstemciler.Items.Clear();
            lstMesajlar.HorizontalScrollbar = true;
            lstIstemciler.HorizontalScrollbar = true;
            AcceptButton = btnGonder;

            btnBaglan.Click += Baglan_Click;
            btnBaglantiKes.Click += BaglantiKes_Click;
            btnGonder.Click += Gonder_Click;
            cmbRol.SelectedIndexChanged += (s, e) => DurumuGuncelle();
            servis.MesajEklendi += mesaj => Arayuzda(() => SatirEkle(mesaj));
            servis.BilgiGeldi += bilgi => Arayuzda(() => BilgiEkle(bilgi));
            servis.DurumDegisti += () => Arayuzda(DurumuGuncelle);

            // Ekran ölçeği uygulandıktan sonra pencereyi içeriğe göre boyutlandırır.
            Shown += (s, e) =>
            {
                int sag = 0;
                int alt = 0;
                foreach (Control kontrol in Controls)
                {
                    sag = Math.Max(sag, kontrol.Right);
                    alt = Math.Max(alt, kontrol.Bottom);
                }
                ClientSize = new Size(sag + 20, alt + 20);
                CenterToScreen();
            };
            FormClosing += (s, e) =>
            {
                kapaniyor = true;
                servis.Dispose();
            };
            Disposed += (s, e) => servis.Dispose();
            DurumuGuncelle();
        }

        private async void Baglan_Click(object sender, EventArgs e)
        {
            if (baglaniyor || servis.Calisiyor) return;

            string ad = txtKullaniciAdi.Text.Trim();
            if (string.IsNullOrWhiteSpace(ad))
            {
                MessageBox.Show(this, "Kullanıcı adını yaz.", "Kullanıcı adı",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtKullaniciAdi.Focus();
                return;
            }

            bool sunucu = cmbRol.SelectedIndex == 0;
            string adres = txtAdres.Text.Trim();
            IPAddress ip;
            if (!sunucu && !IPAddress.TryParse(adres, out ip))
            {
                MessageBox.Show(this, "Geçerli bir IP adresi yaz. Aynı bilgisayarda 127.0.0.1 kullan.",
                    "Sunucu adresi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtAdres.Focus();
                return;
            }

            baglaniyor = true;
            DurumuGuncelle();
            try
            {
                if (sunucu)
                    servis.SunucuBaslat((int)numPort.Value, ad);
                else
                    await servis.BaglanAsync(adres, (int)numPort.Value, ad);
            }
            catch (Exception hata) when (hata is ArgumentException || hata is InvalidOperationException)
            {
                BilgiEkle(hata.Message);
            }
            finally
            {
                baglaniyor = false;
                if (!kapaniyor)
                {
                    DurumuGuncelle();
                    if (servis.Bagli) txtMesaj.Focus();
                }
            }
        }

        private void BaglantiKes_Click(object sender, EventArgs e)
        {
            servis.Durdur();
            DurumuGuncelle();
        }

        private async void Gonder_Click(object sender, EventArgs e)
        {
            if (gonderiliyor || !servis.Bagli) return;
            string mesaj = txtMesaj.Text.Trim();
            if (string.IsNullOrWhiteSpace(mesaj))
            {
                MessageBox.Show(this, "Önce bir mesaj yaz.", "Mesaj",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtMesaj.Focus();
                return;
            }

            gonderiliyor = true;
            DurumuGuncelle();
            try
            {
                await servis.GonderAsync(mesaj);
                if (!kapaniyor && servis.Bagli) txtMesaj.Clear();
            }
            catch (Exception hata) when (hata is ArgumentException || hata is InvalidOperationException)
            {
                BilgiEkle(hata.Message);
            }
            finally
            {
                gonderiliyor = false;
                if (!kapaniyor)
                {
                    DurumuGuncelle();
                    if (servis.Bagli) txtMesaj.Focus();
                }
            }
        }

        private void DurumuGuncelle()
        {
            if (kapaniyor) return;
            bool ayarlanabilir = !servis.Calisiyor && !baglaniyor;
            bool sunucu = cmbRol.SelectedIndex == 0;
            cmbRol.Enabled = ayarlanabilir;
            txtKullaniciAdi.Enabled = ayarlanabilir;
            numPort.Enabled = ayarlanabilir;
            txtAdres.Enabled = ayarlanabilir && !sunucu;
            btnBaglan.Enabled = ayarlanabilir;
            btnBaglan.Text = sunucu ? "Sunucuyu Başlat" : "Bağlan";
            btnBaglantiKes.Enabled = servis.Calisiyor || baglaniyor;
            btnGonder.Enabled = servis.Bagli && !gonderiliyor && !baglaniyor;
            txtMesaj.Enabled = servis.Bagli && !gonderiliyor && !baglaniyor;
            label6.Text = sunucu ? "Bağlı istemciler" : "Bağlı sunucu";

            lstIstemciler.Items.Clear();
            string kisi = servis.BagliKisi;
            if (!string.IsNullOrEmpty(kisi)) lstIstemciler.Items.Add(kisi);

            if (baglaniyor)
                lblDurum.Text = "Durum — Bağlanıyor…";
            else if (servis.Bagli)
                lblDurum.Text = "Durum — Bağlı (" + (servis.SunucuMu ? "Sunucu" : "İstemci") + ")";
            else if (servis.Calisiyor && servis.SunucuMu)
                lblDurum.Text = "Durum — Sunucu açık, istemci bekleniyor";
            else
                lblDurum.Text = "Durum — Bağlı değil";
        }

        private void BilgiEkle(string bilgi)
        {
            SatirEkle("[" + DateTime.Now.ToString("HH:mm:ss") + "] Sistem: " + bilgi);
        }

        private void SatirEkle(string satir)
        {
            if (kapaniyor) return;
            lstMesajlar.Items.Add(satir);
            lstMesajlar.TopIndex = lstMesajlar.Items.Count - 1;
        }

        // Ağdan gelen olaylar UI iş parçacığına aktarılır.
        private void Arayuzda(Action islem)
        {
            if (kapaniyor || IsDisposed || Disposing || !IsHandleCreated) return;
            if (!InvokeRequired)
            {
                islem();
                return;
            }
            try
            {
                BeginInvoke((Action)(() => Arayuzda(islem)));
            }
            catch (InvalidOperationException) when (kapaniyor || IsDisposed || Disposing || !IsHandleCreated)
            {
                // Pencere kapanırken sırada kalan UI güncellemesi uygulanmaz.
            }
        }
    }
}
