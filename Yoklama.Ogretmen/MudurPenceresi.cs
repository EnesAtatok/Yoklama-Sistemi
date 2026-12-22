using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Yoklama.Arayuz;

namespace Yoklama.Ogretmen
{
    /// <summary>
    /// Müdür paneli: öğretmenlerin hangi dersleri verdiğini seçme (öğretmen kartlarındaki işaretler),
    /// derslere öğretmen atama (ders listesi) ve yeni ders oluşturma. Her dersin tek öğretmeni vardır:
    /// bir dersi bir öğretmene vermek onu önceki öğretmenden alır. Açık oturumu olan ders atanamaz.
    /// </summary>
    public class MudurPenceresi : SonucluPencere<PencereSonucu>
    {
        private readonly OgretmenIstemcisi _istemci;
        private readonly WrapPanel pnlOgretmenler = new WrapPanel { Orientation = Orientation.Horizontal };
        private readonly StackPanel pnlDersler = new StackPanel();
        private readonly Button btnYenile = new Button { Content = "Yenile" };
        private readonly Button btnCikis = new Button { Content = "Çıkış Yap" };
        private readonly Rozet rozetSunucu = new Rozet();
        private readonly DurumCubugu durumCubugu = new DurumCubugu();

        private readonly TextBox txtYeniKod = new TextBox { Watermark = "ör. BLM401", MaxLength = 20 };
        private readonly TextBox txtYeniAd = new TextBox { Watermark = "ör. Bilgisayar Grafikleri", MaxLength = 200 };
        private readonly ComboBox cmbYeniOgretmen = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Öğretmen seçin" };
        private readonly Button btnOlustur = new Button { Content = "Dersi Oluştur", Height = 34 };

        private List<OgretmenBilgisi> _ogretmenler = new List<OgretmenBilgisi>();
        private List<MudurDersi> _dersler = new List<MudurDersi>();
        private bool _yukleniyor, _isleniyor;

        public MudurPenceresi(OgretmenIstemcisi istemci)
        {
            _istemci = istemci;
            ArayuzuKur();
            Opened += async (s, e) => await YukleAsync();
        }

        private void ArayuzuKur()
        {
            Title = "Yoklama Sistemi - Müdür";
            Width = 1100;
            Height = 760;
            MinWidth = 760;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var baslik = new BaslikCubugu("Yoklama Sistemi",
                "Müdür · " + _istemci.Ogretmen.AdSoyad + " (" + _istemci.Ogretmen.Eposta + ")");
            btnCikis.Click += (s, e) => Bitir(PencereSonucu.YenidenGiris);
            btnYenile.Click += async (s, e) => await YukleAsync();
            rozetSunucu.Margin = new Thickness(0, 0, 6, 0);
            baslik.Sag.Children.Add(rozetSunucu);
            baslik.Sag.Children.Add(btnYenile);
            baslik.Sag.Children.Add(btnCikis);
            rozetSunucu.Ayarla("Bağlanıyor", Tema.RozetGri);

            btnOlustur.Click += async (s, e) => await DersOlusturAsync();
            Tema.BirincilYap(btnOlustur);

            var govde = new StackPanel
            {
                Margin = new Thickness(22, 16, 22, 20),
                Children =
                {
                    BolumBasligi("Öğretmenler",
                        "İşaretli dersleri öğretmen verir. Bir dersi işaretlediğinizde ders o öğretmene geçer; her dersin tek öğretmeni vardır."),
                    pnlOgretmenler,
                    BolumBasligi("Ders Atama",
                        "Her dersin öğretmenini listeden seçin. Açık oturumu olan ders, oturum bitene kadar başka öğretmene atanamaz.", ust: 18),
                    new Kart(null, pnlDersler) { Margin = new Thickness(0, 0, 0, 0) },
                    BolumBasligi("Yeni Ders", "Yeni dersi oluşturup bir öğretmene verin. Öğrenciler kamera programından derse eklenir.", ust: 18),
                    new Kart(null, YeniDersFormu())
                }
            };

            Content = new DockPanel
            {
                Children =
                {
                    baslik, durumCubugu,
                    new ScrollViewer { Content = govde }
                }
            };
        }

        private static StackPanel BolumBasligi(string baslik, string aciklama, double ust = 0) => new StackPanel
        {
            Margin = new Thickness(0, ust, 0, 10),
            Children =
            {
                new TextBlock { Text = baslik, FontSize = Tema.YaziBuyukBaslik, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = aciklama, Foreground = Tema.SolukMetin, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) }
            }
        };

        private Control YeniDersFormu()
        {
            var izgara = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*,240,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
            void Ekle(Control c, int sutun, int satir, Thickness kenar)
            {
                c.Margin = kenar;
                Grid.SetColumn(c, sutun);
                Grid.SetRow(c, satir);
                izgara.Children.Add(c);
            }
            Ekle(Tema.Etiket("Ders kodu"), 0, 0, new Thickness(0, 0, 10, 4));
            Ekle(Tema.Etiket("Ders adı"), 1, 0, new Thickness(0, 0, 10, 4));
            Ekle(Tema.Etiket("Öğretmen"), 2, 0, new Thickness(0, 0, 10, 4));
            Ekle(txtYeniKod, 0, 1, new Thickness(0, 0, 10, 0));
            Ekle(txtYeniAd, 1, 1, new Thickness(0, 0, 10, 0));
            Ekle(cmbYeniOgretmen, 2, 1, new Thickness(0, 0, 10, 0));
            Ekle(btnOlustur, 3, 1, new Thickness(0));
            return izgara;
        }

        private async Task YukleAsync()
        {
            if (_yukleniyor) return;
            _yukleniyor = true;
            btnYenile.IsEnabled = false;
            durumCubugu.Sol.Text = "Öğretmenler ve dersler alınıyor...";
            try
            {
                _ogretmenler = await _istemci.MudurOgretmenleriGetirAsync();
                _dersler = await _istemci.MudurDersleriGetirAsync();
                Ciz();
                rozetSunucu.Ayarla("Sunucu bağlı", Tema.RozetYesil);
                durumCubugu.Sol.Text = _ogretmenler.Count + " öğretmen · " + _dersler.Count + " ders · son güncelleme " +
                                       DateTime.Now.ToString("HH:mm:ss");
            }
            catch (OturumSuresiDolduException ex)
            {
                await OturumBittiAsync(ex);
            }
            catch (InvalidOperationException ex)
            {
                rozetSunucu.Ayarla("Sunucuya ulaşılamıyor", Tema.RozetKirmizi);
                durumCubugu.Sol.Text = ex.Message;
            }
            finally
            {
                _yukleniyor = false;
                btnYenile.IsEnabled = true;
            }
        }

        private void Ciz()
        {
            pnlOgretmenler.Children.Clear();
            foreach (var o in _ogretmenler) pnlOgretmenler.Children.Add(OgretmenKarti(o));
            if (_ogretmenler.Count == 0)
                pnlOgretmenler.Children.Add(Tema.Aciklama("Kayıtlı öğretmen yok."));

            pnlDersler.Children.Clear();
            for (int i = 0; i < _dersler.Count; i++) pnlDersler.Children.Add(DersSatiri(_dersler[i], ilk: i == 0));
            if (_dersler.Count == 0)
                pnlDersler.Children.Add(Tema.Aciklama("Henüz ders yok. Aşağıdan yeni ders oluşturabilirsiniz."));

            // Yeni ders formundaki seçim yenilemede korunur
            var secili = (cmbYeniOgretmen.SelectedItem as ComboBoxItem)?.Tag as int?;
            cmbYeniOgretmen.Items.Clear();
            foreach (var o in _ogretmenler)
            {
                var oge = new ComboBoxItem { Content = o.AdSoyad, Tag = o.Id };
                cmbYeniOgretmen.Items.Add(oge);
                if (o.Id == secili) cmbYeniOgretmen.SelectedItem = oge;
            }
        }

        private Kart OgretmenKarti(OgretmenBilgisi ogretmen)
        {
            var verdigi = _dersler.Count(d => d.OgretmenId == ogretmen.Id);
            var ust = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            var yazilar = new StackPanel
            {
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = ogretmen.AdSoyad, FontSize = Tema.YaziBaslik, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = ogretmen.Eposta, FontSize = Tema.YaziKucuk, Foreground = Tema.SolukMetin }
                }
            };
            Grid.SetColumn(yazilar, 1);
            ust.Children.Add(new Avatar(ogretmen.AdSoyad, ogretmen.Eposta, 38));
            ust.Children.Add(yazilar);

            var liste = new StackPanel { Spacing = 2, Margin = new Thickness(0, 6, 0, 0) };
            foreach (var ders in _dersler)
                liste.Children.Add(DersIsareti(ogretmen, ders));

            var icerik = new StackPanel
            {
                Children =
                {
                    ust,
                    new TextBlock
                    {
                        Text = verdigi == 0 ? "Şu an ders vermiyor" : verdigi + " ders veriyor",
                        Foreground = Tema.SolukMetin, FontSize = Tema.YaziKucuk, Margin = new Thickness(0, 12, 0, 0)
                    },
                    liste
                }
            };
            return new Kart(null, icerik) { Width = 340, Margin = new Thickness(0, 0, 14, 14), Padding = new Thickness(14) };
        }

        private Control DersIsareti(OgretmenBilgisi ogretmen, MudurDersi ders)
        {
            bool veriyor = ders.OgretmenId == ogretmen.Id;
            var notlar = new List<string>();
            if (!veriyor) notlar.Add("Şu an: " + ders.OgretmenAdSoyad);
            if (ders.AcikOturumVar) notlar.Add("oturum açık");
            var aciklama = new TextBlock
            {
                Text = string.Join(" · ", notlar),
                FontSize = Tema.YaziKucuk,
                Foreground = Tema.PasifMetin,
                TextWrapping = TextWrapping.Wrap
            };

            var kutu = new CheckBox
            {
                IsChecked = veriyor,
                // Açık oturumlu ders yalnızca kendi öğretmeninde işaretli görünür ve değiştirilemez
                IsEnabled = !ders.AcikOturumVar,
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = ders.Kod + " · " + ders.Ad, TextWrapping = TextWrapping.Wrap },
                        aciklama
                    }
                }
            };
            aciklama.IsVisible = !string.IsNullOrEmpty(aciklama.Text);
            // İçerik panel olduğu için ekran okuyucu adı elle verilir (yoksa "StackPanel" okunur)
            Avalonia.Automation.AutomationProperties.SetName(kutu, ogretmen.AdSoyad + ": " + ders.Kod + " " + ders.Ad);
            // Click yalnızca kullanıcı tıklayınca gelir (IsChecked'i kodla ayarlamak tetiklemez)
            kutu.Click += async (s, e) => await DersIsaretlendiAsync(ogretmen, ders, kutu);
            return kutu;
        }

        private async Task DersIsaretlendiAsync(OgretmenBilgisi ogretmen, MudurDersi ders, CheckBox kutu)
        {
            if (kutu.IsChecked != true)
            {
                // Dersi öğretmensiz bırakmak yok: başka bir öğretmene verilmeli
                kutu.IsChecked = true;
                await Mesaj.Goster(this,
                    ders.Kod + " dersini " + ogretmen.AdSoyad + " veriyor. Her dersin bir öğretmeni olmalı; dersi başka bir öğretmene " +
                    "vermek için o öğretmenin kartında işaretleyin ya da Ders Atama listesinden seçin.",
                    "Ders boş bırakılamaz");
                return;
            }

            if (!await AtaAsync(ders, ogretmen)) kutu.IsChecked = false;
        }

        private Control DersSatiri(MudurDersi ders, bool ilk)
        {
            var rozetKod = new Rozet { Width = 84, VerticalAlignment = VerticalAlignment.Center };
            rozetKod.Ayarla(ders.Kod, Tema.RozetMavi, nokta: false);

            var bilgi = ders.OgrenciSayisi + " kayıtlı öğrenci";
            var yazilar = new StackPanel
            {
                Margin = new Thickness(12, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = ders.Ad, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = bilgi, FontSize = Tema.YaziKucuk, Foreground = Tema.SolukMetin }
                }
            };

            var sag = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            if (ders.AcikOturumVar)
            {
                var rozetOturum = new Rozet();
                rozetOturum.Ayarla("Oturum açık", Tema.RozetYesil);
                sag.Children.Add(rozetOturum);
            }
            var cmb = new ComboBox { Width = 230, IsEnabled = !ders.AcikOturumVar };
            foreach (var o in _ogretmenler)
            {
                var oge = new ComboBoxItem { Content = o.AdSoyad, Tag = o.Id };
                cmb.Items.Add(oge);
                if (o.Id == ders.OgretmenId) cmb.SelectedItem = oge;
            }
            // Seçim kurulduktan sonra bağlanır; yalnızca kullanıcının değişikliği atama yapar
            cmb.SelectionChanged += async (s, e) =>
            {
                if (!(cmb.SelectedItem is ComboBoxItem oge) || !(oge.Tag is int ogretmenId) || ogretmenId == ders.OgretmenId) return;
                var ogretmen = _ogretmenler.First(o => o.Id == ogretmenId);
                if (!await AtaAsync(ders, ogretmen))
                    cmb.SelectedItem = cmb.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (int)i.Tag == ders.OgretmenId);
            };
            sag.Children.Add(cmb);

            var satir = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), MinHeight = 48 };
            Grid.SetColumn(yazilar, 1);
            Grid.SetColumn(sag, 2);
            satir.Children.Add(rozetKod);
            satir.Children.Add(yazilar);
            satir.Children.Add(sag);

            return new Border
            {
                BorderBrush = Tema.Ayirac,
                BorderThickness = new Thickness(0, ilk ? 0 : 1, 0, 0),
                Padding = new Thickness(0, 6),
                Child = satir
            };
        }

        /// <summary>Onay alıp dersi öğretmene atar; başarılıysa listeyi yeniler. Vazgeçilir ya da hata olursa false.</summary>
        private async Task<bool> AtaAsync(MudurDersi ders, OgretmenBilgisi yeni)
        {
            if (_isleniyor) return false;
            string soru = ders.Kod + " · " + ders.Ad + " dersini şu an " + ders.OgretmenAdSoyad + " veriyor.\n\n" +
                          "Ders " + yeni.AdSoyad + " öğretmenine atansın mı? " + ders.OgretmenAdSoyad +
                          " bu dersi, oturumlarını ve raporlarını artık göremez.";
            if (!await Mesaj.Onayla(this, soru, "Ders atama", evet: "Ata", hayir: "Vazgeç")) return false;

            _isleniyor = true;
            try
            {
                await _istemci.DersAtaAsync(ders.Id, yeni.Id);
                durumCubugu.Sol.Text = ders.Kod + " artık " + yeni.AdSoyad + " öğretmeninde.";
            }
            catch (OturumSuresiDolduException ex)
            {
                await OturumBittiAsync(ex);
                return false;
            }
            catch (InvalidOperationException ex)
            {
                await Mesaj.Goster(this, ex.Message, "Ders atanamadı", MesajTuru.Uyari);
                await YukleAsync(); // ör. bu arada oturum açılmış olabilir
                return false;
            }
            finally
            {
                _isleniyor = false;
            }
            await YukleAsync();
            return true;
        }

        private async Task DersOlusturAsync()
        {
            string kod = (txtYeniKod.Text ?? "").Trim();
            string ad = (txtYeniAd.Text ?? "").Trim();
            var ogretmenId = (cmbYeniOgretmen.SelectedItem as ComboBoxItem)?.Tag as int?;
            if (kod.Length == 0 || ad.Length == 0 || ogretmenId == null)
            {
                await Mesaj.Goster(this, "Ders kodunu, ders adını ve dersi verecek öğretmeni girin.", "Yeni ders", MesajTuru.Uyari);
                return;
            }

            btnOlustur.IsEnabled = false;
            try
            {
                var ders = await _istemci.DersOlusturAsync(kod, ad, ogretmenId.Value);
                txtYeniKod.Text = "";
                txtYeniAd.Text = "";
                await YukleAsync();
                durumCubugu.Sol.Text = ders.Kod + " · " + ders.Ad + " oluşturuldu ve " + ders.OgretmenAdSoyad + " öğretmenine verildi.";
            }
            catch (OturumSuresiDolduException ex)
            {
                await OturumBittiAsync(ex);
            }
            catch (InvalidOperationException ex)
            {
                await Mesaj.Goster(this, ex.Message, "Ders oluşturulamadı", MesajTuru.Uyari);
            }
            finally
            {
                btnOlustur.IsEnabled = true;
            }
        }

        private async Task OturumBittiAsync(OturumSuresiDolduException ex)
        {
            await Mesaj.Goster(this, ex.Message, "Yeniden giriş");
            Bitir(PencereSonucu.YenidenGiris);
        }
    }
}
