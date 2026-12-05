using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Yoklama.Arayuz;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Öğrencinin gireceği dersleri seçtiren bölüm (kayıt ekranında ve öğrenci listesindeki "Derslere Ekle"de).
    /// Dersler sunucudan alınır. Öğrencinin zaten kayıtlı olduğu dersler işaretli gelir ve kaldırılamaz:
    /// dersten çıkarma öğretmenin işidir (panel).
    /// </summary>
    public class DersSecimPaneli : DockPanel
    {
        private readonly TextBlock lblBaslik = new TextBlock { Text = "Dersler", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        private readonly StackPanel lstDersler = new StackPanel { Spacing = 2 };
        private readonly TextBlock lblDurum = Tema.Aciklama();
        private readonly Button btnYenile = new Button { Content = "Dersleri Yenile", HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 8, 0, 0) };
        private readonly List<(CheckBox kutu, Secenek secenek)> _secenekler = new List<(CheckBox, Secenek)>();

        private SunuculuOgrenciServisi _servis;
        private string _ogrenciNo;
        private bool _yukleniyor;

        public DersSecimPaneli()
        {
            btnYenile.Click += async (s, e) => await YukleAsync();
            lblDurum.MinHeight = 40;
            lblDurum.Margin = new Thickness(0, 6, 0, 0);
            SetDock(lblBaslik, Dock.Top);
            SetDock(lblDurum, Dock.Bottom);
            SetDock(btnYenile, Dock.Bottom);
            Children.Add(lblBaslik);
            Children.Add(lblDurum);
            Children.Add(btnYenile);
            Children.Add(new Border
            {
                BorderBrush = Tema.Kenar,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Background = Tema.Kart,
                Padding = new Thickness(8, 4),
                Child = new ScrollViewer { Content = lstDersler }
            });
        }

        public string Baslik
        {
            get => lblBaslik.Text;
            set => lblBaslik.Text = value;
        }

        /// <summary>Kayıtlı olmadığı halde işaretlenen dersler (eklenecekler).</summary>
        public IReadOnlyList<DersOzeti> YeniSecilenler =>
            _secenekler.Where(x => x.kutu.IsChecked == true && !x.secenek.Kayitli).Select(x => x.secenek.Ders).ToList();

        /// <summary>Dersleri yükler. <paramref name="ogrenciNo"/> verilirse öğrencinin kayıtlı olduğu dersler işaretlenir.</summary>
        public Task BaslatAsync(IOgrenciServisi servis, string ogrenciNo)
        {
            _servis = servis as SunuculuOgrenciServisi;
            _ogrenciNo = ogrenciNo?.Trim();
            return YukleAsync();
        }

        private async Task YukleAsync()
        {
            if (_yukleniyor) return;
            var istemci = _servis?.Istemci;
            if (istemci == null)
            {
                Doldur(new List<Secenek>(), new HashSet<int>());
                lblDurum.Text = "Sunucu ayarı yok; ders seçilemiyor. Öğretmen panelden derse ekleyebilir.";
                btnYenile.IsEnabled = false;
                return;
            }

            _yukleniyor = true;
            btnYenile.IsEnabled = false;
            lblDurum.Text = "Dersler alınıyor...";
            // Yeniden yüklemede kullanıcının işaretledikleri korunsun
            var oncekiSecim = new HashSet<int>(YeniSecilenler.Select(d => d.Id));
            try
            {
                var dersler = await istemci.DersleriGetirAsync();
                var kayitli = new HashSet<int>();
                if (!string.IsNullOrEmpty(_ogrenciNo))
                {
                    var listeler = await Task.WhenAll(dersler.Select(async d =>
                        (d.Id, ogrenciler: await istemci.DersOgrencileriniGetirAsync(d.Id))));
                    foreach (var (id, ogrenciler) in listeler)
                        if (ogrenciler.Any(o => o.OgrenciNo == _ogrenciNo)) kayitli.Add(id);
                    foreach (var id in _servis.BekleyenDersler(_ogrenciNo)) oncekiSecim.Add(id);
                }

                Doldur(dersler.OrderBy(d => d.Kod, StringComparer.Ordinal).Select(d => new Secenek(d, kayitli.Contains(d.Id))).ToList(),
                    oncekiSecim);

                lblDurum.Text = dersler.Count == 0
                    ? "Sunucuda ders yok."
                    : kayitli.Count > 0
                        ? "\"(kayıtlı)\" derslerden çıkarma öğretmen panelinden yapılır."
                        : "Öğrencinin gireceği dersleri işaretleyin.";
            }
            catch (InvalidOperationException ex)
            {
                lblDurum.Text = ex.Message + " Öğretmen panelden derse ekleyebilir.";
            }
            finally
            {
                _yukleniyor = false;
                btnYenile.IsEnabled = true;
            }
        }

        private void Doldur(List<Secenek> secenekler, HashSet<int> isaretli)
        {
            _secenekler.Clear();
            lstDersler.Children.Clear();
            foreach (var s in secenekler)
            {
                // Zaten kayıtlı olduğu dersten burada çıkarılamaz: işaretli ve pasif
                var kutu = new CheckBox { Content = s.ToString(), IsChecked = s.Kayitli || isaretli.Contains(s.Ders.Id), IsEnabled = !s.Kayitli };
                _secenekler.Add((kutu, s));
                lstDersler.Children.Add(kutu);
            }
        }

        private sealed class Secenek
        {
            public Secenek(DersOzeti ders, bool kayitli) { Ders = ders; Kayitli = kayitli; }
            public DersOzeti Ders { get; }
            public bool Kayitli { get; }
            public override string ToString() => Ders + (Kayitli ? "  (kayıtlı)" : "");
        }
    }
}
