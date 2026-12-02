using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Emgu.CV;
using Yoklama.Ortak;

namespace WindowsFormsApp56
{
    public class Form1 : Form
    {
        // Kamera ve tanıma
        private readonly KameraGoruntusu kamera = new KameraGoruntusu();
        private readonly Button btnCamera = new Button();
        private readonly AnahtarDugme chkRecognize = new AnahtarDugme();
        private readonly Label lblYuzBilgi = new Label();
        private readonly Timer timer = new Timer();

        // Başlık: rozetler ve ekran düğmeleri
        private readonly Rozet rozetSunucu = new Rozet();
        private readonly Rozet rozetOturum = new Rozet();
        private readonly Button btnOgrenciKaydi = new Button();
        private readonly Button btnAyarlar = new Button();

        // Ayarlar penceresindekiler (ilk açılışta kurulur, kapatınca gizlenir)
        private readonly Button btnTrain = new Button();
        private readonly AnahtarDugme chkTestModu = new AnahtarDugme();
        private readonly NumericUpDown numEsik = new NumericUpDown();
        private readonly ListBox lstGonderimler = new ListBox();
        private Form _ayarlar;

        // Alt durum çubuğu
        private readonly Label lblStatus = new Label();
        private readonly Label lblKayitliYuz = new Label();

        // Yoklama (sunucu)
        private readonly ComboBox cmbOturum = new ComboBox();
        private readonly Button btnOturumYenile = new Button();
        private readonly AnahtarDugme chkYoklamaGonder = new AnahtarDugme();
        private readonly Label lblSunucu = new Label();
        private readonly Timer gonderimTimer = new Timer();
        private readonly Timer oturumTimer = new Timer();
        private YoklamaIstemcisi _istemci;
        private YoklamaGonderici _gonderici;
        private GidenKutusu _kutu;
        private bool _anahtarUyarisiGosterildi;
        private bool _beklemeYazildi;

        // Sayaç ve son gelenler (seçili oturum için, bu kameradan gelenler)
        private readonly Label lblGelen = new Label();
        private readonly Label lblToplam = new Label();
        private readonly Label lblYuzde = new Label();
        private readonly IlerlemeCubugu ilerleme = new IlerlemeCubugu();
        private readonly SonGelenListesi lstSonGelenler = new SonGelenListesi();
        private readonly Label lblBos = new Label();
        private readonly HashSet<string> _gelenler = new HashSet<string>();
        private int? _sayacOturumId;
        private int? _toplam;

        private VideoCapture _capture;
        private BusinessRecognition _recognition;
        private IOgrenciServisi _ogrenciServisi;
        private Dictionary<string, string> _adlar = new Dictionary<string, string>();

        public Form1()
        {
            BuildUi();
            Load += Form1_Load;
            FormClosing += Form1_FormClosing;
            timer.Interval = 40;
            timer.Tick += Timer_Tick;
            gonderimTimer.Interval = 1000;
            gonderimTimer.Tick += GonderimTimer_Tick;
            // Öğretmen oturumu kapatıp yenisini açınca kamera eski oturumda kalmasın:
            // liste düzenli yenilenir, seçili oturum kapandıysa ve tek açık oturum varsa o seçilir.
            oturumTimer.Interval = 20000;
            oturumTimer.Tick += async (s, e) =>
            {
                if (btnOturumYenile.Enabled && !cmbOturum.DroppedDown) await OturumlariYenileAsync(sessiz: true);
            };
        }

        private void BuildUi()
        {
            // Yerleşim: üstte başlık (logo, durum rozetleri, Öğrenciler / Ayarlar), solda kamera,
            // sağda ders oturumu, sayaç ve son gelenler kartları, altta durum çubuğu.
            // Eğitim, test modu, eşik ve gönderim kaydı "Ayarlar" penceresinde.
            // Eski "Kişi adı / Yüzü Kaydet" alanları kaldırıldı: rıza almadan ve isimle yüz kaydediyordu (KVKK).
            // Öğrenci kaydı yalnızca "Öğrenciler" ekranından, rıza onayıyla yapılır.
            Text = "Yoklama Sistemi - Kamera";
            Font = Tema.YaziNormal; // kontroller eklenmeden önce: hepsi bu yazı tipini alır
            ClientSize = new Size(1148, 704);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            // --- Kamera
            kamera.Location = new Point(16, 68);
            kamera.Size = new Size(720, 540);

            btnCamera.Text = "Kamerayı Başlat";
            btnCamera.Location = new Point(16, 620);
            btnCamera.Size = new Size(190, 40);
            btnCamera.Click += BtnCamera_Click;

            chkRecognize.Text = "Yüz tanıma";
            chkRecognize.Location = new Point(226, 626);
            chkRecognize.Size = new Size(150, 28);

            lblYuzBilgi.Location = new Point(400, 620);
            lblYuzBilgi.Size = new Size(336, 40);
            lblYuzBilgi.TextAlign = ContentAlignment.MiddleRight;
            lblYuzBilgi.ForeColor = Tema.SolukMetin;

            // Ayarlar penceresindeki kontroller (pencere ilk açılışta kurulur, değerler hemen kullanılır)
            chkTestModu.CheckedChanged += (s, e) =>
            {
                if (_recognition != null) _recognition.TestModu = chkTestModu.Checked;
            };
            numEsik.Minimum = 1;
            numEsik.Maximum = 300;
            numEsik.Value = 80;
            numEsik.ValueChanged += (s, e) =>
            {
                if (_recognition != null) _recognition.Classifier.Threshold = (double)numEsik.Value;
                kamera.SagUstBilgi = "Eşik " + numEsik.Value;
            };
            btnTrain.Text = "Modeli Yeniden Eğit";
            btnTrain.Click += BtnTrain_Click;
            lstGonderimler.HorizontalScrollbar = true;
            kamera.SagUstBilgi = "Eşik " + numEsik.Value;

            Controls.AddRange(new Control[]
            {
                kamera, btnCamera, chkRecognize, lblYuzBilgi,
                OturumKartiniOlustur(), SayacKartiniOlustur(), SonGelenlerKartiniOlustur(),
                DurumCubugunuOlustur(), BaslikOlustur()
            });

            Tema.Birincil(btnCamera);
            Tema.Uygula(this);
            SayaciGoster();
            RozetleriGuncelle();
        }

        private Panel BaslikOlustur()
        {
            var baslik = Tema.BaslikCubugu("Yoklama Sistemi", "Kamera istasyonu · yüz tanımalı yoklama");

            btnOgrenciKaydi.Text = "Öğrenciler";
            btnOgrenciKaydi.Size = new Size(110, 32);
            btnOgrenciKaydi.Click += BtnOgrenciKaydi_Click;

            btnAyarlar.Text = "Ayarlar";
            btnAyarlar.Size = new Size(90, 32);
            btnAyarlar.Click += (s, e) => AyarlariGoster();

            // Sağdan sola: Ayarlar, Öğrenciler, sunucu rozeti, oturum rozeti
            var sag = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Size = new Size(720, 52),
                Location = new Point(ClientSize.Width - 16 - 720, 0),
                Padding = new Padding(0, 9, 0, 0),
                BackColor = Tema.Kart
            };
            btnAyarlar.Margin = new Padding(8, 1, 0, 0);
            btnOgrenciKaydi.Margin = new Padding(8, 1, 0, 0);
            rozetSunucu.Margin = new Padding(14, 4, 0, 0);
            rozetOturum.Margin = new Padding(8, 4, 0, 0);
            sag.Controls.AddRange(new Control[] { btnAyarlar, btnOgrenciKaydi, rozetSunucu, rozetOturum });
            baslik.Controls.Add(sag);
            return baslik;
        }

        private Kart OturumKartiniOlustur()
        {
            var kart = new Kart { Baslik = "DERS OTURUMU", Location = new Point(752, 68), Size = new Size(380, 150) };

            cmbOturum.Location = new Point(14, 32);
            cmbOturum.Width = 268;
            cmbOturum.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbOturum.FlatStyle = FlatStyle.Flat;
            cmbOturum.DropDownWidth = 400; // ders adları kutudan uzun
            cmbOturum.SelectedIndexChanged += (s, e) => SeciliOturumuUygula();

            btnOturumYenile.Text = "Yenile";
            btnOturumYenile.Location = new Point(290, 31);
            btnOturumYenile.Size = new Size(76, 27);
            btnOturumYenile.Click += async (s, e) => await OturumlariYenileAsync();

            chkYoklamaGonder.Text = "Tanınanları yoklamaya gönder";
            chkYoklamaGonder.Location = new Point(14, 70);
            chkYoklamaGonder.Size = new Size(352, 28);
            chkYoklamaGonder.CheckedChanged += (s, e) =>
            {
                if (chkYoklamaGonder.Checked) chkRecognize.Checked = true; // tanıma kapalıyken gönderecek bir şey olmaz
                SeciliOturumuUygula();
            };

            lblSunucu.Location = new Point(14, 104);
            lblSunucu.Size = new Size(352, 38);
            lblSunucu.Font = Tema.YaziKucuk;
            lblSunucu.ForeColor = Tema.SolukMetin;

            kart.Controls.AddRange(new Control[] { cmbOturum, btnOturumYenile, chkYoklamaGonder, lblSunucu });
            return kart;
        }

        private Kart SayacKartiniOlustur()
        {
            var kart = new Kart { Baslik = "BU DERSE GELEN", Location = new Point(752, 230), Size = new Size(380, 112) };

            lblGelen.AutoSize = true;
            lblGelen.Font = Tema.YaziSayac;
            lblGelen.Location = new Point(10, 26);
            lblGelen.SizeChanged += (s, e) => lblToplam.Left = lblGelen.Right;

            lblToplam.AutoSize = true;
            lblToplam.Font = Tema.YaziBaslik;
            lblToplam.ForeColor = Tema.SolukMetin;
            lblToplam.Location = new Point(60, 46);

            lblYuzde.Location = new Point(250, 40);
            lblYuzde.Size = new Size(116, 30);
            lblYuzde.TextAlign = ContentAlignment.MiddleRight;
            lblYuzde.Font = Tema.YaziBaslik;
            lblYuzde.ForeColor = Color.FromArgb(22, 163, 74);

            ilerleme.Location = new Point(14, 86);
            ilerleme.Size = new Size(352, 8);

            kart.Controls.AddRange(new Control[] { lblGelen, lblToplam, lblYuzde, ilerleme });
            return kart;
        }

        private Kart SonGelenlerKartiniOlustur()
        {
            var kart = new Kart { Baslik = "SON GELENLER", Location = new Point(752, 354), Size = new Size(380, 306) };

            lstSonGelenler.Location = new Point(10, 32);
            lstSonGelenler.Size = new Size(360, 264);

            lblBos.Text = "Henüz kimse gelmedi.\nYoklama açıkken taninan öğrenciler burada görünür.";
            lblBos.Location = new Point(20, 110);
            lblBos.Size = new Size(340, 60);
            lblBos.TextAlign = ContentAlignment.MiddleCenter;
            lblBos.ForeColor = Tema.PasifMetin;

            kart.Controls.Add(lblBos);
            kart.Controls.Add(lstSonGelenler);
            lblBos.BringToFront();
            return kart;
        }

        private Panel DurumCubugunuOlustur()
        {
            var cubuk = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Tema.Kart };
            cubuk.Paint += (s, e) =>
            {
                using (var k = new Pen(Tema.KartKenar))
                    e.Graphics.DrawLine(k, 0, 0, cubuk.Width, 0);
            };

            lblStatus.Location = new Point(16, 1);
            lblStatus.Size = new Size(860, 29);
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblStatus.Font = Tema.YaziKucuk;
            lblStatus.ForeColor = Tema.SolukMetin;
            lblStatus.AutoEllipsis = true;

            lblKayitliYuz.Location = new Point(ClientSize.Width - 16 - 250, 1);
            lblKayitliYuz.Size = new Size(250, 29);
            lblKayitliYuz.TextAlign = ContentAlignment.MiddleRight;
            lblKayitliYuz.Font = Tema.YaziKucuk;
            lblKayitliYuz.ForeColor = Tema.SolukMetin;

            cubuk.Controls.Add(lblStatus);
            cubuk.Controls.Add(lblKayitliYuz);
            return cubuk;
        }

        /// <summary>Ayarlar penceresi: test modu, eşik, modeli yeniden eğitme ve gönderim kaydı.</summary>
        private void AyarlariGoster()
        {
            if (_ayarlar == null)
            {
                _ayarlar = new Form
                {
                    Text = "Ayarlar",
                    ClientSize = new Size(420, 512),
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.CenterParent
                };
                // Kapatınca yok olmasın, gizlensin: kontroller ve gönderim kaydı korunur
                _ayarlar.FormClosing += (s, e) =>
                {
                    if (e.CloseReason == CloseReason.UserClosing)
                    {
                        e.Cancel = true;
                        _ayarlar.Hide();
                    }
                };

                var tanima = new Kart { Baslik = "TANIMA", Location = new Point(16, 68), Size = new Size(388, 196) };

                chkTestModu.Text = "Test modu (ad yerine no ve uzaklık)";
                chkTestModu.Location = new Point(14, 30);
                chkTestModu.Size = new Size(360, 28);

                var lblEsik = new Label { Text = "Eşik (uzaklık)", Location = new Point(14, 72), AutoSize = true, Font = Tema.YaziKalin };
                numEsik.Location = new Point(284, 68);
                numEsik.Width = 90;

                var lblEsikAciklama = new Label
                {
                    Text = "Küçük değer daha katı: yanlış tanıma azalır, tanınmayan öğrenci artar.",
                    Location = new Point(14, 100),
                    Size = new Size(360, 36),
                    Font = Tema.YaziKucuk,
                    ForeColor = Tema.SolukMetin
                };

                btnTrain.Location = new Point(14, 146);
                btnTrain.Size = new Size(360, 34);

                tanima.Controls.AddRange(new Control[] { chkTestModu, lblEsik, numEsik, lblEsikAciklama, btnTrain });

                var kayit = new Kart { Baslik = "GÖNDERİM KAYDI (EN YENİ ÜSTTE)", Location = new Point(16, 276), Size = new Size(388, 220) };
                lstGonderimler.Location = new Point(10, 32);
                lstGonderimler.Size = new Size(368, 178);
                lstGonderimler.BorderStyle = BorderStyle.None;
                kayit.Controls.Add(lstGonderimler);

                _ayarlar.Controls.AddRange(new Control[]
                {
                    tanima, kayit,
                    Tema.BaslikCubugu("Ayarlar", "Tanıma ayarları ve sunucuya gönderilen işler")
                });
                Tema.Uygula(_ayarlar);
                lstGonderimler.BorderStyle = BorderStyle.None;
            }
            if (!_ayarlar.Visible) _ayarlar.Show(this);
            _ayarlar.Activate();
        }

        /// <summary>Başlıktaki oturum ve sunucu rozetlerini günceller.</summary>
        private void RozetleriGuncelle()
        {
            var secili = cmbOturum.SelectedItem as OturumSecenegi;
            if (secili != null && chkYoklamaGonder.Checked)
                Tema.RozetAyarla(rozetOturum, secili.Oturum.DersKod + " · yoklama açık", Tema.RozetMavi);
            else if (secili != null)
                Tema.RozetAyarla(rozetOturum, secili.Oturum.DersKod + " · gönderim kapalı", Tema.RozetGri);
            else
                Tema.RozetAyarla(rozetOturum, "Oturum seçilmedi", Tema.RozetGri);
        }

        private void SunucuRozeti(string metin, Color[] renk) => Tema.RozetAyarla(rozetSunucu, metin, renk);

        /// <summary>Seçili oturum değiştiyse sayacı sıfırlar ve dersin öğrenci sayısını sunucudan alır.</summary>
        private async void SayaciOturumaGetir(OturumSecenegi secili)
        {
            int? yeniId = secili?.Oturum.Id;
            if (yeniId == _sayacOturumId) return;

            _sayacOturumId = yeniId;
            _toplam = null;
            _gelenler.Clear();
            lstSonGelenler.Items.Clear();
            SayaciGoster();

            if (secili == null || _istemci == null) return;
            try
            {
                var ogrenciler = await _istemci.DersOgrencileriniGetirAsync(secili.Oturum.DersId);
                if (_sayacOturumId == yeniId) // bu arada başka oturum seçilmediyse
                {
                    _toplam = ogrenciler.Count;
                    SayaciGoster();
                }
            }
            catch (InvalidOperationException) { } // toplam bilinmez, sayaç yine çalışır
        }

        private void SayaciGoster()
        {
            lblBos.Visible = lstSonGelenler.Items.Count == 0;
            if (_sayacOturumId == null)
            {
                lblGelen.Text = "–";
                lblToplam.Text = "oturum seçilmedi";
                lblYuzde.Text = "";
                ilerleme.Oran = 0;
                return;
            }
            lblGelen.Text = _gelenler.Count.ToString();
            lblToplam.Text = " / " + (_toplam?.ToString() ?? "?") + " öğrenci";
            lblToplam.Left = lblGelen.Right;
            if (_toplam > 0)
            {
                double oran = (double)_gelenler.Count / _toplam.Value;
                lblYuzde.Text = "%" + Math.Round(oran * 100);
                ilerleme.Oran = oran;
            }
            else
            {
                lblYuzde.Text = "";
                ilerleme.Oran = 0;
            }
        }

        /// <summary>Sunucunun kabul ettiği yoklamayı sayaca ve son gelenlere ekler.</summary>
        private void GeleniEkle(BekleyenIs isim, YoklamaKaydiDto kayit, string kim, bool yeni)
        {
            if (isim.Yoklama == null || isim.Yoklama.OturumId != _sayacOturumId) return;
            if (kayit != null && !kayit.Geldi)
            {
                // Kayıt vardı ama öğretmen "gelmedi" olarak düzeltmiş; kamera bunu geri çeviremez
                kamera.BildirimGoster(kim + " gelmedi olarak işaretli", "Öğretmen düzeltmiş; gerekirse panelden değiştirilir", false);
                return;
            }
            if (!_gelenler.Add(isim.OgrenciNo)) return;

            // Zaten kayıtlıysa ilk geliş saati sunucudaki kayıttan alınır
            DateTime zaman = kayit != null
                ? (kayit.Zaman.Kind == DateTimeKind.Local ? kayit.Zaman : DateTime.SpecifyKind(kayit.Zaman, DateTimeKind.Utc).ToLocalTime())
                : isim.Yoklama.Zaman?.LocalDateTime ?? DateTime.Now;
            lstSonGelenler.Items.Insert(0, new SonGelen(kim, isim.OgrenciNo, zaman));
            SayaciGoster();
            if (yeni)
                kamera.BildirimGoster("Hoş geldin, " + kim, isim.OgrenciNo + " · yoklamaya işlendi", true);
        }

        /// <summary>Açık oturumları sunucudan alır; önceki seçim hâlâ açıksa korunur.</summary>
        private async Task OturumlariYenileAsync(bool sessiz = false)
        {
            if (_istemci == null) return;
            btnOturumYenile.Enabled = false;
            if (!sessiz) lblSunucu.Text = "Oturumlar alınıyor...";
            try
            {
                var oturumlar = await _istemci.AktifOturumlariGetirAsync();
                int? onceki = (cmbOturum.SelectedItem as OturumSecenegi)?.Oturum.Id;

                cmbOturum.BeginUpdate();
                cmbOturum.Items.Clear();
                foreach (var o in oturumlar) cmbOturum.Items.Add(new OturumSecenegi(o));
                cmbOturum.EndUpdate();

                int secilecek = -1;
                for (int i = 0; i < cmbOturum.Items.Count; i++)
                    if (((OturumSecenegi)cmbOturum.Items[i]).Oturum.Id == onceki) secilecek = i;
                if (secilecek < 0 && cmbOturum.Items.Count == 1) secilecek = 0; // tek açık oturum varsa onu seç
                cmbOturum.SelectedIndex = secilecek;

                SunucuRozeti("Sunucu bağlı", Tema.RozetYesil);
                SeciliOturumuUygula();
                if (oturumlar.Count == 0)
                    lblSunucu.Text = "Açık oturum yok. Panelden oturum başlatıp 'Oturumları Yenile'ye basın.";
            }
            catch (InvalidOperationException ex)
            {
                lblSunucu.Text = ex.Message;
                SunucuRozeti("Sunucuya ulaşılamıyor", Tema.RozetKirmizi);
            }
            finally
            {
                btnOturumYenile.Enabled = true;
            }
        }

        private void SeciliOturumuUygula()
        {
            RozetleriGuncelle();
            if (_gonderici == null) return;
            var secili = cmbOturum.SelectedItem as OturumSecenegi;
            SayaciOturumaGetir(secili);
            _gonderici.OturumSec(chkYoklamaGonder.Checked ? secili?.Oturum.Id : null);

            if (secili == null)
                lblSunucu.Text = cmbOturum.Items.Count == 0 ? lblSunucu.Text : "Bir oturum seçin.";
            else if (!chkYoklamaGonder.Checked)
                lblSunucu.Text = "Göndermek için anahtarı açın.";
            else
                lblSunucu.Text = "Tanınan öğrenciler bu oturuma gönderiliyor.";
        }

        private async void GonderimTimer_Tick(object sender, EventArgs e)
        {
            if (_kutu == null || _istemci == null) return;
            var olaylar = await _kutu.IsleAsync(_istemci);
            foreach (var olay in olaylar) GonderimiGoster(olay);
        }

        private void GonderimiGoster(GonderimOlayi olay)
        {
            var y = olay.Yanit;
            var isim = olay.Is;
            string no = isim.OgrenciNo;
            string kim = y.Kayit?.AdSoyad ?? y.Ogrenci?.AdSoyad ?? isim.Ogrenci?.AdSoyad ??
                         (_adlar.TryGetValue(no, out var ad) ? ad : no);

            bool bekliyor = y.Durum == GonderimDurumu.Gecici || y.Durum == GonderimDurumu.AnahtarHatali;
            if (bekliyor)
            {
                // Sunucu kapalıyken her saniye aynı satır eklenmesin: bir kez yaz, durumu etikette göster
                lblSunucu.Text = (y.Durum == GonderimDurumu.AnahtarHatali ? "Cihaz anahtarı geçersiz." : y.Mesaj) +
                                 "\nKuyrukta bekleyen: " + _kutu.Sayi + " (tekrar denenecek)";
                if (y.Durum == GonderimDurumu.AnahtarHatali) SunucuRozeti("Cihaz anahtarı geçersiz", Tema.RozetKirmizi);
                else SunucuRozeti("Çevrimdışı · " + _kutu.Sayi + " bekliyor", Tema.RozetSari);
                if (_beklemeYazildi) return;
                _beklemeYazildi = true;
                if (y.Durum == GonderimDurumu.AnahtarHatali && !_anahtarUyarisiGosterildi)
                {
                    _anahtarUyarisiGosterildi = true;
                    MessageBox.Show("Sunucu cihaz anahtarını kabul etmedi. " + SunucuAyarlari.DosyaAdi +
                                    " dosyasındaki \"cihazAnahtari\" değerini kontrol edin. Kayıtlar kuyrukta bekliyor.",
                        "Sunucuya gönderilemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                SatirEkle("… " + (y.Durum == GonderimDurumu.AnahtarHatali ? "Cihaz anahtarı geçersiz" : y.Mesaj) +
                          " Bekleyen işler saklandı.");
                return;
            }

            SunucuRozeti("Sunucu bağlı", Tema.RozetYesil);
            if (_beklemeYazildi)
            {
                _beklemeYazildi = false;
                SeciliOturumuUygula(); // etiketteki bekleme mesajını kaldır
            }

            bool yeni = y.Durum == GonderimDurumu.Kaydedildi;
            bool zaten = y.Durum == GonderimDurumu.ZatenVardi;
            string satir;
            switch (isim.Tur)
            {
                case IsTuru.Yoklama:
                    if (yeni || zaten) GeleniEkle(isim, y.Kayit, kim, yeni);
                    else kamera.BildirimGoster(kim + " yoklamaya eklenemedi", y.Mesaj, false);
                    satir = yeni ? "✓ " + kim + " geldi"
                          : zaten ? "= " + kim + " zaten kayıtlı"
                          : "✗ " + kim + ": " + y.Mesaj;
                    break;
                case IsTuru.OgrenciKaydet:
                    if (zaten) return; // açılıştaki eşitleme: sunucuda zaten var, gösterecek bir şey yok
                    satir = yeni ? "+ " + kim + " sunucuya kaydedildi"
                          : "✗ " + kim + " sunucuya kaydedilemedi: " + y.Mesaj;
                    break;
                case IsTuru.DerseEkle:
                    satir = yeni || zaten ? "+ " + kim + " → " + isim.DersKod + " dersine eklendi"
                          : "✗ " + kim + " " + isim.DersKod + " dersine eklenemedi: " + y.Mesaj;
                    break;
                default: // OgrenciSil
                    satir = yeni || zaten ? "− " + no + " sunucudan silindi"
                          : "✗ " + no + " sunucudan silinemedi: " + y.Mesaj;
                    break;
            }
            SatirEkle(satir);
        }

        private void SatirEkle(string satir)
        {
            lstGonderimler.Items.Insert(0, DateTime.Now.ToString("HH:mm:ss") + " " + satir);
            while (lstGonderimler.Items.Count > 200) lstGonderimler.Items.RemoveAt(lstGonderimler.Items.Count - 1);
        }

        /// <summary>Açık oturum listesindeki bir satır.</summary>
        private sealed class OturumSecenegi
        {
            public OturumSecenegi(AktifOturumDto oturum) { Oturum = oturum; }
            public AktifOturumDto Oturum { get; }
            public override string ToString() =>
                Oturum.DersKod + " - " + Oturum.DersAd + " (#" + Oturum.Id + ", " +
                Oturum.Baslangic.ToLocalTime().ToString("HH:mm") + ")";
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                _recognition = new BusinessRecognition(
                    Path.Combine(baseDir, "haarcascade_frontalface_default.xml"),
                    Path.Combine(baseDir, "TrainedFaces"));
                numEsik.Value = (decimal)Math.Max(1, Math.Min(300, _recognition.Classifier.Threshold));
                _recognition.KareyeCiz = false; // çerçeve ve isim KameraGoruntusu'nde çizilir

                // Sunucuya gidecek işler (yoklama, öğrenci kaydı/silme) diskte sırayla bekler
                _kutu = new GidenKutusu(_recognition.Classifier.FacesFolder);
                if (_kutu.YuklemeUyarisi != null)
                    MessageBox.Show(_kutu.YuklemeUyarisi, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);

                var sunuculu = new SunuculuOgrenciServisi(
                    new YerelOgrenciServisi(Path.Combine(_recognition.Classifier.FacesFolder, "ogrenciler.json")),
                    _kutu);
                _ogrenciServisi = sunuculu;
                _gonderici = new YoklamaGonderici(_kutu);
                sunuculu.OgrenciSilindi += no => _gonderici.OgrenciUnut(no);
                AdlariYukle();
                try { sunuculu.SunucuyaEsitle(); }
                catch (InvalidOperationException) { } // kayıt dosyası bozuk: AdlariYukle zaten uyardı
                // Ad, her karede dosyadan değil bellekteki listeden okunur
                _recognition.AdCozucu = no => _adlar.TryGetValue(no, out var ad) ? ad : null;

                SetStatus("Hazır. Kamerayı başlatın, sonra derse ait oturumu seçip yoklamayı açın.");
                KayitliYuzGoster();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Başlatma hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                btnCamera.Enabled = btnTrain.Enabled = btnOgrenciKaydi.Enabled = chkRecognize.Enabled = false;
                chkTestModu.Enabled = numEsik.Enabled = false;
                chkYoklamaGonder.Enabled = btnOturumYenile.Enabled = false;
                return;
            }

            SunucuyaBaglan();
        }

        /// <summary>
        /// Sunucu ayarını okur ve açık oturumları ister. Sunucu kapalıysa tanıma yine çalışır,
        /// işler kuyrukta bekler. Ayar hatalıysa da işler kuyrukta kalır (ayar düzeltilip program yeniden açılınca gider).
        /// </summary>
        private async void SunucuyaBaglan()
        {
            SunucuRozeti("Sunucuya bağlanıyor", Tema.RozetGri);
            try
            {
                _istemci = new YoklamaIstemcisi(SunucuAyarlari.Yukle(AppDomain.CurrentDomain.BaseDirectory));
                if (_ogrenciServisi is SunuculuOgrenciServisi sunuculu) sunuculu.Istemci = _istemci; // ders seçimi için
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is UriFormatException || ex is IOException)
            {
                lblSunucu.Text = "Sunucu ayarı hatalı: " + ex.Message;
                SunucuRozeti("Sunucu ayarı hatalı", Tema.RozetKirmizi);
                chkYoklamaGonder.Enabled = btnOturumYenile.Enabled = false;
                return;
            }
            gonderimTimer.Start();
            oturumTimer.Start();
            await OturumlariYenileAsync();
        }

        private void BtnCamera_Click(object sender, EventArgs e)
        {
            if (timer.Enabled) { StopCamera(); return; }

            Cursor = Cursors.WaitCursor;
            try
            {
                _capture = OpenCamera(VideoCapture.API.DShow) ?? OpenCamera(VideoCapture.API.Any);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            if (_capture == null)
            {
                MessageBox.Show("Kamera açılamadı. Başka bir uygulama kamerayı kullanıyor olabilir.",
                    "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            timer.Start();
            btnCamera.Text = "Kamerayı Durdur";
            Tema.Ikincil(btnCamera);
            kamera.Canli = true;
        }

        private static VideoCapture OpenCamera(VideoCapture.API api)
        {
            try
            {
                var cap = new VideoCapture(0, api);
                if (cap.IsOpened) return cap;
                cap.Dispose();
            }
            catch (Exception) { }
            return null;
        }

        private void StopCamera()
        {
            timer.Stop();
            _capture?.Dispose();
            _capture = null;
            btnCamera.Text = "Kamerayı Başlat";
            Tema.Birincil(btnCamera);
            kamera.Canli = false;
            kamera.Temizle();
            lblYuzBilgi.Text = "";
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_capture == null || _recognition == null) return;
            try
            {
                using (var frame = _capture.QueryFrame())
                {
                    if (frame == null || frame.IsEmpty) return;

                    Mat face;
                    int count = _recognition.Process(frame, chkRecognize.Checked, out face);

                    face?.Dispose(); // kayıt ekranı kendi karelerini alır; burada yüz saklanmaz

                    if (_gonderici != null && chkRecognize.Checked)
                    {
                        var simdi = DateTimeOffset.Now;
                        foreach (var t in _recognition.SonTanimalar)
                            _gonderici.Tanindi(t.EnYakinEtiket, t.Mesafe, simdi);
                    }

                    kamera.GoruntuAyarla(frame.ToBitmap(), _recognition.SonYuzler);

                    int taninan = _recognition.SonTanimalar.Count;
                    lblYuzBilgi.Text = count == 0 ? "Karede yüz yok"
                        : count + " yüz" + (chkRecognize.Checked ? " · " + taninan + " tanındı" : "");
                }
            }
            catch (Exception ex)
            {
                StopCamera();
                MessageBox.Show("Görüntü işlenirken hata: " + ex.Message, "Hata",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnTrain_Click(object sender, EventArgs e)
        {
            try
            {
                if (_recognition.Classifier.Train())
                {
                    SetStatus("Eğitim tamam. Resim sayısı: " + _recognition.Classifier.FaceCount +
                              "\nKişiler: " + string.Join(", ", _recognition.Classifier.Names));
                    KayitliYuzGoster();
                    chkRecognize.Checked = true;
                }
                else
                    SetStatus("Eğitilecek yüz resmi yok. Önce 'Öğrenciler' ekranından öğrenci kaydedin.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Eğitim hatası: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnOgrenciKaydi_Click(object sender, EventArgs e)
        {
            if (_capture != null) StopCamera(); // iki form aynı kamerayı açamaz

            // K4: liste ekranından yeni kayıt da silme de yapılır
            using (var form = new OgrenciListesiForm(_recognition, _ogrenciServisi))
                form.ShowDialog(this);
            AdlariYukle(); // yeni öğrencinin adı görünsün, silinen öğrencinin adı kalksın

            KayitliYuzGoster();
        }

        /// <summary>Öğrenci no → ad soyad listesini kayıt dosyasından yeniden okur.</summary>
        private void AdlariYukle()
        {
            var adlar = new Dictionary<string, string>();
            try
            {
                foreach (var o in _ogrenciServisi.Listele())
                    if (!string.IsNullOrWhiteSpace(o.OgrenciNo) && !string.IsNullOrWhiteSpace(o.AdSoyad))
                        adlar[o.OgrenciNo.Trim()] = o.AdSoyad.Trim();
            }
            catch (InvalidOperationException ex)
            {
                // Kayıt dosyası bozuksa tanıma yine çalışır, adlar yerine numara görünür
                MessageBox.Show(ex.Message + "\nTanımada ad yerine öğrenci numarası gösterilecek.",
                    "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            _adlar = adlar;
        }

        /// <summary>Alt durum çubuğuna yazar (tek satır: satır sonları " · " olur).</summary>
        private void SetStatus(string text)
        {
            lblStatus.Text = (text ?? "").Replace("\n", "  ·  ");
        }

        private void KayitliYuzGoster()
        {
            if (_recognition == null) return;
            lblKayitliYuz.Text = "Kayıtlı yüz resmi: " + _recognition.Classifier.FaceCount +
                                 " · Kişi: " + _recognition.Classifier.Names.Count;
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Gönderilmemiş işler diskte (GidenKutusu) kalır, bir sonraki açılışta gönderilir
            StopCamera();
            gonderimTimer.Stop();
            oturumTimer.Stop();
            _recognition?.Dispose();
            _istemci?.Dispose();
            _ayarlar?.Dispose();
        }
    }
}
