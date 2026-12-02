using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsFormsApp56;
using Yoklama.Ortak;

namespace Yoklama.Ogretmen
{
    /// <summary>Derslerim: her ders bir kart; oturum başlatma, açık oturuma geçme ve Excel raporu.</summary>
    public class DerslerForm : Form
    {
        private readonly OgretmenIstemcisi _istemci;
        private readonly FlowLayoutPanel pnlDersler = new FlowLayoutPanel();
        private readonly Button btnYenile = new Button();
        private readonly Button btnCikis = new Button();
        private readonly Rozet rozetSunucu = new Rozet();
        private readonly Label lblDurum = new Label();
        private bool _yukleniyor;

        public DerslerForm(OgretmenIstemcisi istemci)
        {
            _istemci = istemci;
            ArayuzuKur();
            Shown += async (s, e) => await YukleAsync();
        }

        private void ArayuzuKur()
        {
            Text = "Yoklama Sistemi - Öğretmen";
            Font = Tema.YaziNormal;
            ClientSize = new Size(1000, 660);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            var baslik = Tema.BaslikCubugu("Yoklama Sistemi",
                "Öğretmen · " + _istemci.Ogretmen.AdSoyad + " (" + _istemci.Ogretmen.Eposta + ")");
            btnCikis.Text = "Çıkış Yap";
            btnCikis.Size = new Size(100, 32);
            btnCikis.Click += (s, e) => { DialogResult = DialogResult.Retry; };
            btnYenile.Text = "Yenile";
            btnYenile.Size = new Size(80, 32);
            btnYenile.Click += async (s, e) => await YukleAsync();
            baslik.Controls.Add(SagGrup(ClientSize.Width, btnCikis, btnYenile, rozetSunucu));

            var lblBaslik = new Label
            {
                Text = "Derslerim",
                Font = new Font("Segoe UI Semibold", 16F),
                Location = new Point(22, 66),
                AutoSize = true
            };
            var lblAlt = new Label
            {
                Text = "Ders başında oturumu başlatın; kamera tanıdıkça öğrenciler canlı ekranda görünür.",
                ForeColor = Tema.SolukMetin,
                Location = new Point(24, 100),
                AutoSize = true
            };

            pnlDersler.Location = new Point(14, 128);
            pnlDersler.Size = new Size(978, 488);
            pnlDersler.AutoScroll = true;
            pnlDersler.BackColor = Tema.ArkaPlan;

            Controls.AddRange(new Control[] { lblBaslik, lblAlt, pnlDersler, DurumCubugu(lblDurum), baslik });
            Tema.Uygula(this);
            Tema.RozetAyarla(rozetSunucu, "Bağlanıyor", Tema.RozetGri);
        }

        /// <summary>Başlık çubuğunun sağına dizilen kontroller (verilen sırayla sağdan sola).</summary>
        internal static FlowLayoutPanel SagGrup(int formGenisligi, params Control[] kontroller)
        {
            var sag = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Size = new Size(640, 52),
                Location = new Point(formGenisligi - 16 - 640, 0),
                Padding = new Padding(0, 9, 0, 0),
                BackColor = Tema.Kart
            };
            foreach (var k in kontroller)
            {
                k.Margin = k is Rozet ? new Padding(14, 4, 0, 0) : new Padding(8, 1, 0, 0);
                sag.Controls.Add(k);
            }
            return sag;
        }

        /// <summary>Alttaki ince durum çubuğu.</summary>
        internal static Panel DurumCubugu(Label lbl)
        {
            var cubuk = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Tema.Kart };
            cubuk.Paint += (s, e) =>
            {
                using (var k = new Pen(Tema.KartKenar))
                    e.Graphics.DrawLine(k, 0, 0, cubuk.Width, 0);
            };
            lbl.Dock = DockStyle.Fill;
            lbl.Padding = new Padding(14, 0, 0, 0);
            lbl.TextAlign = ContentAlignment.MiddleLeft;
            lbl.Font = Tema.YaziKucuk;
            lbl.ForeColor = Tema.SolukMetin;
            lbl.AutoEllipsis = true;
            cubuk.Controls.Add(lbl);
            return cubuk;
        }

        private async Task YukleAsync()
        {
            if (_yukleniyor) return;
            _yukleniyor = true;
            btnYenile.Enabled = false;
            lblDurum.Text = "Dersler alınıyor...";
            try
            {
                var dersler = await _istemci.DersleriGetirAsync();
                var oturumlar = await _istemci.OturumlariGetirAsync();
                var sayilar = await Task.WhenAll(dersler.Select(async d =>
                {
                    try { return (await _istemci.DersOgrencileriniGetirAsync(d.Id)).Count; }
                    catch (InvalidOperationException) { return -1; }
                }));

                pnlDersler.SuspendLayout();
                foreach (Control c in pnlDersler.Controls.Cast<Control>().ToList()) c.Dispose();
                pnlDersler.Controls.Clear();
                for (int i = 0; i < dersler.Count; i++)
                {
                    var acik = oturumlar.FirstOrDefault(o => o.DersId == dersler[i].Id && o.Durum == OturumDurumu.Acik);
                    pnlDersler.Controls.Add(DersKarti(dersler[i], acik, sayilar[i]));
                }
                pnlDersler.ResumeLayout();

                Tema.RozetAyarla(rozetSunucu, "Sunucu bağlı", Tema.RozetYesil);
                lblDurum.Text = dersler.Count == 0
                    ? "Size atanmış ders yok."
                    : dersler.Count + " ders · son güncelleme " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch (OturumSuresiDolduException ex)
            {
                OturumBitti(ex);
            }
            catch (InvalidOperationException ex)
            {
                Tema.RozetAyarla(rozetSunucu, "Sunucuya ulaşılamıyor", Tema.RozetKirmizi);
                lblDurum.Text = ex.Message;
            }
            finally
            {
                _yukleniyor = false;
                btnYenile.Enabled = true;
            }
        }

        private Kart DersKarti(DersBilgisi ders, OturumDto acik, int ogrenciSayisi)
        {
            var kart = new Kart { Size = new Size(306, 186), Margin = new Padding(8) };

            var rozetKod = new Rozet { Location = new Point(14, 14) };
            rozetKod.Ayarla(ders.Kod, Tema.RozetMavi[0], Tema.RozetMavi[1], null);

            var rozetDurum = new Rozet { Top = 14 };
            if (acik != null)
                Tema.RozetAyarla(rozetDurum, "Oturum açık · " + Zaman.Yerel(acik.Baslangic).ToString("HH:mm"), Tema.RozetYesil);
            else
                Tema.RozetAyarla(rozetDurum, "Oturum yok", Tema.RozetGri);
            rozetDurum.Left = kart.Width - 14 - rozetDurum.Width;

            var lblAd = new Label
            {
                Text = ders.Ad,
                Font = Tema.YaziBaslik,
                Location = new Point(14, 50),
                Size = new Size(278, 48),
                AutoEllipsis = true
            };
            var lblSayi = new Label
            {
                Text = ogrenciSayisi < 0 ? "Öğrenci sayısı alınamadı" : ogrenciSayisi + " kayıtlı öğrenci",
                ForeColor = Tema.SolukMetin,
                Location = new Point(14, 100),
                AutoSize = true
            };

            var btnAna = new Button
            {
                Text = acik != null ? "Canlı Ekrana Git" : "Oturumu Başlat",
                Location = new Point(14, 132),
                Size = new Size(190, 38),
                Font = Tema.YaziKalin
            };
            btnAna.Click += async (s, e) => await OturumaGitAsync(ders, acik, btnAna);

            var btnRapor = new Button { Text = "Rapor", Location = new Point(212, 132), Size = new Size(80, 38) };
            btnRapor.Click += async (s, e) => await RaporIndirAsync(ders, btnRapor);

            kart.Controls.AddRange(new Control[] { rozetKod, rozetDurum, lblAd, lblSayi, btnAna, btnRapor });
            Tema.Birincil(btnAna);
            Tema.Ikincil(btnRapor);
            return kart;
        }

        private async Task OturumaGitAsync(DersBilgisi ders, OturumDto acik, Button btn)
        {
            int oturumId;
            if (acik != null)
            {
                oturumId = acik.Id;
            }
            else
            {
                btn.Enabled = false;
                try
                {
                    oturumId = (await _istemci.OturumBaslatAsync(ders.Id)).Id;
                }
                catch (OturumSuresiDolduException ex)
                {
                    OturumBitti(ex);
                    return;
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(this, ex.Message, "Oturum başlatılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    btn.Enabled = true;
                    await YukleAsync(); // başka yerden açılmış olabilir
                    return;
                }
            }

            using (var form = new OturumForm(_istemci, oturumId))
            {
                form.ShowDialog(this);
                if (form.DialogResult == DialogResult.Retry)
                {
                    DialogResult = DialogResult.Retry; // token süresi doldu: girişe dön
                    return;
                }
            }
            await YukleAsync();
        }

        private async Task RaporIndirAsync(DersBilgisi ders, Button btn)
        {
            btn.Enabled = false;
            try
            {
                var (icerik, dosyaAdi) = await _istemci.RaporExcelGetirAsync(ders.Id);
                using (var kaydet = new SaveFileDialog
                {
                    FileName = dosyaAdi,
                    Filter = "Excel dosyası (*.xlsx)|*.xlsx",
                    Title = ders.Kod + " yoklama raporu"
                })
                {
                    if (kaydet.ShowDialog(this) != DialogResult.OK) return;
                    File.WriteAllBytes(kaydet.FileName, icerik);
                    lblDurum.Text = "Rapor kaydedildi: " + kaydet.FileName;
                    if (MessageBox.Show(this, "Rapor kaydedildi. Şimdi açılsın mı?", "Rapor",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                        Process.Start(new ProcessStartInfo(kaydet.FileName) { UseShellExecute = true });
                }
            }
            catch (OturumSuresiDolduException ex)
            {
                OturumBitti(ex);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(this, ex.Message, "Rapor alınamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                btn.Enabled = true;
            }
        }

        private void OturumBitti(OturumSuresiDolduException ex)
        {
            MessageBox.Show(this, ex.Message, "Yeniden giriş", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.Retry;
        }
    }
}
