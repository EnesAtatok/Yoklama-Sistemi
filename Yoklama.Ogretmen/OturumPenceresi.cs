using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Yoklama.Arayuz;
using Yoklama.Ortak;

namespace Yoklama.Ogretmen
{
    /// <summary>
    /// Canlı oturum: sayaç, öğrenci listesi (elle düzeltme), son gelenler ve geliş bildirimi.
    /// Liste 3 saniyede bir sunucudan yenilenir; oturum kapanınca ekran salt okunur olur.
    /// Token süresi dolarsa <see cref="PencereSonucu.YenidenGiris"/> ile kapanır.
    /// </summary>
    public class OturumPenceresi : Window
    {
        private enum Filtre { Tumu, Geldi, Gelmedi }

        private const int YenilemeMs = 3000;
        internal const string Kolonlar = "48,*,100,90,150,150";
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        private readonly OgretmenIstemcisi _istemci;
        private readonly int _oturumId;
        private OturumYoklamasi _veri;
        private HashSet<int> _oncekiGelenler; // ilk yüklemede null: bildirim gösterilmez
        private bool _yukleniyor;
        private int? _islemdekiId;
        private int? _vurguluId;
        private Filtre _filtre = Filtre.Tumu;
        private string _sonGelenImzasi = "";

        // Başlık
        private readonly BaslikCubugu baslik = new BaslikCubugu("Oturum yükleniyor...", "");
        private readonly Rozet rozetCanli = new Rozet();
        private readonly Button btnBitir = new Button { Content = "Oturumu Bitir", IsEnabled = false };
        private readonly Button btnYenile = new Button { Content = "Yenile" };
        private readonly Button btnGeri = new Button { Content = "← Derslerim", IsCancel = true };

        // Sayaç
        private readonly TextBlock lblGelen = new TextBlock { Text = "–", FontSize = Tema.YaziSayac, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Bottom };
        private readonly TextBlock lblToplam = new TextBlock { FontSize = Tema.YaziBaslik, FontWeight = FontWeight.SemiBold, Foreground = Tema.SolukMetin, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 7) };
        private readonly TextBlock lblYuzde = new TextBlock { FontSize = 21, FontWeight = FontWeight.SemiBold, Foreground = Tema.BasariKoyu, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        private readonly IlerlemeCubugu ilerleme = new IlerlemeCubugu { Height = 9, Margin = new Thickness(0, 8, 0, 12) };
        private readonly Rozet rozetKamera = new Rozet();
        private readonly Rozet rozetElle = new Rozet();
        private readonly Rozet rozetGelmedi = new Rozet();

        // Liste
        private readonly Button btnTumu = new Button { Width = 124 };
        private readonly Button btnGeldi = new Button { Width = 124 };
        private readonly Button btnGelmedi = new Button { Width = 124 };
        private readonly TextBox txtAra = new TextBox { Watermark = "Ara: ad ya da numara", Width = 250 };
        private readonly StackPanel lstOgrenciler = new StackPanel { Margin = new Thickness(0, 0, 14, 0) }; // sağda kaydırma çubuğuna yer
        private readonly Dictionary<int, SatirGorunumu> _satirlar = new Dictionary<int, SatirGorunumu>();
        private List<int> _satirSirasi = new List<int>();

        // Son gelenler ve bildirim
        private readonly SonGelenListesi lstSonGelenler = new SonGelenListesi("Henüz kimse gelmedi.\nKamera tanıdıkça öğrenciler burada görünür.");
        private readonly GelisBildirimi bildirim = new GelisBildirimi();
        private readonly DurumCubugu durumCubugu = new DurumCubugu();

        private readonly DispatcherTimer yenilemeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(YenilemeMs) };
        private readonly DispatcherTimer saatTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly DispatcherTimer vurguTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };

        public OturumPenceresi(OgretmenIstemcisi istemci, int oturumId)
        {
            _istemci = istemci;
            _oturumId = oturumId;
            ArayuzuKur();

            yenilemeTimer.Tick += async (s, e) => await YenileAsync();
            saatTimer.Tick += (s, e) => AltBasligiGuncelle();
            vurguTimer.Tick += (s, e) => { vurguTimer.Stop(); _vurguluId = null; ListeyiDoldur(); };
            Opened += async (s, e) =>
            {
                await YenileAsync();
                if (_veri?.Oturum.Durum == OturumDurumu.Acik) yenilemeTimer.Start();
                saatTimer.Start();
            };
            Closing += (s, e) =>
            {
                yenilemeTimer.Stop();
                saatTimer.Stop();
                vurguTimer.Stop();
            };
        }

        private void ArayuzuKur()
        {
            Title = "Yoklama Sistemi - Canlı Oturum";
            Width = 1190;
            Height = 760;
            MinWidth = 1000;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            btnBitir.Click += async (s, e) => await BitirAsync();
            btnYenile.Click += async (s, e) => await YenileAsync();
            btnGeri.Click += (s, e) => Close(PencereSonucu.Kapandi); // oturum açık kalır; Derslerim'den "Canlı Ekrana Git" ile dönülür
            Tema.TehlikeYap(btnBitir);
            rozetCanli.Margin = new Thickness(0, 0, 6, 0);
            rozetCanli.Ayarla("Bağlanıyor", Tema.RozetGri);
            baslik.Sag.Children.Add(rozetCanli);
            baslik.Sag.Children.Add(btnGeri);
            baslik.Sag.Children.Add(btnYenile);
            baslik.Sag.Children.Add(btnBitir);

            var sayac = SayacKarti();
            DockPanel.SetDock(sayac, Dock.Top);
            var liste = ListeKarti();
            liste.Margin = new Thickness(0, 12, 0, 0);
            var sol = new DockPanel { Children = { sayac, liste } };

            var orta = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,360"), Margin = new Thickness(16) };
            var sag = new Kart("SON GELENLER", lstSonGelenler);
            Grid.SetColumn(sag, 2);
            orta.Children.Add(sol);
            orta.Children.Add(sag);

            bildirim.HorizontalAlignment = HorizontalAlignment.Right;
            bildirim.VerticalAlignment = VerticalAlignment.Bottom;
            bildirim.Margin = new Thickness(0, 0, 24, 24);

            Content = new DockPanel
            {
                Children = { baslik, durumCubugu, new Panel { Children = { orta, bildirim } } }
            };
            FiltreDugmeleriniBoya();
        }

        private Kart SayacKarti()
        {
            var sayi = new StackPanel { Orientation = Orientation.Horizontal, Children = { lblGelen, lblToplam } };
            var ust = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(lblYuzde, 1);
            ust.Children.Add(sayi);
            ust.Children.Add(lblYuzde);
            var rozetler = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { rozetKamera, rozetElle, rozetGelmedi } };
            return new Kart("BU OTURUMA GELEN", new StackPanel { Children = { ust, ilerleme, rozetler } });
        }

        private Kart ListeKarti()
        {
            foreach (var (btn, f) in new[] { (btnTumu, Filtre.Tumu), (btnGeldi, Filtre.Geldi), (btnGelmedi, Filtre.Gelmedi) })
            {
                var secilen = f;
                btn.Click += (s, e) =>
                {
                    _filtre = secilen;
                    FiltreDugmeleriniBoya();
                    ListeyiDoldur();
                };
            }
            txtAra.TextChanged += (s, e) => ListeyiDoldur();

            var filtreler = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { btnTumu, btnGeldi, btnGelmedi } };
            var ustSatir = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 12) };
            Grid.SetColumn(txtAra, 1);
            ustSatir.Children.Add(filtreler);
            ustSatir.Children.Add(txtAra);
            DockPanel.SetDock(ustSatir, Dock.Top);

            // Sütun başlıkları (satırlardaki sütunlarla aynı ızgara)
            var basliklar = new Grid { ColumnDefinitions = new ColumnDefinitions(Kolonlar), Margin = new Thickness(8, 0, 22, 6) };
            var adlar = new[] { ("ÖĞRENCİ", 1), ("DURUM", 2), ("SAAT", 3), ("KAYNAK", 4) };
            foreach (var (metin, kolon) in adlar)
            {
                var t = new TextBlock { Text = metin, FontSize = Tema.YaziMini, FontWeight = FontWeight.SemiBold, Foreground = Tema.PasifMetin };
                Grid.SetColumn(t, kolon);
                basliklar.Children.Add(t);
            }
            var baslikAlani = new Border { BorderBrush = Tema.KartKenar, BorderThickness = new Thickness(0, 0, 0, 1), Child = basliklar };
            DockPanel.SetDock(baslikAlani, Dock.Top);

            return new Kart("ÖĞRENCİLER", new DockPanel
            {
                Children = { ustSatir, baslikAlani, new ScrollViewer { Content = lstOgrenciler } }
            });
        }

        private void FiltreDugmeleriniBoya()
        {
            int tumu = _veri?.Ogrenciler.Count ?? 0;
            int geldi = _veri?.Ogrenciler.Count(o => o.Geldi) ?? 0;
            btnTumu.Content = "Tümü (" + tumu + ")";
            btnGeldi.Content = "Geldi (" + geldi + ")";
            btnGelmedi.Content = "Gelmedi (" + (tumu - geldi) + ")";
            foreach (var (btn, f) in new[] { (btnTumu, Filtre.Tumu), (btnGeldi, Filtre.Geldi), (btnGelmedi, Filtre.Gelmedi) })
            {
                if (f == _filtre) Tema.BirincilYap(btn);
                else Tema.IkincilYap(btn);
            }
        }

        /// <summary>Oturumun listesini sunucudan alır ve ekranı günceller.</summary>
        private async Task YenileAsync()
        {
            if (_yukleniyor || _islemdekiId != null) return;
            _yukleniyor = true;
            try
            {
                var veri = await _istemci.YoklamaGetirAsync(_oturumId);
                if (!IsVisible) return;
                VeriyiGoster(veri);
            }
            catch (OturumSuresiDolduException ex)
            {
                await SureDolduAsync(ex);
            }
            catch (InvalidOperationException ex)
            {
                rozetCanli.Ayarla("Sunucuya ulaşılamıyor", Tema.RozetKirmizi);
                durumCubugu.Sol.Text = ex.Message + " Tekrar deneniyor...";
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

            baslik.Baslik.Text = veri.Ders.Kod + " · " + veri.Ders.Ad;
            AltBasligiGuncelle();

            if (acik)
                rozetCanli.Ayarla("Canlı · " + (YenilemeMs / 1000) + " sn'de bir güncelleniyor", Tema.RozetYesil);
            else
            {
                rozetCanli.Ayarla("Oturum kapandı", Tema.RozetGri);
                yenilemeTimer.Stop();
            }
            btnBitir.IsEnabled = acik;

            // Sayaç
            int gelmedi = veri.ToplamOgrenci - veri.GelenSayisi;
            lblGelen.Text = veri.GelenSayisi.ToString();
            lblToplam.Text = "  / " + veri.ToplamOgrenci + " öğrenci";
            lblYuzde.Text = "%" + veri.KatilimYuzdesi.ToString("0.#", Tr);
            ilerleme.Oran = veri.KatilimYuzdesi / 100.0;
            rozetKamera.Ayarla("Kamera: " + veri.KameraSayisi, Tema.RozetMor, nokta: false);
            rozetElle.Ayarla("Elle: " + veri.ElleSayisi, Tema.RozetMavi, nokta: false);
            rozetGelmedi.Ayarla("Gelmedi: " + gelmedi, Tema.RozetKirmizi, nokta: false);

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
                    _vurguluId = yeni.OgrenciId;
                    vurguTimer.Stop();
                    vurguTimer.Start();
                }
            }
            _oncekiGelenler = new HashSet<int>(gelenler.Select(o => o.OgrenciId));

            SonGelenleriDoldur(gelenler);
            FiltreDugmeleriniBoya();
            ListeyiDoldur();
            durumCubugu.Sol.Text = "Son güncelleme " + DateTime.Now.ToString("HH:mm:ss") +
                                   (acik ? "" : " · Oturum kapalı: liste salt okunur");
        }

        private void SonGelenleriDoldur(List<OgrenciSatiri> gelenler)
        {
            var sirali = gelenler.Where(o => o.Zaman.HasValue).OrderByDescending(o => o.Zaman.Value).ToList();
            string imza = string.Join(",", sirali.Select(o => o.OgrenciId));
            if (imza == _sonGelenImzasi) return; // değişmediyse yeniden kurma
            _sonGelenImzasi = imza;
            lstSonGelenler.Doldur(sirali.Select(o => new SonGelen(o.AdSoyad, o.OgrenciNo, Zaman.Yerel(o.Zaman.Value))));
        }

        /// <summary>
        /// Filtreye ve aramaya uyan öğrencileri gösterir. Aynı öğrenciler aynı sırada ise satırlar yerinde
        /// güncellenir, liste baştan kurulmaz; böylece 3 saniyelik yenileme titreme ve kaydırma kayması yapmaz.
        /// </summary>
        private void ListeyiDoldur()
        {
            if (_veri == null) return;
            string aranan = (txtAra.Text ?? "").Trim().ToLower(Tr);
            var liste = _veri.Ogrenciler.Where(o =>
                (_filtre == Filtre.Tumu || (_filtre == Filtre.Geldi) == o.Geldi) &&
                (aranan.Length == 0 || o.OgrenciNo.Contains(aranan) || o.AdSoyad.ToLower(Tr).Contains(aranan))).ToList();

            bool saltOkunur = _veri.Oturum.Durum != OturumDurumu.Acik;
            var sira = liste.Select(o => o.OgrenciId).ToList();
            if (!sira.SequenceEqual(_satirSirasi))
            {
                lstOgrenciler.Children.Clear();
                foreach (var o in liste)
                {
                    if (!_satirlar.TryGetValue(o.OgrenciId, out var g))
                    {
                        g = new SatirGorunumu();
                        g.DuzeltIstendi += async (satir, geldi) => await ElleDuzeltAsync(satir, geldi);
                        _satirlar[o.OgrenciId] = g;
                    }
                    lstOgrenciler.Children.Add(g);
                }
                _satirSirasi = sira;
            }
            foreach (var o in liste)
                _satirlar[o.OgrenciId].Ayarla(o, saltOkunur, o.OgrenciId == _islemdekiId, o.OgrenciId == _vurguluId);
        }

        private void AltBasligiGuncelle()
        {
            if (_veri == null) return;
            var o = _veri.Oturum;
            var baslangic = Zaman.Yerel(o.Baslangic);
            string metin = "Oturum #" + o.Id + " · " + baslangic.ToString("d MMMM yyyy, HH:mm", Tr);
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
            baslik.AltBaslik.Text = metin;
        }

        private async Task ElleDuzeltAsync(OgrenciSatiri o, bool geldi)
        {
            if (_islemdekiId != null) return;
            _islemdekiId = o.OgrenciId;
            ListeyiDoldur();
            try
            {
                await _istemci.ElleDuzeltAsync(_oturumId, o.OgrenciId, geldi);
                durumCubugu.Sol.Text = o.AdSoyad + (geldi ? " geldi olarak işaretlendi." : " gelmedi olarak işaretlendi.");
            }
            catch (OturumSuresiDolduException ex)
            {
                _islemdekiId = null;
                await SureDolduAsync(ex);
                return;
            }
            catch (InvalidOperationException ex)
            {
                await Mesaj.Goster(this, ex.Message, "Düzeltme yapılamadı", MesajTuru.Uyari);
            }
            finally
            {
                _islemdekiId = null;
            }
            await YenileAsync();
        }

        private async Task BitirAsync()
        {
            if (_veri == null) return;
            int gelmedi = _veri.ToplamOgrenci - _veri.GelenSayisi;
            bool onay = await Mesaj.Onayla(this,
                "Oturumu bitirmek üzeresiniz.\n\n• Geldi: " + _veri.GelenSayisi + " öğrenci\n• Gelmedi (devamsız kalacak): " +
                gelmedi + " öğrenci\n\nOnaylıyor musunuz?",
                "Oturumu bitir", evet: "Oturumu Bitir", hayir: "Vazgeç", tehlikeli: true);
            if (!onay) return;

            btnBitir.IsEnabled = false;
            try
            {
                await _istemci.OturumBitirAsync(_oturumId);
                await YenileAsync();
                durumCubugu.Sol.Text = "Oturum kapatıldı. Rapor için Derslerim ekranındaki 'Rapor' düğmesini kullanın.";
            }
            catch (OturumSuresiDolduException ex)
            {
                await SureDolduAsync(ex);
            }
            catch (InvalidOperationException ex)
            {
                btnBitir.IsEnabled = true;
                await Mesaj.Goster(this, ex.Message, "Oturum bitirilemedi", MesajTuru.Uyari);
            }
        }

        private async Task SureDolduAsync(OturumSuresiDolduException ex)
        {
            yenilemeTimer.Stop();
            await Mesaj.Goster(this, ex.Message, "Yeniden giriş");
            Close(PencereSonucu.YenidenGiris);
        }
    }

    /// <summary>
    /// Öğrenci listesindeki bir satır: avatar, ad, numara, durum, saat, kaynak ve sağda elle düzeltme düğmesi.
    /// Düğmeye basılınca <see cref="DuzeltIstendi"/> (öğrenci, yeni durum) çalışır.
    /// </summary>
    internal class SatirGorunumu : Border
    {
        private static readonly IBrush VurguZemin = new ImmutableSolidColorBrush(Color.FromRgb(240, 253, 244));

        private readonly Panel avatarYeri = new Panel { VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock lblAd = new TextBlock { FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock lblNo = new TextBlock { FontSize = Tema.YaziKucuk, Foreground = Tema.SolukMetin, VerticalAlignment = VerticalAlignment.Center };
        private readonly Rozet rozetRiza = new Rozet { Height = 18, Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(6, 0) };
        private readonly Rozet rozetDurum = new Rozet { Height = 22 };
        private readonly TextBlock lblSaat = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private readonly Rozet rozetKaynak = new Rozet { Height = 22 };
        private readonly TextBlock lblKaynakYok = new TextBlock { Text = "—", Foreground = Tema.PasifMetin, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button btnDuzelt = new Button { Height = 32, FontSize = Tema.YaziKucuk, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center };
        private OgrenciSatiri _satir;
        private string _avatarAnahtari;

        public event Action<OgrenciSatiri, bool> DuzeltIstendi;

        public SatirGorunumu()
        {
            BorderBrush = Tema.Ayirac;
            BorderThickness = new Thickness(0, 0, 0, 1);
            Padding = new Thickness(8, 10);

            rozetRiza.Ayarla("Rıza yok", Tema.RozetSari, nokta: false);
            btnDuzelt.Click += (s, e) => { if (_satir != null) DuzeltIstendi?.Invoke(_satir, !_satir.Geldi); };

            var adNo = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0),
                Children = { lblAd, new StackPanel { Orientation = Orientation.Horizontal, Children = { lblNo, rozetRiza } } }
            };
            var kaynak = new Panel { VerticalAlignment = VerticalAlignment.Center, Children = { rozetKaynak, lblKaynakYok } };
            var izgara = new Grid { ColumnDefinitions = new ColumnDefinitions(OturumPenceresi.Kolonlar) };
            Control[] kolonlar = { avatarYeri, adNo, rozetDurum, lblSaat, kaynak, btnDuzelt };
            for (int i = 0; i < kolonlar.Length; i++)
            {
                Grid.SetColumn(kolonlar[i], i);
                izgara.Children.Add(kolonlar[i]);
            }
            Child = izgara;
        }

        /// <summary>Satırı verilen öğrenciyle günceller (yalnızca değişen yerler yeniden çizilir).</summary>
        public void Ayarla(OgrenciSatiri o, bool saltOkunur, bool islemde, bool vurgulu)
        {
            _satir = o;
            Background = vurgulu ? VurguZemin : Brushes.Transparent;

            string avatarAnahtari = o.AdSoyad + "|" + o.OgrenciNo;
            if (avatarAnahtari != _avatarAnahtari)
            {
                _avatarAnahtari = avatarAnahtari;
                avatarYeri.Children.Clear();
                avatarYeri.Children.Add(new Avatar(o.AdSoyad, o.OgrenciNo, 34) { HorizontalAlignment = HorizontalAlignment.Left });
            }
            lblAd.Text = o.AdSoyad;
            lblNo.Text = o.OgrenciNo;
            rozetRiza.IsVisible = o.RizaTarihi == null;
            rozetDurum.Ayarla(o.Geldi ? "Geldi" : "Gelmedi", o.Geldi ? Tema.RozetYesil : Tema.RozetKirmizi, nokta: false);

            bool zamanVar = o.Geldi && o.Zaman.HasValue;
            lblSaat.Text = zamanVar ? Zaman.Yerel(o.Zaman.Value).ToString("HH:mm:ss") : "—";
            lblSaat.Foreground = zamanVar ? Tema.Metin : Tema.PasifMetin;
            rozetKaynak.IsVisible = zamanVar;
            lblKaynakYok.IsVisible = !zamanVar;
            if (zamanVar)
            {
                if (o.Kaynak == YoklamaKaynagi.Elle) rozetKaynak.Ayarla("Elle", Tema.RozetMavi, nokta: false);
                else rozetKaynak.Ayarla("Kamera" + (o.Mesafe.HasValue ? " · " + o.Mesafe.Value.ToString("0.#") : ""), Tema.RozetMor, nokta: false);
            }

            btnDuzelt.IsVisible = !saltOkunur;
            btnDuzelt.IsEnabled = !islemde;
            btnDuzelt.Content = islemde ? "İşleniyor..." : o.Geldi ? "Geri Al (Gelmedi)" : "Geldi İşaretle";
            if (o.Geldi) Tema.IkincilYap(btnDuzelt);
            else Tema.AcikYap(btnDuzelt);
        }
    }

    /// <summary>Sağ altta 4 saniye görünen "… geldi" bildirimi.</summary>
    internal class GelisBildirimi : Border
    {
        private readonly DispatcherTimer _sayac = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        private readonly Panel avatarYeri = new Panel { Margin = new Thickness(0, 0, 12, 0) };
        private readonly TextBlock lblBaslik = new TextBlock { FontSize = Tema.YaziBaslik, FontWeight = FontWeight.SemiBold, Foreground = new ImmutableSolidColorBrush(Color.FromRgb(20, 83, 45)), TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock lblAlt = new TextBlock { FontSize = Tema.YaziKucuk, Foreground = new ImmutableSolidColorBrush(Color.FromRgb(21, 128, 61)), TextTrimming = TextTrimming.CharacterEllipsis };

        public GelisBildirimi()
        {
            Width = 360;
            Background = Brushes.White;
            BorderBrush = new ImmutableSolidColorBrush(Color.FromRgb(187, 247, 208));
            BorderThickness = new Thickness(5, 1, 1, 1);
            CornerRadius = new CornerRadius(12);
            Padding = new Thickness(14, 12);
            IsVisible = false;
            BoxShadow = BoxShadows.Parse("0 6 18 0 #260F172A");
            var yazilar = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { lblBaslik, lblAlt } };
            var izgara = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(yazilar, 1);
            izgara.Children.Add(avatarYeri);
            izgara.Children.Add(yazilar);
            Child = izgara;
            _sayac.Tick += (s, e) => { _sayac.Stop(); IsVisible = false; };
        }

        public void Goster(string ad, string no, string alt)
        {
            avatarYeri.Children.Clear();
            avatarYeri.Children.Add(new Avatar(ad, no, 40));
            lblBaslik.Text = ad + " geldi";
            lblAlt.Text = alt;
            _sayac.Stop();
            _sayac.Start();
            IsVisible = true;
        }
    }
}
