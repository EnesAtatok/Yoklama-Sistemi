using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Yoklama.Arayuz;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Kamera bilgisayarındaki öğrenci listesi: yeni öğrenci kaydı, derslere ekleme ve öğrenci silme (KVKK).
    /// Ana ekrandaki "Öğrenciler" düğmesi bu ekranı açar.
    /// </summary>
    public class OgrenciListesiPenceresi : Window
    {
        private const string Kolonlar = "110,190,130,50,*";

        private readonly ObservableCollection<Satir> _satirlar = new ObservableCollection<Satir>();
        private readonly ListBox liste = new ListBox();
        private readonly Button btnYeni = new Button { Content = "Yeni Öğrenci Kaydı", HorizontalAlignment = HorizontalAlignment.Stretch, Height = 38 };
        private readonly Button btnDersler = new Button { Content = "Derslere Ekle...", HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = false };
        private readonly Button btnSil = new Button { Content = "Seçili Öğrenciyi Sil", HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = false };
        private readonly Button btnKapat = new Button { Content = "Kapat", HorizontalAlignment = HorizontalAlignment.Stretch, IsCancel = true };
        private readonly TextBlock lblDurum = Tema.Aciklama();

        private readonly BusinessRecognition _tanima;
        private readonly IOgrenciServisi _servis;
        private readonly OgrenciSilici _silici;

        public OgrenciListesiPenceresi(BusinessRecognition tanima, IOgrenciServisi servis)
        {
            _tanima = tanima ?? throw new ArgumentNullException(nameof(tanima));
            _servis = servis ?? throw new ArgumentNullException(nameof(servis));
            _silici = new OgrenciSilici(tanima, servis);

            ArayuzuKur();
            Opened += (s, e) => ListeyiYenile();
        }

        private void ArayuzuKur()
        {
            Title = "Öğrenciler";
            Width = 900;
            Height = 520;
            MinWidth = 760;
            MinHeight = 400;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            // Tablo: başlık satırı + satırlar
            var basliklar = new Grid { ColumnDefinitions = new ColumnDefinitions(Kolonlar), Margin = new Thickness(12, 8, 12, 6) };
            string[] adlar = { "ÖĞRENCİ NO", "AD SOYAD", "RIZA TARİHİ", "YÜZ", "DERSLER" };
            for (int i = 0; i < adlar.Length; i++)
            {
                var b = new TextBlock { Text = adlar[i], FontSize = Tema.YaziMini, FontWeight = FontWeight.SemiBold, Foreground = Tema.PasifMetin };
                Grid.SetColumn(b, i);
                basliklar.Children.Add(b);
            }
            DockPanel.SetDock(basliklar, Dock.Top);
            liste.ItemsSource = _satirlar;
            liste.SelectionMode = SelectionMode.Single;
            liste.ItemTemplate = new FuncDataTemplate<Satir>((s, _) => SatirGorunumu());
            liste.SelectionChanged += (s, e) => ButonlariGuncelle();
            liste.DoubleTapped += (s, e) => { if (btnDersler.IsEnabled) DerslereEkle(); };
            var tablo = new Kart(null, new DockPanel { Children = { basliklar, liste } }) { Padding = new Thickness(0, 4, 0, 4) };

            btnYeni.Click += async (s, e) => await YeniKayitAsync();
            btnDersler.Click += (s, e) => DerslereEkle();
            btnSil.Click += async (s, e) => await SilAsync();
            btnKapat.Click += (s, e) => Close();
            Tema.BirincilYap(btnYeni);
            Tema.TehlikeYap(btnSil);

            DockPanel.SetDock(btnKapat, Dock.Bottom);
            var sag = new DockPanel
            {
                Width = 180,
                Margin = new Thickness(16, 0, 0, 0),
                Children =
                {
                    btnKapat,
                    new StackPanel { Spacing = 10, Children = { btnYeni, btnDersler, btnSil, lblDurum } }
                }
            };
            DockPanel.SetDock(sag, Dock.Right);

            Content = new DockPanel
            {
                Children =
                {
                    new BaslikCubugu("Öğrenciler", "Kayıt, derslere ekleme ve silme (KVKK). Silme geri alınamaz."),
                    new DockPanel { Margin = new Thickness(16), Children = { sag, tablo } }
                }
            };
        }

        private static Control SatirGorunumu()
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Kolonlar), Margin = new Thickness(0, 4) };
            string[] alanlar = { nameof(Satir.No), nameof(Satir.AdSoyad), nameof(Satir.Riza), nameof(Satir.Yuz), nameof(Satir.Dersler) };
            for (int i = 0; i < alanlar.Length; i++)
            {
                var t = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                t.Bind(TextBlock.TextProperty, new Binding(alanlar[i]));
                if (i == 1) t.FontWeight = FontWeight.SemiBold;
                if (i == 3) t.HorizontalAlignment = HorizontalAlignment.Right;
                Grid.SetColumn(t, i);
                g.Children.Add(t);
            }
            return g;
        }

        /// <summary>Kayıt dosyasını yeniden okur ve listeyi doldurur.</summary>
        private void ListeyiYenile()
        {
            _satirlar.Clear();
            try
            {
                var ogrenciler = _servis.Listele().OrderBy(o => o.OgrenciNo, StringComparer.Ordinal).ToList();
                foreach (var o in ogrenciler)
                    _satirlar.Add(new Satir(o, _silici.YuzDosyalari(o.OgrenciNo).Count));
                lblDurum.Text = "Kayıtlı öğrenci: " + ogrenciler.Count +
                                "\nToplam yüz görüntüsü: " + _tanima.Classifier.FaceCount;
            }
            catch (InvalidOperationException ex) // kayıt dosyası bozuk
            {
                lblDurum.Text = ex.Message;
                btnYeni.IsEnabled = false;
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
                if (!IsVisible) return;

                var kodlar = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var (ders, ogrenciler) in kayitlar.OrderBy(k => k.ders.Kod, StringComparer.Ordinal))
                    foreach (var o in ogrenciler)
                    {
                        if (!kodlar.TryGetValue(o.OgrenciNo, out var l)) kodlar[o.OgrenciNo] = l = new List<string>();
                        l.Add(ders.Kod);
                    }

                foreach (var satir in _satirlar)
                {
                    var no = satir.Ogrenci.OgrenciNo;
                    var metin = kodlar.TryGetValue(no, out var l) ? new List<string>(l) : new List<string>();
                    foreach (var id in sunuculu.BekleyenDersler(no))
                    {
                        var d = dersler.FirstOrDefault(x => x.Id == id);
                        if (d != null && !metin.Contains(d.Kod)) metin.Add(d.Kod + "*");
                    }
                    satir.Dersler = metin.Count > 0 ? string.Join(", ", metin) : "—";
                }
            }
            catch (InvalidOperationException ex)
            {
                if (IsVisible) lblDurum.Text += "\n\nDersler alınamadı: " + ex.Message;
            }
        }

        private Satir Secili => liste.SelectedItem as Satir;

        private void ButonlariGuncelle()
        {
            btnSil.IsEnabled = Secili != null;
            btnDersler.IsEnabled = Secili != null && _servis is SunuculuOgrenciServisi s && s.Istemci != null;
        }

        private async void DerslereEkle()
        {
            if (Secili == null) return;
            if (await new DersSecimPenceresi(_servis, Secili.Ogrenci).ShowDialog<bool>(this)) ListeyiYenile();
        }

        private async Task YeniKayitAsync()
        {
            await new OgrenciKayitPenceresi(_tanima, _servis).ShowDialog(this);
            ListeyiYenile();
        }

        private async Task SilAsync()
        {
            if (Secili == null) return;
            var ogrenci = Secili.Ogrenci;
            int yuzSayisi = _silici.YuzDosyalari(ogrenci.OgrenciNo).Count;

            bool onay = await Mesaj.Onayla(this,
                ogrenci.AdSoyad + " (" + ogrenci.OgrenciNo + ") silinecek:\n\n" +
                "• " + yuzSayisi + " yüz görüntüsü\n" +
                "• öğrenci kaydı ve rıza bilgisi\n" +
                (_servis is SunuculuOgrenciServisi
                    ? "• sunucudaki kaydı, ders kayıtları ve bütün yoklama geçmişi\n  (sunucuya ulaşılamazsa ulaşılınca silinir)\n\n"
                    : "\n") +
                "Öğrenci artık kamerada tanınmayacak. Bu işlem geri alınamaz.\nDevam edilsin mi?",
                "Öğrenciyi Sil", MesajTuru.Uyari, evet: "Sil", hayir: "Vazgeç", tehlikeli: true);
            if (!onay) return;

            Cursor = new Cursor(StandardCursorType.Wait);
            try
            {
                var sonuc = _silici.Sil(ogrenci.OgrenciNo);
                Cursor = Cursor.Default;

                string mesaj = ogrenci.AdSoyad + " (" + ogrenci.OgrenciNo + ") silindi.\n" +
                               sonuc.SilinenYuzSayisi + " yüz görüntüsü silindi.";
                if (sonuc.ModelEgitimHatasi)
                    mesaj += "\n\nTanıma modeli yeniden eğitilemedi. Ayarlar ekranından 'Modeli Yeniden Eğit'e basın.";
                await Mesaj.Goster(this, mesaj, "Silindi", sonuc.ModelEgitimHatasi ? MesajTuru.Uyari : MesajTuru.Basari);
            }
            catch (Exception ex) // dosya silinemedi ya da kayıt dosyası bozuk
            {
                Cursor = Cursor.Default;
                await Mesaj.Goster(this, "Silme tamamlanamadı: " + ex.Message, "Hata", MesajTuru.Hata);
            }
            ListeyiYenile();
        }

        /// <summary>Listedeki bir öğrenci; Dersler sütunu sunucudan sonradan gelir.</summary>
        public sealed class Satir : INotifyPropertyChanged
        {
            private string _dersler = "";

            public Satir(OgrenciKayitIstegi ogrenci, int yuz)
            {
                Ogrenci = ogrenci;
                Yuz = yuz.ToString();
            }

            public OgrenciKayitIstegi Ogrenci { get; }
            public string No => Ogrenci.OgrenciNo;
            public string AdSoyad => Ogrenci.AdSoyad;
            public string Riza => Ogrenci.RizaVerildi ? Ogrenci.RizaTarihi.ToString("dd.MM.yyyy HH:mm") : "Yok";
            public string Yuz { get; }

            public string Dersler
            {
                get => _dersler;
                set { _dersler = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Dersler))); }
            }

            public event PropertyChangedEventHandler PropertyChanged;
        }
    }
}
