using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsFormsApp56
{
    /// <summary>Kayıtlı bir öğrenciyi derslere eklemek için küçük pencere (öğrenci listesindeki "Derslere Ekle").</summary>
    public class DersSecimForm : Form
    {
        private readonly DersSecimPaneli panel = new DersSecimPaneli();
        private readonly IOgrenciServisi _servis;
        private readonly OgrenciKayitIstegi _ogrenci;

        public DersSecimForm(IOgrenciServisi servis, OgrenciKayitIstegi ogrenci)
        {
            _servis = servis ?? throw new ArgumentNullException(nameof(servis));
            _ogrenci = ogrenci ?? throw new ArgumentNullException(nameof(ogrenci));

            Text = "Derslere Ekle";
            ClientSize = new Size(380, 400);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            panel.Baslik = ogrenci.AdSoyad + " (" + ogrenci.OgrenciNo + ")";
            panel.Location = new Point(12, 12);
            panel.Size = new Size(356, 334);

            var btnTamam = new Button { Text = "Ekle", Location = new Point(176, 356), Size = new Size(92, 32) };
            btnTamam.Click += BtnTamam_Click;
            var btnIptal = new Button
            {
                Text = "İptal", Location = new Point(276, 356), Size = new Size(92, 32), DialogResult = DialogResult.Cancel
            };
            AcceptButton = btnTamam;
            CancelButton = btnIptal;

            Controls.AddRange(new Control[] { panel, btnTamam, btnIptal });
            Tema.Birincil(btnTamam);
            Tema.Uygula(this);
            Load += async (s, e) => await panel.BaslatAsync(_servis, _ogrenci.OgrenciNo);
        }

        private void BtnTamam_Click(object sender, EventArgs e)
        {
            var secilenler = panel.YeniSecilenler;
            if (secilenler.Count > 0 && _servis is SunuculuOgrenciServisi sunuculu)
                sunuculu.DerslereEkle(_ogrenci.OgrenciNo, secilenler);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
