using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Yoklama.Arayuz;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Kayıtlı bir öğrenciyi derslere eklemek için küçük pencere (öğrenci listesindeki "Derslere Ekle").
    /// Ekle'ye basılırsa true ile kapanır.
    /// </summary>
    public class DersSecimPenceresi : Window
    {
        private readonly DersSecimPaneli panel = new DersSecimPaneli();
        private readonly IOgrenciServisi _servis;
        private readonly OgrenciKayitIstegi _ogrenci;

        public DersSecimPenceresi(IOgrenciServisi servis, OgrenciKayitIstegi ogrenci)
        {
            _servis = servis ?? throw new ArgumentNullException(nameof(servis));
            _ogrenci = ogrenci ?? throw new ArgumentNullException(nameof(ogrenci));

            Title = "Derslere Ekle";
            Width = 400;
            Height = 440;
            CanResize = false;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            panel.Baslik = ogrenci.AdSoyad + " (" + ogrenci.OgrenciNo + ")";

            var btnTamam = new Button { Content = "Ekle", MinWidth = 92, IsDefault = true };
            btnTamam.Click += (s, e) => Tamam();
            Tema.BirincilYap(btnTamam);
            var btnIptal = new Button { Content = "İptal", MinWidth = 92, IsCancel = true };
            btnIptal.Click += (s, e) => Close(false);

            var dugmeler = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0),
                Children = { btnTamam, btnIptal }
            };
            DockPanel.SetDock(dugmeler, Dock.Bottom);
            Content = new DockPanel { Margin = new Thickness(16), Children = { dugmeler, panel } };
            Opened += async (s, e) => await panel.BaslatAsync(_servis, _ogrenci.OgrenciNo);
        }

        private void Tamam()
        {
            var secilenler = panel.YeniSecilenler;
            if (secilenler.Count > 0 && _servis is SunuculuOgrenciServisi sunuculu)
                sunuculu.DerslereEkle(_ogrenci.OgrenciNo, secilenler);
            Close(true);
        }
    }
}
