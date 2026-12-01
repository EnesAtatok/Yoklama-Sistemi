using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Kamera bilgisayarındaki öğrenci listesi: yeni öğrenci kaydı ve öğrenci silme (KVKK) buradan yapılır.
    /// Form1'deki "Öğrenciler" butonu bu ekranı açar.
    /// </summary>
    public class OgrenciListesiForm : Form
    {
        private readonly ListView liste = new ListView();
        private readonly Button btnYeni = new Button();
        private readonly Button btnSil = new Button();
        private readonly Button btnKapat = new Button();
        private readonly Label lblDurum = new Label();

        private readonly BusinessRecognition _tanima;
        private readonly IOgrenciServisi _servis;
        private readonly OgrenciSilici _silici;

        public OgrenciListesiForm(BusinessRecognition tanima, IOgrenciServisi servis)
        {
            _tanima = tanima ?? throw new ArgumentNullException(nameof(tanima));
            _servis = servis ?? throw new ArgumentNullException(nameof(servis));
            _silici = new OgrenciSilici(tanima, servis);

            ArayuzuKur();
            Load += (s, e) => ListeyiYenile();
        }

        private void ArayuzuKur()
        {
            Text = "Öğrenciler";
            ClientSize = new Size(700, 420);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            liste.Location = new Point(12, 12);
            liste.Size = new Size(500, 396);
            liste.View = View.Details;
            liste.FullRowSelect = true;
            liste.MultiSelect = false;
            liste.HideSelection = false;
            liste.GridLines = true;
            liste.Columns.Add("Öğrenci No", 100);
            liste.Columns.Add("Ad Soyad", 180);
            liste.Columns.Add("Rıza Tarihi", 120);
            liste.Columns.Add("Yüz", 70, HorizontalAlignment.Right);
            liste.SelectedIndexChanged += (s, e) => ButonlariGuncelle();

            btnYeni.Text = "Yeni Öğrenci Kaydı";
            btnYeni.Location = new Point(524, 12);
            btnYeni.Size = new Size(164, 34);
            btnYeni.Click += BtnYeni_Click;

            btnSil.Text = "Seçili Öğrenciyi Sil";
            btnSil.Location = new Point(524, 56);
            btnSil.Size = new Size(164, 34);
            btnSil.Enabled = false;
            btnSil.Click += BtnSil_Click;

            btnKapat.Text = "Kapat";
            btnKapat.Location = new Point(524, 374);
            btnKapat.Size = new Size(164, 34);
            btnKapat.DialogResult = DialogResult.Cancel;
            CancelButton = btnKapat;

            lblDurum.Location = new Point(524, 104);
            lblDurum.Size = new Size(164, 260);

            Controls.AddRange(new Control[] { liste, btnYeni, btnSil, btnKapat, lblDurum });
        }

        /// <summary>Kayıt dosyasını yeniden okur ve listeyi doldurur.</summary>
        private void ListeyiYenile()
        {
            liste.BeginUpdate();
            try
            {
                liste.Items.Clear();
                var ogrenciler = _servis.Listele().OrderBy(o => o.OgrenciNo, StringComparer.Ordinal).ToList();
                foreach (var o in ogrenciler)
                {
                    var satir = new ListViewItem(o.OgrenciNo);
                    satir.SubItems.Add(o.AdSoyad);
                    satir.SubItems.Add(o.RizaVerildi ? o.RizaTarihi.ToString("dd.MM.yyyy HH:mm") : "Yok");
                    satir.SubItems.Add(_silici.YuzDosyalari(o.OgrenciNo).Count.ToString());
                    satir.Tag = o;
                    liste.Items.Add(satir);
                }
                lblDurum.Text = "Kayıtlı öğrenci: " + ogrenciler.Count +
                                "\nToplam yüz görüntüsü: " + _tanima.Classifier.FaceCount;
            }
            catch (InvalidOperationException ex) // kayıt dosyası bozuk
            {
                lblDurum.Text = ex.Message;
                btnYeni.Enabled = false;
            }
            finally
            {
                liste.EndUpdate();
            }
            ButonlariGuncelle();
        }

        private void ButonlariGuncelle()
        {
            btnSil.Enabled = liste.SelectedItems.Count == 1;
        }

        private void BtnYeni_Click(object sender, EventArgs e)
        {
            using (var form = new OgrenciKayitForm(_tanima, _servis))
                form.ShowDialog(this);
            ListeyiYenile();
        }

        private void BtnSil_Click(object sender, EventArgs e)
        {
            if (liste.SelectedItems.Count != 1) return;
            var ogrenci = (OgrenciKayitIstegi)liste.SelectedItems[0].Tag;
            int yuzSayisi = _silici.YuzDosyalari(ogrenci.OgrenciNo).Count;

            var onay = MessageBox.Show(this,
                ogrenci.AdSoyad + " (" + ogrenci.OgrenciNo + ") silinecek:\n\n" +
                "• " + yuzSayisi + " yüz görüntüsü\n" +
                "• öğrenci kaydı ve rıza bilgisi\n\n" +
                "Öğrenci artık kamerada tanınmayacak. Bu işlem geri alınamaz.\nDevam edilsin mi?",
                "Öğrenciyi Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (onay != DialogResult.Yes) return;

            Cursor = Cursors.WaitCursor;
            try
            {
                var sonuc = _silici.Sil(ogrenci.OgrenciNo);
                Cursor = Cursors.Default;

                string mesaj = ogrenci.AdSoyad + " (" + ogrenci.OgrenciNo + ") silindi.\n" +
                               sonuc.SilinenYuzSayisi + " yüz görüntüsü silindi.";
                if (sonuc.ModelEgitimHatasi)
                    mesaj += "\n\nTanıma modeli yeniden eğitilemedi. Ana ekrandan 'Eğit'e basın.";
                MessageBox.Show(this, mesaj, "Silindi", MessageBoxButtons.OK,
                    sonuc.ModelEgitimHatasi ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            }
            catch (Exception ex) // dosya silinemedi ya da kayıt dosyası bozuk
            {
                Cursor = Cursors.Default;
                MessageBox.Show(this, "Silme tamamlanamadı: " + ex.Message, "Hata",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            ListeyiYenile();
        }
    }
}
