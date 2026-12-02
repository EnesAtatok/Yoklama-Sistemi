using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Öğrenci kayıt ekranı: numara, ad soyad ve KVKK rızasını alır, kamera önizlemesini gösterir.
    /// </summary>
    public class OgrenciKayitForm : Form
    {
        /// <summary>Bir öğrenci için yakalanacak yüz karesi sayısı.</summary>
        public const int HedefKareSayisi = 15;

        /// <summary>Kaydedilecek yüz kutusunun en küçük genişliği ve yüksekliği (piksel).</summary>
        public const int MinYuzBoyutu = 120;

        /// <summary>İki kayıt arasında beklenecek en kısa süre (ms).</summary>
        public const int KareAraligiMs = 300;

        /// <summary>Laplacian varyansı bunun altındaysa kare bulanık sayılır.</summary>
        public const double BulaniklikEsigi = 60.0;

        private readonly PictureBox pictureBox = new PictureBox();
        private readonly TextBox txtOgrenciNo = new TextBox();
        private readonly TextBox txtAdSoyad = new TextBox();
        private readonly TextBox txtRiza = new TextBox();
        private readonly CheckBox chkRiza = new CheckBox();
        private readonly Button btnBaslat = new Button();
        private readonly Button btnIptal = new Button();
        private readonly ProgressBar progressBar = new ProgressBar();
        private readonly Label lblDurum = new Label();
        private readonly Timer timer = new Timer();
        private readonly DersSecimPaneli dersPaneli = new DersSecimPaneli();

        private readonly BusinessRecognition _tanima;
        private readonly IOgrenciServisi _servis;
        private VideoCapture _capture;

        // Yakalama durumu
        private readonly List<string> _kaydedilenler = new List<string>(); // bu oturumda yazılan png yolları
        private readonly Stopwatch _sonKayitSayaci = new Stopwatch();
        private bool _yakalaniyor;
        private bool _tamamlandi;
        private string _ogrenciNo;
        private string _adSoyad;

        public OgrenciKayitForm(BusinessRecognition tanima, IOgrenciServisi servis)
        {
            _tanima = tanima ?? throw new ArgumentNullException(nameof(tanima));
            _servis = servis ?? throw new ArgumentNullException(nameof(servis));

            ArayuzuKur();
            Load += OgrenciKayitForm_Load;
            Load += async (s, e) => await dersPaneli.BaslatAsync(_servis, null);
            FormClosing += OgrenciKayitForm_FormClosing;
            timer.Interval = 40;
            timer.Tick += Timer_Tick;
        }

        private void ArayuzuKur()
        {
            Text = "Öğrenci Kaydı";
            ClientSize = new Size(1230, 516);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            pictureBox.Location = new Point(12, 12);
            pictureBox.Size = new Size(640, 480);
            pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            pictureBox.BackColor = Color.Black;

            var lblOgrenciNo = new Label { Text = "Öğrenci No", Location = new Point(670, 12), AutoSize = true };
            txtOgrenciNo.Location = new Point(670, 34);
            txtOgrenciNo.Width = 280;
            txtOgrenciNo.MaxLength = Yoklama.Ortak.OgrenciNoKurali.Uzunluk;
            txtOgrenciNo.TextChanged += Girdi_Degisti;

            var lblAdSoyad = new Label { Text = "Ad Soyad", Location = new Point(670, 64), AutoSize = true };
            txtAdSoyad.Location = new Point(670, 86);
            txtAdSoyad.Width = 280;
            txtAdSoyad.TextChanged += Girdi_Degisti;

            txtRiza.Location = new Point(670, 120);
            txtRiza.Size = new Size(280, 180);
            txtRiza.Multiline = true;
            txtRiza.ReadOnly = true;
            txtRiza.ScrollBars = ScrollBars.Vertical;
            txtRiza.Text = RizaMetni.Metin;

            var lblSurum = new Label
            {
                Text = "Sürüm: " + RizaMetni.Surum,
                Location = new Point(670, 304),
                AutoSize = true
            };

            chkRiza.Text = "Okudum, onaylıyorum";
            chkRiza.Location = new Point(670, 328);
            chkRiza.AutoSize = true;
            chkRiza.CheckedChanged += Girdi_Degisti;

            btnBaslat.Text = "Kaydı Başlat";
            btnBaslat.Location = new Point(670, 358);
            btnBaslat.Size = new Size(280, 34);
            btnBaslat.Enabled = false;
            btnBaslat.Click += BtnBaslat_Click;

            btnIptal.Text = "İptal";
            btnIptal.Location = new Point(670, 400);
            btnIptal.Size = new Size(280, 34);
            btnIptal.Click += BtnIptal_Click;

            progressBar.Location = new Point(670, 444);
            progressBar.Size = new Size(280, 18);
            progressBar.Minimum = 0;
            progressBar.Maximum = HedefKareSayisi;

            lblDurum.Location = new Point(670, 468);
            lblDurum.Size = new Size(280, 40);

            // Öğrencinin gireceği dersler: kayıt tamamlanınca sunucuda bu derslere yazılır
            dersPaneli.Baslik = "Gireceği dersler";
            dersPaneli.Location = new Point(966, 12);
            dersPaneli.Size = new Size(252, 492);

            Controls.AddRange(new Control[]
            {
                pictureBox, lblOgrenciNo, txtOgrenciNo, lblAdSoyad, txtAdSoyad, txtRiza, lblSurum,
                chkRiza, btnBaslat, btnIptal, progressBar, lblDurum, dersPaneli
            });

            Tema.Birincil(btnBaslat);
            Tema.Uygula(this);
        }

        private void OgrenciKayitForm_Load(object sender, EventArgs e)
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                _capture = KameraAc(VideoCapture.API.DShow) ?? KameraAc(VideoCapture.API.Any);
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            Dogrula();
            if (_capture == null)
            {
                MessageBox.Show(this, "Kamera açılamadı. Başka bir uygulama kamerayı kullanıyor olabilir.",
                    "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            timer.Start();
        }

        private static VideoCapture KameraAc(VideoCapture.API api)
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

        private void KamerayiKapat()
        {
            timer.Stop();
            _capture?.Dispose();
            _capture = null;
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_capture == null) return;

            bool hedefeUlasildi = false;
            try
            {
                using (var frame = _capture.QueryFrame())
                {
                    if (frame == null || frame.IsEmpty) return;

                    var yuzler = _tanima.DetectFaces(frame);

                    // Yüz, çerçeve çizilmeden ÖNCE temiz kareden kesilip kaydedilir; bu sıra değişmemeli.
                    if (_yakalaniyor)
                        hedefeUlasildi = KareyiIsle(frame, yuzler);

                    CerceveCiz(frame, yuzler);

                    var old = pictureBox.Image;
                    pictureBox.Image = frame.ToBitmap();
                    old?.Dispose();
                }
            }
            catch (Exception ex)
            {
                bool yarimKaldi = _yakalaniyor;
                KamerayiKapat();
                if (yarimKaldi) YarimKaydiGeriAl();
                YakalamaModu(false); // alanları açar, ilerlemeyi sıfırlar, Dogrula çağırır

                MessageBox.Show(this,
                    "Görüntü işlenirken hata: " + ex.Message +
                    (yarimKaldi ? "\r\nYarım kalan kayıt silindi." : ""),
                    "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (hedefeUlasildi) KaydiTamamla();
        }

        /// <summary>
        /// Yakalama modunda tek bir kareyi değerlendirir; uygunsa yüzü kaydeder ve durum yazısını günceller.
        /// Çerçeve çizilmeden önce çağrılmalıdır.
        /// </summary>
        /// <returns>Hedef kare sayısına ulaşıldıysa true.</returns>
        private bool KareyiIsle(Mat frame, Rectangle[] yuzler)
        {
            string uyari = null;

            if (yuzler.Length != 1)
                uyari = "Kadrajda tek kişi olmalı";
            else if (yuzler[0].Width < MinYuzBoyutu || yuzler[0].Height < MinYuzBoyutu)
                uyari = "Biraz yaklaşın";
            else if (!_sonKayitSayaci.IsRunning || _sonKayitSayaci.ElapsedMilliseconds >= KareAraligiMs)
            {
                using (var yuz = new Mat(frame, yuzler[0])) // henüz çizim yapılmamış karenin bölgesi
                {
                    if (Bulanik(yuz))
                    {
                        uyari = "Görüntü bulanık, sabit durun";
                    }
                    else
                    {
                        _kaydedilenler.Add(_tanima.Classifier.SaveFace(yuz, _ogrenciNo));
                        _sonKayitSayaci.Restart();
                        progressBar.Value = _kaydedilenler.Count;
                    }
                }
            }
            // Aralık dolmadıysa sadece beklenir, uyarı yazılmaz.

            int kaydedilen = _kaydedilenler.Count;
            lblDurum.Text = (uyari ?? Yonlendirme(kaydedilen)) + "  (" + kaydedilen + "/" + HedefKareSayisi + ")";
            return kaydedilen >= HedefKareSayisi;
        }

        /// <summary>Yüzün gri halindeki Laplacian varyansı eşiğin altındaysa true döner.</summary>
        private static bool Bulanik(Mat yuzBgr)
        {
            using (var gri = new Mat())
            using (var laplacian = new Mat())
            {
                CvInvoke.CvtColor(yuzBgr, gri, ColorConversion.Bgr2Gray);
                CvInvoke.Laplacian(gri, laplacian, DepthType.Cv64F);

                var ortalama = new MCvScalar();
                var stdSapma = new MCvScalar();
                CvInvoke.MeanStdDev(laplacian, ref ortalama, ref stdSapma);

                return stdSapma.V0 * stdSapma.V0 < BulaniklikEsigi;
            }
        }

        private static string Yonlendirme(int kaydedilen)
        {
            if (kaydedilen <= 4) return "Kameraya düz bakın";
            if (kaydedilen <= 7) return "Başınızı hafifçe sağa çevirin";
            if (kaydedilen <= 10) return "Başınızı hafifçe sola çevirin";
            return "Başınızı hafifçe yukarı/aşağı eğin";
        }

        /// <summary>
        /// Önce modeli eğitir, sonra öğrenciyi kaydeder. Herhangi bir adım başarısız olursa yakalanan
        /// yüzleri siler, modeli kayıt öncesi haline döndürür ve formu başa alır; json'a hiçbir şey yazılmaz.
        /// </summary>
        private void KaydiTamamla()
        {
            _yakalaniyor = false; // önizleme sürer, yeni kare kaydedilmez
            lblDurum.Text = "Kaydediliyor...";
            Cursor = Cursors.WaitCursor;
            try
            {
                // Kaydet en son: ondan önceki her hata json'a dokunmadan geri alınabilir
                if (!_tanima.Classifier.Train())
                    throw new InvalidOperationException("Model eğitilemedi: kaydedilen yüz resimleri okunamadı.");

                _servis.Kaydet(new OgrenciKayitIstegi
                {
                    OgrenciNo = _ogrenciNo,
                    AdSoyad = _adSoyad,
                    RizaVerildi = true,
                    RizaTarihi = DateTime.Now,
                    RizaSurumu = RizaMetni.Surum
                });
            }
            catch (Exception ex)
            {
                YarimKaydiGeriAl();

                // Train başta modeli sıfırladığı için, hata Train'de olsa da model kayıt öncesi haline döndürülmeli
                string ek = "";
                try
                {
                    _tanima.Classifier.Train();
                }
                catch (Exception)
                {
                    ek = "\r\nTanıma modeli yeniden eğitilemedi, ana ekrandan 'Modeli Yeniden Eğit'e basın";
                }

                Cursor = Cursors.Default;
                YakalamaModu(false);
                MessageBox.Show(this, "Kayıt tamamlanamadı: " + ex.Message + ek, "Hata",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Cursor = Cursors.Default;

            _tamamlandi = true;
            // Kayıttan sonra kuyruğa girer: sunucuda önce öğrenci oluşur, sonra derslere yazılır
            var dersler = dersPaneli.YeniSecilenler;
            if (dersler.Count > 0 && _servis is SunuculuOgrenciServisi sunuculu)
                sunuculu.DerslereEkle(_ogrenciNo, dersler);

            MessageBox.Show(this,
                "Kayıt tamamlandı: " + _adSoyad + " (" + _ogrenciNo + "), " + _kaydedilenler.Count + " yüz" +
                (dersler.Count > 0
                    ? "\nDersler: " + string.Join(", ", dersler.Select(d => d.Kod))
                    : "\nDers seçilmedi; öğrenci listesinden ya da öğretmen panelinden derse eklenebilir."),
                "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>Bu oturumda kaydedilen yüz resimlerini siler. Silinemeyen dosya diğerlerini engellemez.</summary>
        private void YarimKaydiGeriAl()
        {
            foreach (var yol in _kaydedilenler)
            {
                try
                {
                    if (File.Exists(yol)) File.Delete(yol);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            _kaydedilenler.Clear();
        }

        /// <summary>Yakalama moduna girer ya da yakalama öncesi duruma döner.</summary>
        private void YakalamaModu(bool acik)
        {
            _yakalaniyor = acik;
            txtOgrenciNo.Enabled = txtAdSoyad.Enabled = chkRiza.Enabled = !acik;
            progressBar.Value = 0;

            if (acik)
            {
                btnBaslat.Enabled = false;
                lblDurum.Text = Yonlendirme(0) + "  (0/" + HedefKareSayisi + ")";
            }
            else
            {
                Dogrula();
            }
        }

        /// <summary>Tek yüzü yeşil, birden fazla yüzün hepsini sarı çerçeveyle çizer.</summary>
        private static void CerceveCiz(Mat frame, Rectangle[] yuzler)
        {
            var renk = yuzler.Length == 1 ? new MCvScalar(0, 200, 0) : new MCvScalar(0, 255, 255); // BGR
            foreach (var yuz in yuzler)
                CvInvoke.Rectangle(frame, yuz, renk, 2);
        }

        private void Girdi_Degisti(object sender, EventArgs e)
        {
            Dogrula();
        }

        /// <summary>Girdileri denetler; "Kaydı Başlat" butonunu ve durum etiketini günceller.</summary>
        private void Dogrula()
        {
            if (_yakalaniyor) return; // yakalama sırasında buton pasif kalır, durum yazısı yakalamaya aittir

            string eksik = IlkEksik();
            btnBaslat.Enabled = eksik == null;
            lblDurum.Text = eksik ?? "Hazır. Kaydı başlatabilirsiniz.";
        }

        /// <summary>İlk eksik koşulun mesajını döndürür; eksik yoksa null döner.</summary>
        private string IlkEksik()
        {
            if (_capture == null) return "Kamera açık değil, kayıt yapılamaz";
            if (!OgrenciNoGecerli(txtOgrenciNo.Text.Trim())) return Yoklama.Ortak.OgrenciNoKurali.Aciklama;
            if (txtAdSoyad.Text.Trim().Length < 3) return "Ad soyad girin";
            if (!chkRiza.Checked) return "Rıza metnini onaylayın";
            return null;
        }

        /// <summary>
        /// Numara kuralı API ile aynı yerden gelir (Yoklama.Ortak.OgrenciNoKurali): uzunluk değişirse
        /// yalnızca orası değişir, kamera ve sunucu birbirinden farklı kural uygulamaz.
        /// </summary>
        private static bool OgrenciNoGecerli(string no)
        {
            return Yoklama.Ortak.OgrenciNoKurali.GecerliMi(no);
        }

        private void BtnBaslat_Click(object sender, EventArgs e)
        {
            try
            {
                if (_servis.Var(txtOgrenciNo.Text.Trim()))
                {
                    MessageBox.Show(this, "Bu öğrenci numarası zaten kayıtlı", "Uyarı",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            catch (Exception ex) // bozuk (InvalidOperationException) veya okunamayan kayıt dosyası
            {
                MessageBox.Show(this, ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _ogrenciNo = txtOgrenciNo.Text.Trim(); // dosya adı kimliği: isim değil öğrenci no
            _adSoyad = txtAdSoyad.Text.Trim();
            _kaydedilenler.Clear();
            _sonKayitSayaci.Reset(); // ilk uygun kare beklemeden kaydedilsin
            YakalamaModu(true);
        }

        private void BtnIptal_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private void OgrenciKayitForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            KamerayiKapat();
            timer.Dispose();

            // İptal ve X ile kapatma buradan geçer; tamamlanmamış kaydın yüzleri silinir
            if (!_tamamlandi) YarimKaydiGeriAl();

            var old = pictureBox.Image;
            pictureBox.Image = null;
            old?.Dispose();
        }
    }
}
