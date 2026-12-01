using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Emgu.CV;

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
        }

        private void BuildUi()
        {
            Text = "Yüz Tanıma";
            ClientSize = new Size(900, 520);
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
                btnOgrenciKaydi, chkTestModu, lblEsik, numEsik, lblStatus
            });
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

                _ogrenciServisi = new YerelOgrenciServisi(
                    Path.Combine(_recognition.Classifier.FacesFolder, "ogrenciler.json"));
                AdlariYukle();
                // Ad, her karede dosyadan değil bellekteki listeden okunur
                _recognition.AdCozucu = no => _adlar.TryGetValue(no, out var ad) ? ad : null;

                SetStatus("Hazır. Kayıtlı yüz: " + _recognition.Classifier.FaceCount);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Başlatma hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                btnCamera.Enabled = btnSave.Enabled = btnTrain.Enabled = btnOgrenciKaydi.Enabled = false;
                chkTestModu.Enabled = numEsik.Enabled = false;
            }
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
            StopCamera();
            _lastFace?.Dispose();
            _recognition?.Dispose();
        }
    }
}
