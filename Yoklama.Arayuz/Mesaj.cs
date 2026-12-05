using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Yoklama.Arayuz
{
    public enum MesajTuru { Bilgi, Basari, Uyari, Hata, Soru }

    /// <summary>
    /// Bilgi ve onay pencereleri (Windows Forms'taki MessageBox'ın karşılığı; Avalonia'da hazır yok).
    /// Sahip pencere görünürse onun üstünde modal açılır, değilse ortada tek başına.
    /// </summary>
    public static class Mesaj
    {
        /// <summary>Tek "Tamam" düğmeli bilgi penceresi.</summary>
        public static Task Goster(Window sahip, string metin, string baslik, MesajTuru tur = MesajTuru.Bilgi) =>
            AcAsync(sahip, metin, baslik, tur, "Tamam", null, tehlikeli: false);

        /// <summary>Evet / Hayır penceresi. Varsayılan (Enter) "Hayır"dır; Evet'e basılırsa true döner.</summary>
        public static Task<bool> Onayla(Window sahip, string metin, string baslik, MesajTuru tur = MesajTuru.Soru,
            string evet = "Evet", string hayir = "Hayır", bool tehlikeli = false) =>
            AcAsync(sahip, metin, baslik, tur, evet, hayir, tehlikeli);

        private static async Task<bool> AcAsync(Window sahip, string metin, string baslik, MesajTuru tur,
            string evetMetni, string hayirMetni, bool tehlikeli)
        {
            bool sonuc = false;
            var pencere = new Window
            {
                Title = baslik,
                SizeToContent = SizeToContent.WidthAndHeight,
                CanResize = false,
                ShowInTaskbar = sahip == null,
                WindowStartupLocation = sahip != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                MinWidth = 340,
                MaxWidth = 520
            };

            var evet = new Button { Content = evetMetni, MinWidth = 90, IsDefault = hayirMetni == null };
            evet.Click += (s, e) => { sonuc = true; pencere.Close(); };
            if (hayirMetni == null) Tema.BirincilYap(evet);
            else if (tehlikeli) Tema.TehlikeYap(evet);
            else Tema.BirincilYap(evet);

            var dugmeler = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            if (hayirMetni != null)
            {
                // Geri alınamayan işlemlerde Enter yanlışlıkla onaylamasın: varsayılan "Hayır"
                var hayir = new Button { Content = hayirMetni, MinWidth = 90, IsDefault = true, IsCancel = true };
                hayir.Click += (s, e) => pencere.Close();
                dugmeler.Children.Add(evet);
                dugmeler.Children.Add(hayir);
            }
            else
            {
                evet.IsCancel = true;
                dugmeler.Children.Add(evet);
            }

            var (simge, zemin, renk) = Simge(tur);
            var simgeKutusu = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Background = zemin,
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = simge,
                    Foreground = renk,
                    FontWeight = FontWeight.Bold,
                    FontSize = 17,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            var yazilar = new StackPanel
            {
                Margin = new Thickness(14, 0, 0, 0),
                Children =
                {
                    new TextBlock { Text = baslik, FontSize = Tema.YaziBaslik, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 6) },
                    new TextBlock { Text = metin, TextWrapping = TextWrapping.Wrap, MaxWidth = 400, LineHeight = 19 }
                }
            };
            var ust = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(yazilar, 1);
            ust.Children.Add(simgeKutusu);
            ust.Children.Add(yazilar);

            pencere.Content = new StackPanel { Margin = new Thickness(22, 20), Children = { ust, dugmeler } };

            if (sahip != null && sahip.IsVisible)
            {
                await pencere.ShowDialog(sahip);
            }
            else
            {
                var bitti = new TaskCompletionSource<bool>();
                pencere.Closed += (s, e) => bitti.TrySetResult(true);
                pencere.Show();
                await bitti.Task;
            }
            return sonuc;
        }

        private static (string simge, IBrush zemin, IBrush renk) Simge(MesajTuru tur)
        {
            switch (tur)
            {
                case MesajTuru.Basari: return ("✓", R(220, 252, 231), R(22, 163, 74));
                case MesajTuru.Uyari: return ("!", R(254, 243, 199), R(180, 83, 9));
                case MesajTuru.Hata: return ("✕", R(254, 226, 226), R(220, 38, 38));
                case MesajTuru.Soru: return ("?", R(219, 234, 254), R(37, 99, 235));
                default: return ("i", R(219, 234, 254), R(37, 99, 235));
            }
        }

        private static IBrush R(byte r, byte g, byte b) => new ImmutableSolidColorBrush(Color.FromRgb(r, g, b));
    }
}
