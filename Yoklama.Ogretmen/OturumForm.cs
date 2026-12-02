using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsFormsApp56;
using Yoklama.Ortak;

namespace Yoklama.Ogretmen
{
    /// <summary>
    /// Canlı oturum: sayaç, öğrenci listesi (elle düzeltme), son gelenler ve geliş bildirimi.
    /// Liste 3 saniyede bir sunucudan yenilenir; oturum kapanınca ekran salt okunur olur.
    /// </summary>
    public class OturumForm : Form
    {
        private enum Filtre { Tumu, Geldi, Gelmedi }

        private const int YenilemeMs = 3000;

        private readonly OgretmenIstemcisi _istemci;
        private readonly int _oturumId;
        private OturumYoklamasi _veri;
        private HashSet<int> _oncekiGelenler; // ilk yüklemede null: bildirim gösterilmez
        private bool _yukleniyor;
        private Filtre _filtre = Filtre.Tumu;
        private string _sonGelenImzasi = "";

        // Başlık
        private Label lblBaslik, lblAlt;
        private readonly Rozet rozetCanli = new Rozet();
        private readonly Button btnBitir = new Button();
        private readonly Button btnYenile = new Button();
        private readonly Button btnGeri = new Button();

        // Sayaç
        private readonly Label lblGelen = new Label();
        private readonly Label lblToplam = new Label();
        private readonly Label lblYuzde = new Label();
        private readonly IlerlemeCubugu ilerleme = new IlerlemeCubugu();
        private readonly Rozet rozetKamera = new Rozet();
        private readonly Rozet rozetElle = new Rozet();
        private readonly Rozet rozetGelmedi = new Rozet();

        // Liste
        private readonly Button btnTumu = new Button();
        private readonly Button btnGeldi = new Button();
        private readonly Button btnGelmedi = new Button();
        private readonly TextBox txtAra = new TextBox();
        private readonly OgrenciSatirListesi lstOgrenciler = new OgrenciSatirListesi();

        // Son gelenler
        private readonly SonGelenListesi lstSonGelenler = new SonGelenListesi();
        private readonly Label lblBos = new Label();

        private readonly GelisBildirimi bildirim = new GelisBildirimi();
        private readonly Label lblDurum = new Label();
        private readonly Timer yenilemeTimer = new Timer { Interval = YenilemeMs };
        private readonly Timer saatTimer = new Timer { Interval = 1000 };
        private readonly Timer vurguTimer = new Timer { Interval = 4000 };

        public OturumForm(OgretmenIstemcisi istemci, int oturumId)
        {
            _istemci = istemci;
            _oturumId = oturumId;
            ArayuzuKur();

            yenilemeTimer.Tick += async (s, e) => await YenileAsync();
            saatTimer.Tick += (s, e) => AltBasligiGuncelle();
            vurguTimer.Tick += (s, e) => { vurguTimer.Stop(); lstOgrenciler.VurguluId = null; };
            Shown += async (s, e) =>
            {
                await YenileAsync();
                yenilemeTimer.Start();
                saatTimer.Start();
            };
            FormClosing += (s, e) =>
            {
                yenilemeTimer.Stop();
                saatTimer.Stop();
                vurguTimer.Stop();
            };
        }

        private void ArayuzuKur()
        {
            Text = "Yoklama Sistemi - Canlı Oturum";
            Font = Tema.YaziNormal;
            ClientSize = new Size(1180, 730);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            var baslik = Tema.BaslikCubugu("Oturum yükleniyor...", "");
            lblBaslik = (Label)baslik.Controls[1];
            lblAlt = (Label)baslik.Controls[2];

            btnBitir.Text = "Oturumu Bitir";
            btnBitir.Size = new Size(120, 32);
            btnBitir.Enabled = false;
            btnBitir.Click += async (s, e) => await BitirAsync();
            btnYenile.Text = "Yenile";
            btnYenile.Size = new Size(80, 32);
            btnYenile.Click += async (s, e) => await YenileAsync();
            btnGeri.Text = "← Derslerim";
            btnGeri.Size = new Size(110, 32);
            btnGeri.Click += (s, e) => Close(); // oturum açık kalır; Derslerim'den "Canlı Ekrana Git" ile dönülür
            CancelButton = btnGeri; // Esc de geri döner
            baslik.Controls.Add(DerslerForm.SagGrup(ClientSize.Width, btnBitir, btnYenile, btnGeri, rozetCanli));

            Controls.AddRange(new Control[]
            {
                bildirim, SayacKarti(), ListeKarti(), SonGelenlerKarti(), DerslerForm.DurumCubugu(lblDurum), baslik
            });

            bildirim.Location = new Point(ClientSize.Width - 16 - bildirim.Width, ClientSize.Height - 30 - 16 - bildirim.Height);
            bildirim.BackColor = Tema.ArkaPlan;

            Tema.Tehlike(btnBitir);
            Tema.Uygula(this);
            lstOgrenciler.BorderStyle = BorderStyle.None; // Tema liste kutularına kenarlık verir; bu kartın içinde gerekmez
            FiltreDugmeleriniBoya();
            Tema.RozetAyarla(rozetCanli, "Bağlanıyor", Tema.RozetGri);
        }

        private Kart SayacKarti()
        {
            var kart = new Kart { Baslik = "BU OTURUMA GELEN", Location = new Point(16, 68), Size = new Size(780, 140) };

            lblGelen.AutoSize = true;
            lblGelen.Font = Tema.YaziSayac;
            lblGelen.Location = new Point(10, 26);
            lblGelen.Text = "–";
            lblGelen.SizeChanged += (s, e) => lblToplam.Left = lblGelen.Right;

            lblToplam.AutoSize = true;
            lblToplam.Font = Tema.YaziBaslik;
            lblToplam.ForeColor = Tema.SolukMetin;
            lblToplam.Location = new Point(60, 46);

            lblYuzde.Location = new Point(620, 38);
            lblYuzde.Size = new Size(146, 34);
            lblYuzde.TextAlign = ContentAlignment.MiddleRight;
            lblYuzde.Font = new Font("Segoe UI Semibold", 16F);
            lblYuzde.ForeColor = Color.FromArgb(22, 163, 74);

            ilerleme.Location = new Point(14, 84);
            ilerleme.Size = new Size(752, 9);

            rozetKamera.Location = new Point(14, 104);
            rozetElle.Top = 104;
            rozetGelmedi.Top = 104;

            kart.Controls.AddRange(new Control[] { lblGelen, lblToplam, lblYuzde, ilerleme, rozetKamera, rozetElle, rozetGelmedi });
            return kart;
        }

        private Kart ListeKarti()
        {
            var kart = new Kart { Baslik = "ÖĞRENCİLER", Location = new Point(16, 220), Size = new Size(780, 464) };

            int x = 14;
            foreach (var (btn, f) in new[] { (btnTumu, Filtre.Tumu), (btnGeldi, Filtre.Geldi), (btnGelmedi, Filtre.Gelmedi) })
            {
                btn.Location = new Point(x, 32);
                btn.Size = new Size(124, 30);
                var secilen = f;
                btn.Click += (s, e) =>
                {
                    _filtre = secilen;
                    FiltreDugmeleriniBoya();
                    ListeyiDoldur();
                };
                x += 132;
            }

            txtAra.Location = new Point(520, 34);
            txtAra.Width = 246;
            txtAra.PlaceholderText = "Ara: ad ya da numara";
            txtAra.TextChanged += (s, e) => ListeyiDoldur();

            // Sütun başlıkları (satırlardaki konumlarla hizalı)
            const int listeX = 6;
            var basliklar = new[]
            {
                ("ÖĞRENCİ", OgrenciSatirListesi.KolonAd),
                ("DURUM", OgrenciSatirListesi.KolonDurum),
                ("SAAT", OgrenciSatirListesi.KolonSaat),
                ("KAYNAK", OgrenciSatirListesi.KolonKaynak)
            };
            foreach (var (metin, kolon) in basliklar)
                kart.Controls.Add(new Label
                {
                    Text = metin,
                    Location = new Point(listeX + kolon, 76),
                    AutoSize = true,
                    Font = new Font("Segoe UI Semibold", 7.5F),
                    ForeColor = Tema.PasifMetin
                });
            var ayirac = new Panel { Location = new Point(14, 96), Size = new Size(752, 1), BackColor = Tema.KartKenar };
            kart.Controls.Add(ayirac);
            ayirac.BackColor = Tema.KartKenar; // Kart eklenen kontrolü beyaz yapar; çizgi rengini sonra ver

            lstOgrenciler.Location = new Point(listeX, 98);
            lstOgrenciler.Size = new Size(768, 358);
            lstOgrenciler.DuzeltIstendi += async (o, geldi) => await ElleDuzeltAsync(o, geldi);

            kart.Controls.AddRange(new Control[] { btnTumu, btnGeldi, btnGelmedi, txtAra, lstOgrenciler });
            return kart;
        }

        private Kart SonGelenlerKarti()
        {
            var kart = new Kart { Baslik = "SON GELENLER", Location = new Point(808, 68), Size = new Size(356, 616) };

            lstSonGelenler.Location = new Point(8, 32);
            lstSonGelenler.Size = new Size(340, 574);

            lblBos.Text = "Henüz kimse gelmedi.\nKamera tanıdıkça öğrenciler burada görünür.";
            lblBos.Location = new Point(16, 240);
            lblBos.Size = new Size(324, 60);
            lblBos.TextAlign = ContentAlignment.MiddleCenter;
            lblBos.ForeColor = Tema.PasifMetin;

            kart.Controls.Add(lblBos);
            kart.Controls.Add(lstSonGelenler);
            lblBos.BringToFront();
            return kart;
        }

        private void FiltreDugmeleriniBoya()
        {
            int tumu = _veri?.Ogrenciler.Count ?? 0;
            int geldi = _veri?.Ogrenciler.Count(o => o.Geldi) ?? 0;
            btnTumu.Text = "Tümü (" + tumu + ")";
            btnGeldi.Text = "Geldi (" + geldi + ")";
            btnGelmedi.Text = "Gelmedi (" + (tumu - geldi) + ")";
            foreach (var (btn, f) in new[] { (btnTumu, Filtre.Tumu), (btnGeldi, Filtre.Geldi), (btnGelmedi, Filtre.Gelmedi) })
            {
                if (f == _filtre) Tema.Birincil(btn);
                else Tema.Ikincil(btn);
            }
        }

        /// <summary>Oturumun listesini sunucudan alır ve ekranı günceller.</summary>
        private async Task YenileAsync()
        {
            if (_yukleniyor || lstOgrenciler.IslemdekiId != null) return;
            _yukleniyor = true;
            try
            {
                var veri = await _istemci.YoklamaGetirAsync(_oturumId);
                if (IsDisposed) return;
                VeriyiGoster(veri);
            }
            catch (OturumSuresiDolduException ex)
            {
                yenilemeTimer.Stop();
                MessageBox.Show(this, ex.Message, "Yeniden giriş", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.Retry;
            }
            catch (InvalidOperationException ex)
            {
                Tema.RozetAyarla(rozetCanli, "Sunucuya ulaşılamıyor", Tema.RozetKirmizi);
                lblDurum.Text = ex.Message + " Tekrar deneniyor...";
            }
            finally
            {
                _yukleniyor = false;
            }
        }

        private void VeriyiGoster(OturumYoklamasi veri)
        {
            _veri = veri;
            bool acik = veri.Oturum.Durum == OturumDurumu.Acik;

            lblBaslik.Text = veri.Ders.Kod + " · " + veri.Ders.Ad;
            AltBasligiGuncelle();

            if (acik)
                Tema.RozetAyarla(rozetCanli, "Canlı · " + (YenilemeMs / 1000) + " sn'de bir güncelleniyor", Tema.RozetYesil);
            else
            {
                Tema.RozetAyarla(rozetCanli, "Oturum kapandı", Tema.RozetGri);
                yenilemeTimer.Stop();
            }
            btnBitir.Enabled = acik;
            lstOgrenciler.SaltOkunur = !acik;

            // Sayaç
            int gelmedi = veri.ToplamOgrenci - veri.GelenSayisi;
            lblGelen.Text = veri.GelenSayisi.ToString();
            lblToplam.Text = " / " + veri.ToplamOgrenci + " öğrenci";
            lblToplam.Left = lblGelen.Right;
            lblYuzde.Text = "%" + veri.KatilimYuzdesi.ToString("0.#");
            ilerleme.Oran = veri.KatilimYuzdesi / 100.0;
            rozetKamera.Ayarla("Kamera: " + veri.KameraSayisi, Color.FromArgb(237, 233, 254), Color.FromArgb(109, 40, 217), null);
            rozetElle.Ayarla("Elle: " + veri.ElleSayisi, Tema.RozetMavi[0], Tema.RozetMavi[1], null);
            rozetGelmedi.Ayarla("Gelmedi: " + gelmedi, Tema.RozetKirmizi[0], Tema.RozetKirmizi[1], null);
            rozetElle.Left = rozetKamera.Right + 8;
            rozetGelmedi.Left = rozetElle.Right + 8;

            // Yeni gelenler: bildirim ve vurgu (ilk yüklemede değil)
            var gelenler = veri.Ogrenciler.Where(o => o.Geldi).ToList();
            if (_oncekiGelenler != null)
            {
                var yeni = gelenler.Where(o => !_oncekiGelenler.Contains(o.OgrenciId) && o.Zaman.HasValue)
                                   .OrderByDescending(o => o.Zaman.Value).FirstOrDefault();
                if (yeni != null)
                {
                    bildirim.Goster(yeni.AdSoyad, yeni.OgrenciNo,
                        yeni.OgrenciNo + " · " + Zaman.Yerel(yeni.Zaman.Value).ToString("HH:mm:ss") + " · " +
                        (yeni.Kaynak == YoklamaKaynagi.Elle ? "elle işaretlendi" : "kamerayla tanındı"));
                    lstOgrenciler.VurguluId = yeni.OgrenciId;
                    vurguTimer.Stop();
                    vurguTimer.Start();
                }
            }
            _oncekiGelenler = new HashSet<int>(gelenler.Select(o => o.OgrenciId));

            SonGelenleriDoldur(gelenler);
            FiltreDugmeleriniBoya();
            ListeyiDoldur();
            lblDurum.Text = "Son güncelleme " + DateTime.Now.ToString("HH:mm:ss") +
                            (acik ? "" : " · Oturum kapalı: liste salt okunur");
        }

        private void SonGelenleriDoldur(List<OgrenciSatiri> gelenler)
        {
            var sirali = gelenler.Where(o => o.Zaman.HasValue).OrderByDescending(o => o.Zaman.Value).ToList();
            string imza = string.Join(",", sirali.Select(o => o.OgrenciId));
            if (imza == _sonGelenImzasi) return; // değişmediyse yeniden çizme (titreme olmasın)
            _sonGelenImzasi = imza;

            lstSonGelenler.BeginUpdate();
            lstSonGelenler.Items.Clear();
            foreach (var o in sirali)
                lstSonGelenler.Items.Add(new SonGelen(o.AdSoyad, o.OgrenciNo, Zaman.Yerel(o.Zaman.Value)));
            lstSonGelenler.EndUpdate();
            lblBos.Visible = sirali.Count == 0;
        }

        private void ListeyiDoldur()
        {
            if (_veri == null) return;
            string aranan = txtAra.Text.Trim().ToLower(new System.Globalization.CultureInfo("tr-TR"));
            var tr = new System.Globalization.CultureInfo("tr-TR");
            var liste = _veri.Ogrenciler.Where(o =>
                (_filtre == Filtre.Tumu || (_filtre == Filtre.Geldi) == o.Geldi) &&
                (aranan.Length == 0 || o.OgrenciNo.Contains(aranan) || o.AdSoyad.ToLower(tr).Contains(aranan))).ToList();

            lstOgrenciler.Guncelle(liste); // değişmeyen satırlar yeniden çizilmez
        }

        private void AltBasligiGuncelle()
        {
            if (_veri == null) return;
            var o = _veri.Oturum;
            var baslangic = Zaman.Yerel(o.Baslangic);
            string metin = "Oturum #" + o.Id + " · " + baslangic.ToString("d MMMM yyyy, HH:mm", new System.Globalization.CultureInfo("tr-TR"));
            if (o.Durum == OturumDurumu.Acik)
            {
                var gecen = DateTime.Now - baslangic;
                if (gecen < TimeSpan.Zero) gecen = TimeSpan.Zero;
                metin += " · Geçen süre " + ((int)gecen.TotalHours).ToString("00") + gecen.ToString(@"\:mm\:ss");
            }
            else if (o.Bitis.HasValue)
            {
                metin += " – " + Zaman.Yerel(o.Bitis.Value).ToString("HH:mm") + " (kapandı)";
            }
            lblAlt.Text = metin;
        }

        private async Task ElleDuzeltAsync(OgrenciSatiri o, bool geldi)
        {
            lstOgrenciler.IslemdekiId = o.OgrenciId;
            try
            {
                await _istemci.ElleDuzeltAsync(_oturumId, o.OgrenciId, geldi);
                lblDurum.Text = o.AdSoyad + (geldi ? " geldi olarak işaretlendi." : " gelmedi olarak işaretlendi.");
            }
            catch (OturumSuresiDolduException ex)
            {
                MessageBox.Show(this, ex.Message, "Yeniden giriş", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.Retry;
                return;
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(this, ex.Message, "Düzeltme yapılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                lstOgrenciler.IslemdekiId = null;
            }
            await YenileAsync();
        }

        private async Task BitirAsync()
        {
            if (_veri == null) return;
            int gelmedi = _veri.ToplamOgrenci - _veri.GelenSayisi;
            var onay = MessageBox.Show(this,
                "Oturumu bitirmek üzeresiniz.\n\n• Geldi: " + _veri.GelenSayisi + " öğrenci\n• Gelmedi (devamsız kalacak): " +
                gelmedi + " öğrenci\n\nOnaylıyor musunuz?",
                "Oturumu bitir", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (onay != DialogResult.Yes) return;

            btnBitir.Enabled = false;
            try
            {
                await _istemci.OturumBitirAsync(_oturumId);
                await YenileAsync();
                lblDurum.Text = "Oturum kapatıldı. Rapor için Derslerim ekranındaki 'Rapor' düğmesini kullanın.";
            }
            catch (OturumSuresiDolduException ex)
            {
                MessageBox.Show(this, ex.Message, "Yeniden giriş", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.Retry;
            }
            catch (InvalidOperationException ex)
            {
                btnBitir.Enabled = true;
                MessageBox.Show(this, ex.Message, "Oturum bitirilemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                yenilemeTimer.Dispose();
                saatTimer.Dispose();
                vurguTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
