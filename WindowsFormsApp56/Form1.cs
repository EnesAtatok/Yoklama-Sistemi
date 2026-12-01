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
        private readonly PictureBox pictureBox = new PictureBox();
        private readonly TextBox txtName = new TextBox();
        private readonly Button btnCamera = new Button();
        private readonly Button btnSave = new Button();
        private readonly Button btnTrain = new Button();
        private readonly CheckBox chkRecognize = new CheckBox();
        private readonly Button btnOgrenciKaydi = new Button();
        private readonly CheckBox chkTestModu = new CheckBox();
        private readonly NumericUpDown numEsik = new NumericUpDown();
        private readonly Label lblStatus = new Label();
        private readonly Timer timer = new Timer();

        // Yoklama (sunucu)
        private readonly ComboBox cmbOturum = new ComboBox();
        private readonly Button btnOturumYenile = new Button();
        private readonly CheckBox chkYoklamaGonder = new CheckBox();
        private readonly Label lblSunucu = new Label();
        private readonly ListBox lstGonderimler = new ListBox();
        private readonly Timer gonderimTimer = new Timer();
        private YoklamaIstemcisi _istemci;
        private YoklamaGonderici _gonderici;
        private GidenKutusu _kutu;
        private bool _anahtarUyarisiGosterildi;
        private bool _beklemeYazildi;

        private VideoCapture _capture;
        private BusinessRecognition _recognition;
        private Mat _lastFace;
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
        }

        private void BuildUi()
        {
            Text = "Yüz Tanıma";
            ClientSize = new Size(1150, 520);
            StartPosition = FormStartPosition.CenterScreen;

            pictureBox.Location = new Point(12, 12);
            pictureBox.Size = new Size(640, 480);
            pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            pictureBox.BackColor = Color.Black;

            var lblName = new Label { Text = "Kişi adı:", Location = new Point(670, 14), AutoSize = true };
            txtName.Location = new Point(670, 36);
            txtName.Width = 210;

            btnCamera.Text = "Kamerayı Başlat";
            btnCamera.Location = new Point(670, 76);
            btnCamera.Size = new Size(210, 34);
            btnCamera.Click += BtnCamera_Click;

            btnSave.Text = "Yüzü Kaydet";
            btnSave.Location = new Point(670, 120);
            btnSave.Size = new Size(210, 34);
            btnSave.Click += BtnSave_Click;

            btnTrain.Text = "Eğit";
            btnTrain.Location = new Point(670, 164);
            btnTrain.Size = new Size(210, 34);
            btnTrain.Click += BtnTrain_Click;

            chkRecognize.Text = "Tanımayı aç";
            chkRecognize.Location = new Point(670, 212);
            chkRecognize.AutoSize = true;

            btnOgrenciKaydi.Text = "Öğrenciler (kayıt / silme)";
            btnOgrenciKaydi.Location = new Point(670, 244);
            btnOgrenciKaydi.Size = new Size(210, 34);
            btnOgrenciKaydi.Click += BtnOgrenciKaydi_Click;

            chkTestModu.Text = "Test modu (no ve uzaklık)";
            chkTestModu.Location = new Point(670, 288);
            chkTestModu.AutoSize = true;
            chkTestModu.CheckedChanged += (s, e) =>
            {
                if (_recognition != null) _recognition.TestModu = chkTestModu.Checked;
            };

            var lblEsik = new Label { Text = "Eşik (uzaklık):", Location = new Point(670, 320), AutoSize = true };
            numEsik.Location = new Point(790, 316);
            numEsik.Width = 90;
            numEsik.Minimum = 1;
            numEsik.Maximum = 300;
            numEsik.Value = 80;
            numEsik.ValueChanged += (s, e) =>
            {
                if (_recognition != null) _recognition.Classifier.Threshold = (double)numEsik.Value;
            };

            lblStatus.Location = new Point(670, 352);
            lblStatus.Size = new Size(210, 138);

            Controls.AddRange(new Control[]
            {
                pictureBox, lblName, txtName, btnCamera, btnSave, btnTrain, chkRecognize,
                btnOgrenciKaydi, chkTestModu, lblEsik, numEsik, lblStatus, YoklamaBolumunuOlustur()
            });
        }

        private GroupBox YoklamaBolumunuOlustur()
        {
            var grp = new GroupBox { Text = "Yoklama (sunucu)", Location = new Point(895, 8), Size = new Size(243, 500) };

            var lblOturum = new Label { Text = "Açık oturum:", Location = new Point(10, 22), AutoSize = true };
            cmbOturum.Location = new Point(10, 42);
            cmbOturum.Width = 222;
            cmbOturum.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbOturum.DropDownWidth = 380; // ders adları kutudan uzun
            cmbOturum.SelectedIndexChanged += (s, e) => SeciliOturumuUygula();

            btnOturumYenile.Text = "Oturumları Yenile";
            btnOturumYenile.Location = new Point(10, 72);
            btnOturumYenile.Size = new Size(222, 30);
            btnOturumYenile.Click += async (s, e) => await OturumlariYenileAsync();

            chkYoklamaGonder.Text = "Tanınanları yoklamaya gönder";
            chkYoklamaGonder.Location = new Point(10, 112);
            chkYoklamaGonder.AutoSize = true;
            chkYoklamaGonder.CheckedChanged += (s, e) =>
            {
                if (chkYoklamaGonder.Checked) chkRecognize.Checked = true; // tanıma kapalıyken gönderecek bir şey olmaz
                SeciliOturumuUygula();
            };

            lblSunucu.Location = new Point(10, 140);
            lblSunucu.Size = new Size(222, 48);

            var lblGonderim = new Label { Text = "Gönderimler (en yeni üstte):", Location = new Point(10, 192), AutoSize = true };
            lstGonderimler.Location = new Point(10, 212);
            lstGonderimler.Size = new Size(222, 278);
            lstGonderimler.HorizontalScrollbar = true;

            grp.Controls.AddRange(new Control[]
            {
                lblOturum, cmbOturum, btnOturumYenile, chkYoklamaGonder, lblSunucu, lblGonderim, lstGonderimler
            });
            return grp;
        }

        /// <summary>Açık oturumları sunucudan alır; önceki seçim hâlâ açıksa korunur.</summary>
        private async Task OturumlariYenileAsync()
        {
            if (_istemci == null) return;
            btnOturumYenile.Enabled = false;
            lblSunucu.Text = "Oturumlar alınıyor...";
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

                SeciliOturumuUygula();
                if (oturumlar.Count == 0)
                    lblSunucu.Text = "Açık oturum yok. Panelden oturum başlatıp 'Oturumları Yenile'ye basın.";
            }
            catch (InvalidOperationException ex)
            {
                lblSunucu.Text = ex.Message;
            }
            finally
            {
                btnOturumYenile.Enabled = true;
            }
        }

        private void SeciliOturumuUygula()
        {
            if (_gonderici == null) return;
            var secili = cmbOturum.SelectedItem as OturumSecenegi;
            _gonderici.OturumSec(chkYoklamaGonder.Checked ? secili?.Oturum.Id : null);

            if (secili == null)
                lblSunucu.Text = cmbOturum.Items.Count == 0 ? lblSunucu.Text : "Bir oturum seçin.";
            else if (!chkYoklamaGonder.Checked)
                lblSunucu.Text = "Göndermek için kutuyu işaretleyin.";
            else
                lblSunucu.Text = secili + "\noturumuna gönderiliyor.";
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

                SetStatus("Hazır. Kayıtlı yüz: " + _recognition.Classifier.FaceCount);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Başlatma hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                btnCamera.Enabled = btnSave.Enabled = btnTrain.Enabled = btnOgrenciKaydi.Enabled = false;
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
            try
            {
                _istemci = new YoklamaIstemcisi(SunucuAyarlari.Yukle(AppDomain.CurrentDomain.BaseDirectory));
                if (_ogrenciServisi is SunuculuOgrenciServisi sunuculu) sunuculu.Istemci = _istemci; // ders seçimi için
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is UriFormatException || ex is IOException)
            {
                lblSunucu.Text = "Sunucu ayarı hatalı: " + ex.Message;
                chkYoklamaGonder.Enabled = btnOturumYenile.Enabled = false;
                return;
            }
            gonderimTimer.Start();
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

                    _lastFace?.Dispose();
                    _lastFace = face;

                    if (_gonderici != null && chkRecognize.Checked)
                    {
                        var simdi = DateTimeOffset.Now;
                        foreach (var t in _recognition.SonTanimalar)
                            _gonderici.Tanindi(t.EnYakinEtiket, t.Mesafe, simdi);
                    }

                    var old = pictureBox.Image;
                    pictureBox.Image = frame.ToBitmap();
                    old?.Dispose();

                    lblStatus.Text = "Bulunan yüz: " + count +
                                     "\nKayıtlı yüz: " + _recognition.Classifier.FaceCount;
                }
            }
            catch (Exception ex)
            {
                StopCamera();
                MessageBox.Show("Görüntü işlenirken hata: " + ex.Message, "Hata",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                MessageBox.Show("Önce kişi adını yaz.");
                return;
            }
            if (_lastFace == null || _lastFace.IsEmpty)
            {
                MessageBox.Show("Kamerada yüz görünmüyor. Kamerayı başlat ve kameraya bak.");
                return;
            }
            try
            {
                _recognition.Classifier.SaveFace(_lastFace, txtName.Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Yüz kaydedilemedi: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            SetStatus("Yüz kaydedildi. Bir kişi için 10-20 farklı poz kaydet, sonra 'Eğit'e bas.");
        }

        private void BtnTrain_Click(object sender, EventArgs e)
        {
            try
            {
                if (_recognition.Classifier.Train())
                {
                    SetStatus("Eğitim tamam. Resim sayısı: " + _recognition.Classifier.FaceCount +
                              "\nKişiler: " + string.Join(", ", _recognition.Classifier.Names));
                    chkRecognize.Checked = true;
                }
                else
                    SetStatus("Eğitilecek yüz resmi yok. Önce yüz kaydet.");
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

            SetStatus("Kayıtlı yüz: " + _recognition.Classifier.FaceCount);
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

        private void SetStatus(string text)
        {
            lblStatus.Text = text;
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Gönderilmemiş işler diskte (GidenKutusu) kalır, bir sonraki açılışta gönderilir
            StopCamera();
            gonderimTimer.Stop();
            _lastFace?.Dispose();
            _recognition?.Dispose();
            _istemci?.Dispose();
        }
    }
}
