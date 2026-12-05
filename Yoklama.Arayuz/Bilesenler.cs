using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Yoklama.Arayuz
{
    /// <summary>Beyaz, yuvarlak köşeli, ince kenarlı kart. Başlık verilirse sol üstte küçük gri yazıyla görünür.</summary>
    public class Kart : Border
    {
        private readonly TextBlock _baslik = new TextBlock
        {
            FontSize = Tema.YaziKucuk,
            FontWeight = FontWeight.SemiBold,
            Foreground = Tema.SolukMetin,
            Margin = new Thickness(0, 0, 0, 10)
        };
        private readonly DockPanel _govde = new DockPanel();

        public Kart(string baslik = null, Control icerik = null)
        {
            Background = Tema.Kart;
            BorderBrush = Tema.KartKenar;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(12);
            Padding = new Thickness(14, 10, 14, 14);
            DockPanel.SetDock(_baslik, Dock.Top);
            _govde.Children.Add(_baslik);
            Baslik = baslik;
            Child = _govde;
            if (icerik != null) Icerik = icerik;
        }

        public string Baslik
        {
            get => _baslik.Text;
            set
            {
                _baslik.Text = value;
                _baslik.IsVisible = !string.IsNullOrEmpty(value);
            }
        }

        /// <summary>Başlığın altını dolduran içerik.</summary>
        public Control Icerik
        {
            get => _govde.Children.Count > 1 ? _govde.Children[1] : null;
            set
            {
                while (_govde.Children.Count > 1) _govde.Children.RemoveAt(1);
                if (value != null) _govde.Children.Add(value);
            }
        }
    }

    /// <summary>Hap biçimli durum rozeti: renkli nokta + yazı. Genişliği yazıya göre ayarlanır.</summary>
    public class Rozet : Border
    {
        private readonly Ellipse _nokta = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _yazi = new TextBlock { FontSize = Tema.YaziKucuk, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };

        public Rozet()
        {
            Height = 26;
            CornerRadius = new CornerRadius(13);
            Padding = new Thickness(10, 0);
            VerticalAlignment = VerticalAlignment.Center;
            HorizontalAlignment = HorizontalAlignment.Left;
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _nokta, _yazi } };
            Ayarla("", Tema.RozetGri);
        }

        public string Metin => _yazi.Text;

        /// <summary>Rozetin yazısını ve rengini değiştirir. <paramref name="nokta"/> false ise renkli nokta gizlenir.</summary>
        public void Ayarla(string metin, RozetRenk renk, bool nokta = true)
        {
            _yazi.Text = metin;
            _yazi.Foreground = renk.Yazi;
            _nokta.Fill = renk.Nokta;
            _nokta.IsVisible = nokta;
            Background = renk.Zemin;
        }
    }

    /// <summary>Mavi kare "YS" logosu (öğretmen panelindekiyle aynı).</summary>
    public class Logo : Border
    {
        public Logo(double boyut = 34)
        {
            Width = Height = boyut;
            CornerRadius = new CornerRadius(boyut * 0.28);
            Background = Tema.Birincil;
            Child = new TextBlock
            {
                Text = "YS",
                Foreground = Brushes.White,
                FontWeight = FontWeight.SemiBold,
                FontSize = boyut * 0.42,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }

    /// <summary>Açma/kapama anahtarı: yazı solda, anahtar sağda.</summary>
    public class Anahtar : Grid
    {
        private readonly TextBlock _yazi = new TextBlock { FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        private readonly ToggleSwitch _anahtar = new ToggleSwitch
        {
            OnContent = null,
            OffContent = null,
            MinWidth = 0,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand)
        };

        public Anahtar(string metin)
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto");
            _yazi.Text = metin;
            SetColumn(_anahtar, 1);
            Children.Add(_yazi);
            Children.Add(_anahtar);
            _anahtar.IsCheckedChanged += (s, e) => Degisti?.Invoke(this, EventArgs.Empty);
            PropertyChanged += (s, e) =>
            {
                if (e.Property == IsEnabledProperty) _yazi.Foreground = IsEnabled ? Tema.Metin : Tema.PasifMetin;
            };
        }

        public bool Acik
        {
            get => _anahtar.IsChecked == true;
            set => _anahtar.IsChecked = value;
        }

        public string Metin
        {
            get => _yazi.Text;
            set => _yazi.Text = value;
        }

        /// <summary>Anahtar açıldı ya da kapandı (kodla değiştirilince de çalışır).</summary>
        public event EventHandler Degisti;
    }

    /// <summary>Yuvarlak uçlu ince ilerleme çubuğu (0..1).</summary>
    public class IlerlemeCubugu : Control
    {
        private double _oran;

        public IlerlemeCubugu()
        {
            Height = 8;
        }

        public double Oran
        {
            get => _oran;
            set { _oran = Math.Max(0, Math.Min(1, value)); InvalidateVisual(); }
        }

        public override void Render(DrawingContext ctx)
        {
            double h = Bounds.Height, r = h / 2;
            ctx.DrawRectangle(Tema.PasifArka, null, new Rect(0, 0, Bounds.Width, h), r, r);
            if (_oran <= 0) return;
            ctx.DrawRectangle(Tema.Basari, null, new Rect(0, 0, Math.Max(h, _oran * Bounds.Width), h), r, r);
        }
    }

    /// <summary>
    /// Baş harfli yuvarlak avatar. Renk öğrenci numarasından seçilir; web panel
    /// (Yoklama.Panel/src/components/Avatar.tsx) aynı paleti ve aynı hesabı kullanır.
    /// </summary>
    public class Avatar : Border
    {
        private static readonly (IBrush zemin, IBrush yazi)[] Paletler =
        {
            (R(219, 234, 254), R(30, 64, 175)),
            (R(243, 232, 255), R(107, 33, 168)),
            (R(254, 243, 199), R(146, 64, 14)),
            (R(220, 252, 231), R(22, 101, 52)),
            (R(252, 231, 243), R(157, 23, 77)),
            (R(204, 251, 241), R(17, 94, 89)),
        };

        public Avatar(string ad, string no, double boyut = 32)
        {
            int toplam = 0;
            foreach (char ch in no ?? "") toplam += ch; // aynı öğrenci her açılışta aynı renk
            var (zemin, yazi) = Paletler[toplam % Paletler.Length];
            Width = Height = boyut;
            CornerRadius = new CornerRadius(boyut / 2);
            Background = zemin;
            Child = new TextBlock
            {
                Text = BasHarfler(ad),
                Foreground = yazi,
                FontSize = boyut * 0.36,
                FontWeight = FontWeight.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static string BasHarfler(string ad)
        {
            if (string.IsNullOrWhiteSpace(ad)) return "?";
            var parcalar = ad.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string ilk = parcalar[0].Substring(0, 1);
            string son = parcalar.Length > 1 ? parcalar[parcalar.Length - 1].Substring(0, 1) : "";
            return (ilk + son).ToUpper(new CultureInfo("tr-TR"));
        }

        private static IBrush R(byte r, byte g, byte b) => new ImmutableSolidColorBrush(Color.FromRgb(r, g, b));
    }

    /// <summary>
    /// Pencerenin üstündeki beyaz başlık çubuğu (52 px): solda logo, başlık ve alt başlık, altta ince çizgi.
    /// Sağ tarafa rozet ya da buton eklemek için <see cref="Sag"/>'a kontrol eklenir (soldan sağa sıralanır).
    /// </summary>
    public class BaslikCubugu : Border
    {
        public BaslikCubugu(string baslik, string altBaslik)
        {
            Background = Tema.Kart;
            BorderBrush = Tema.KartKenar;
            BorderThickness = new Thickness(0, 0, 0, 1);
            Height = 56;
            Padding = new Thickness(14, 0, 16, 0);
            DockPanel.SetDock(this, Dock.Top);

            Baslik = new TextBlock { Text = baslik, FontSize = Tema.YaziBaslik, FontWeight = FontWeight.SemiBold };
            AltBaslik = new TextBlock { Text = altBaslik, FontSize = Tema.YaziKucuk, Foreground = Tema.SolukMetin };
            Sag = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };

            var yazilar = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 16, 0), Children = { Baslik, AltBaslik } };
            var izgara = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            var logo = new Logo { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(yazilar, 1);
            Grid.SetColumn(Sag, 2);
            izgara.Children.Add(logo);
            izgara.Children.Add(yazilar);
            izgara.Children.Add(Sag);
            Child = izgara;
        }

        public TextBlock Baslik { get; }
        public TextBlock AltBaslik { get; }
        public StackPanel Sag { get; }
    }

    /// <summary>Pencerenin altındaki ince durum çubuğu: solda durum, sağda ek bilgi.</summary>
    public class DurumCubugu : Border
    {
        public DurumCubugu()
        {
            Background = Tema.Kart;
            BorderBrush = Tema.KartKenar;
            BorderThickness = new Thickness(0, 1, 0, 0);
            Height = 30;
            Padding = new Thickness(16, 0);
            DockPanel.SetDock(this, Dock.Bottom);

            Sol = new TextBlock { FontSize = Tema.YaziKucuk, Foreground = Tema.SolukMetin, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Sag = new TextBlock { FontSize = Tema.YaziKucuk, Foreground = Tema.SolukMetin, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            var izgara = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(Sag, 1);
            izgara.Children.Add(Sol);
            izgara.Children.Add(Sag);
            Child = izgara;
        }

        public TextBlock Sol { get; }
        public TextBlock Sag { get; }
    }

    /// <summary>"Son gelenler" listesindeki satır.</summary>
    public class SonGelen
    {
        public SonGelen(string ad, string no, DateTime zaman)
        {
            Ad = ad;
            No = no;
            Zaman = zaman;
        }

        public string Ad { get; }
        public string No { get; }
        public DateTime Zaman { get; }
    }

    /// <summary>Baş harfli avatar, ad, numara ve saat gösteren liste. Boşken ortada açıklama yazısı görünür.</summary>
    public class SonGelenListesi : Panel
    {
        private readonly ObservableCollection<SonGelen> _satirlar = new ObservableCollection<SonGelen>();
        private readonly TextBlock _bos = new TextBlock
        {
            Foreground = Tema.PasifMetin,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16)
        };

        public SonGelenListesi(string bosMetin)
        {
            _bos.Text = bosMetin;
            var liste = new ItemsControl { ItemsSource = _satirlar, ItemTemplate = new FuncDataTemplate<SonGelen>((s, _) => Satir(s)) };
            Children.Add(new ScrollViewer { Content = liste, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
            Children.Add(_bos);
        }

        public int Sayi => _satirlar.Count;

        public void BasaEkle(SonGelen s)
        {
            _satirlar.Insert(0, s);
            _bos.IsVisible = false;
        }

        /// <summary>Listeyi verilen sırayla yeniden doldurur.</summary>
        public void Doldur(IEnumerable<SonGelen> satirlar)
        {
            _satirlar.Clear();
            foreach (var s in satirlar) _satirlar.Add(s);
            _bos.IsVisible = _satirlar.Count == 0;
        }

        public void Temizle() => Doldur(Array.Empty<SonGelen>());

        private static Control Satir(SonGelen s)
        {
            if (s == null) return new Panel();
            var yazilar = new StackPanel
            {
                Margin = new Thickness(10, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = s.Ad, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = s.No, FontSize = Tema.YaziKucuk, Foreground = Tema.SolukMetin }
                }
            };
            var saat = new TextBlock
            {
                Text = s.Zaman.ToString("HH:mm"),
                FontSize = Tema.YaziKucuk,
                Foreground = Tema.SolukMetin,
                VerticalAlignment = VerticalAlignment.Center
            };
            var izgara = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(6, 7) };
            Grid.SetColumn(yazilar, 1);
            Grid.SetColumn(saat, 2);
            izgara.Children.Add(new Avatar(s.Ad, s.No));
            izgara.Children.Add(yazilar);
            izgara.Children.Add(saat);
            return new Border { BorderBrush = Tema.Ayirac, BorderThickness = new Thickness(0, 0, 0, 1), Child = izgara };
        }
    }
}
