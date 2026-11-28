using System;
using System.Drawing;
using System.Windows.Forms;
using Emgu.CV;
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

        private readonly BusinessRecognition _tanima;
        private readonly IOgrenciServisi _servis;
        private VideoCapture _capture;

        public OgrenciKayitForm(BusinessRecognition tanima, IOgrenciServisi servis)
        {
            _tanima = tanima ?? throw new ArgumentNullException(nameof(tanima));
            _servis = servis ?? throw new ArgumentNullException(nameof(servis));

            ArayuzuKur();
            Load += OgrenciKayitForm_Load;
            FormClosing += OgrenciKayitForm_FormClosing;
            timer.Interval = 40;
            timer.Tick += Timer_Tick;
        }

        private void ArayuzuKur()
        {
            Text = "Öğrenci Kaydı";
            ClientSize = new Size(964, 516);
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

            Controls.AddRange(new Control[]
            {
                pictureBox, lblOgrenciNo, txtOgrenciNo, lblAdSoyad, txtAdSoyad, txtRiza, lblSurum,
                chkRiza, btnBaslat, btnIptal, progressBar, lblDurum
            });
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
            try
            {
                using (var frame = _capture.QueryFrame())
                {
                    if (frame == null || frame.IsEmpty) return;

                    CerceveCiz(frame, _tanima.DetectFaces(frame));

                    var old = pictureBox.Image;
                    pictureBox.Image = frame.ToBitmap();
                    old?.Dispose();
                }
            }
            catch (Exception ex)
            {
                KamerayiKapat();
                Dogrula();
                MessageBox.Show(this, "Görüntü işlenirken hata: " + ex.Message, "Hata",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            string eksik = IlkEksik();
            btnBaslat.Enabled = eksik == null;
            lblDurum.Text = eksik ?? "Hazır. Kaydı başlatabilirsiniz.";
        }

        /// <summary>İlk eksik koşulun mesajını döndürür; eksik yoksa null döner.</summary>
        private string IlkEksik()
        {
            if (_capture == null) return "Kamera açık değil, kayıt yapılamaz";
            if (!OgrenciNoGecerli(txtOgrenciNo.Text.Trim())) return "Öğrenci no 5-12 haneli rakam olmalı";
            if (txtAdSoyad.Text.Trim().Length < 3) return "Ad soyad girin";
            if (!chkRiza.Checked) return "Rıza metnini onaylayın";
            return null;
        }

        private static bool OgrenciNoGecerli(string no)
        {
            if (no.Length < 5 || no.Length > 12) return false;
            foreach (char c in no)
                if (c < '0' || c > '9') return false; // char.IsDigit başka alfabelerin rakamlarını da kabul eder
            return true;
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

            lblDurum.Text = "Yüz yakalama bir sonraki adımda eklenecek";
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

            var old = pictureBox.Image;
            pictureBox.Image = null;
            old?.Dispose();
        }
    }
}
