using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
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
        private readonly Button btnDersler = new Button();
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
            ClientSize = new Size(860, 472); // üstte 52 px başlık çubuğu
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            liste.Location = new Point(12, 64);
            liste.Size = new Size(660, 396);
            liste.View = View.Details;
            liste.FullRowSelect = true;
            liste.MultiSelect = false;
            liste.HideSelection = false;
            liste.GridLines = false;
            liste.Columns.Add("Öğrenci No", 100);
            liste.Columns.Add("Ad Soyad", 180);
            liste.Columns.Add("Rıza Tarihi", 120);
            liste.Columns.Add("Yüz", 50, HorizontalAlignment.Right);
            liste.Columns.Add("Dersler", 180);
            liste.SelectedIndexChanged += (s, e) => ButonlariGuncelle();

            btnYeni.Text = "Yeni Öğrenci Kaydı";
            btnYeni.Location = new Point(684, 64);
            btnYeni.Size = new Size(164, 38);
            btnYeni.Click += BtnYeni_Click;

            btnDersler.Text = "Derslere Ekle...";
            btnDersler.Location = new Point(684, 112);
            btnDersler.Size = new Size(164, 34);
            btnDersler.Enabled = false;
            btnDersler.Click += BtnDersler_Click;

            btnSil.Text = "Seçili Öğrenciyi Sil";
            btnSil.Location = new Point(684, 156);
            btnSil.Size = new Size(164, 34);
            btnSil.Enabled = false;
            btnSil.Click += BtnSil_Click;

            btnKapat.Text = "Kapat";
            btnKapat.Location = new Point(684, 426);
            btnKapat.Size = new Size(164, 34);
            btnKapat.DialogResult = DialogResult.Cancel;
            CancelButton = btnKapat;

            lblDurum.Location = new Point(684, 204);
            lblDurum.Size = new Size(164, 212);

            Controls.AddRange(new Control[]
            {
                liste, btnYeni, btnDersler, btnSil, btnKapat, lblDurum,
                Tema.BaslikCubugu("Öğrenciler", "Kayıt, derslere ekleme ve silme (KVKK). Silme geri alınamaz.")
            });

            Tema.Birincil(btnYeni);
            Tema.Tehlike(btnSil);
            Tema.Uygula(this);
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
                    satir.SubItems.Add("");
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
            _ = DersSutunuDoldurAsync();
        }

        /// <summary>
        /// Dersler sütununu sunucudan doldurur. Kuyrukta bekleyen (henüz gönderilmemiş) ders kayıtları
        /// "*" ile gösterilir. Sunucuya ulaşılamazsa sütun boş kalır, liste yine çalışır.
        /// </summary>
        private async Task DersSutunuDoldurAsync()
        {
            var sunuculu = _servis as SunuculuOgrenciServisi;
            if (sunuculu?.Istemci == null) return;
            try
            {
                var dersler = await sunuculu.Istemci.DersleriGetirAsync();
                var kayitlar = await Task.WhenAll(dersler.Select(async d =>
                    (ders: d, ogrenciler: await sunuculu.Istemci.DersOgrencileriniGetirAsync(d.Id))));
                if (IsDisposed) return;

                var kodlar = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var (ders, ogrenciler) in kayitlar.OrderBy(k => k.ders.Kod, StringComparer.Ordinal))
                    foreach (var o in ogrenciler)
                    {
                        if (!kodlar.TryGetValue(o.OgrenciNo, out var l)) kodlar[o.OgrenciNo] = l = new List<string>();
                        l.Add(ders.Kod);
                    }

                foreach (ListViewItem satir in liste.Items)
                {
                    var no = ((OgrenciKayitIstegi)satir.Tag).OgrenciNo;
                    var metin = kodlar.TryGetValue(no, out var l) ? new List<string>(l) : new List<string>();
                    foreach (var id in sunuculu.BekleyenDersler(no))
                    {
                        var d = dersler.FirstOrDefault(x => x.Id == id);
                        if (d != null && !metin.Contains(d.Kod)) metin.Add(d.Kod + "*");
                    }
                    satir.SubItems[4].Text = metin.Count > 0 ? string.Join(", ", metin) : "—";
                }
            }
            catch (InvalidOperationException ex)
            {
                if (!IsDisposed) lblDurum.Text += "\n\nDersler alınamadı: " + ex.Message;
            }
        }

        private void ButonlariGuncelle()
        {
            btnSil.Enabled = liste.SelectedItems.Count == 1;
            btnDersler.Enabled = liste.SelectedItems.Count == 1 && _servis is SunuculuOgrenciServisi s && s.Istemci != null;
        }

        private void BtnDersler_Click(object sender, EventArgs e)
        {
            if (liste.SelectedItems.Count != 1) return;
            var ogrenci = (OgrenciKayitIstegi)liste.SelectedItems[0].Tag;
            using (var form = new DersSecimForm(_servis, ogrenci))
                if (form.ShowDialog(this) == DialogResult.OK) ListeyiYenile();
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
                "• öğrenci kaydı ve rıza bilgisi\n" +
                (_servis is SunuculuOgrenciServisi
                    ? "• sunucudaki kaydı, ders kayıtları ve bütün yoklama geçmişi\n  (sunucuya ulaşılamazsa ulaşılınca silinir)\n\n"
                    : "\n") +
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
                    mesaj += "\n\nTanıma modeli yeniden eğitilemedi. Ana ekrandan 'Modeli Yeniden Eğit'e basın.";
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
