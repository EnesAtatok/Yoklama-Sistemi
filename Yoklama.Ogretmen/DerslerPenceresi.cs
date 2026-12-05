using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Yoklama.Arayuz;
using Yoklama.Ortak;

namespace Yoklama.Ogretmen
{
    /// <summary>Derslerim: her ders bir kart; oturum başlatma, açık oturuma geçme ve Excel raporu.</summary>
    public class DerslerPenceresi : SonucluPencere<PencereSonucu>
    {
        private readonly OgretmenIstemcisi _istemci;
        private readonly WrapPanel pnlDersler = new WrapPanel { Orientation = Orientation.Horizontal };
        private readonly Button btnYenile = new Button { Content = "Yenile" };
        private readonly Button btnCikis = new Button { Content = "Çıkış Yap" };
        private readonly Rozet rozetSunucu = new Rozet();
        private readonly DurumCubugu durumCubugu = new DurumCubugu();
        private bool _yukleniyor;

        public DerslerPenceresi(OgretmenIstemcisi istemci)
        {
            _istemci = istemci;
            ArayuzuKur();
            Opened += async (s, e) => await YukleAsync();
        }

        private void ArayuzuKur()
        {
            Title = "Yoklama Sistemi - Öğretmen";
            Width = 1020;
            Height = 680;
            MinWidth = 700;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var baslik = new BaslikCubugu("Yoklama Sistemi",
                "Öğretmen · " + _istemci.Ogretmen.AdSoyad + " (" + _istemci.Ogretmen.Eposta + ")");
            btnCikis.Click += (s, e) => Bitir(PencereSonucu.YenidenGiris);
            btnYenile.Click += async (s, e) => await YukleAsync();
            rozetSunucu.Margin = new Thickness(0, 0, 6, 0);
            baslik.Sag.Children.Add(rozetSunucu);
            baslik.Sag.Children.Add(btnYenile);
            baslik.Sag.Children.Add(btnCikis);
            rozetSunucu.Ayarla("Bağlanıyor", Tema.RozetGri);

            var ust = new StackPanel
            {
                Margin = new Thickness(8, 0, 0, 8),
                Children =
                {
                    new TextBlock { Text = "Derslerim", FontSize = Tema.YaziBuyukBaslik, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Ders başında oturumu başlatın; kamera tanıdıkça öğrenciler canlı ekranda görünür.", Foreground = Tema.SolukMetin, Margin = new Thickness(0, 4, 0, 0) }
                }
            };
            DockPanel.SetDock(ust, Dock.Top);

            Content = new DockPanel
            {
                Children =
                {
                    baslik, durumCubugu,
                    new DockPanel { Margin = new Thickness(14, 16, 14, 8), Children = { ust, new ScrollViewer { Content = pnlDersler } } }
                }
            };
        }

        private async Task YukleAsync()
        {
            if (_yukleniyor) return;
            _yukleniyor = true;
            btnYenile.IsEnabled = false;
            durumCubugu.Sol.Text = "Dersler alınıyor...";
            try
            {
                var dersler = await _istemci.DersleriGetirAsync();
                var oturumlar = await _istemci.OturumlariGetirAsync();
                var sayilar = await Task.WhenAll(dersler.Select(async d =>
                {
                    try { return (await _istemci.DersOgrencileriniGetirAsync(d.Id)).Count; }
                    catch (InvalidOperationException) { return -1; }
                }));

                pnlDersler.Children.Clear();
                for (int i = 0; i < dersler.Count; i++)
                {
                    var acik = oturumlar.FirstOrDefault(o => o.DersId == dersler[i].Id && o.Durum == OturumDurumu.Acik);
                    pnlDersler.Children.Add(DersKarti(dersler[i], acik, sayilar[i]));
                }

                rozetSunucu.Ayarla("Sunucu bağlı", Tema.RozetYesil);
                durumCubugu.Sol.Text = dersler.Count == 0
                    ? "Size atanmış ders yok."
                    : dersler.Count + " ders · son güncelleme " + DateTime.Now.ToString("HH:mm:ss");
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

        private Kart DersKarti(DersBilgisi ders, OturumDto acik, int ogrenciSayisi)
        {
            var rozetKod = new Rozet();
            rozetKod.Ayarla(ders.Kod, Tema.RozetMavi, nokta: false);
            var rozetDurum = new Rozet { HorizontalAlignment = HorizontalAlignment.Right };
            if (acik != null)
                rozetDurum.Ayarla("Oturum açık · " + Zaman.Yerel(acik.Baslangic).ToString("HH:mm"), Tema.RozetYesil);
            else
                rozetDurum.Ayarla("Oturum yok", Tema.RozetGri);
            var rozetler = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(rozetDurum, 1);
            rozetler.Children.Add(rozetKod);
            rozetler.Children.Add(rozetDurum);

            var btnAna = new Button { Content = acik != null ? "Canlı Ekrana Git" : "Oturumu Başlat", Height = 38, HorizontalAlignment = HorizontalAlignment.Stretch };
            btnAna.Click += async (s, e) => await OturumaGitAsync(ders, acik, btnAna);
            Tema.BirincilYap(btnAna);
            var btnRapor = new Button { Content = "Rapor", Height = 38, Width = 84, Margin = new Thickness(8, 0, 0, 0) };
            btnRapor.Click += async (s, e) => await RaporIndirAsync(ders, btnRapor);
            var dugmeler = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 14, 0, 0) };
            Grid.SetColumn(btnRapor, 1);
            dugmeler.Children.Add(btnAna);
            dugmeler.Children.Add(btnRapor);

            var icerik = new StackPanel
            {
                Children =
                {
                    rozetler,
                    new TextBlock { Text = ders.Ad, FontSize = Tema.YaziBaslik, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Height = 44, Margin = new Thickness(0, 12, 0, 0) },
                    new TextBlock { Text = ogrenciSayisi < 0 ? "Öğrenci sayısı alınamadı" : ogrenciSayisi + " kayıtlı öğrenci", Foreground = Tema.SolukMetin, Margin = new Thickness(0, 6, 0, 0) },
                    dugmeler
                }
            };
            return new Kart(null, icerik) { Width = 306, Margin = new Thickness(8), Padding = new Thickness(14) };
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
                btn.IsEnabled = false;
                try
                {
                    oturumId = (await _istemci.OturumBaslatAsync(ders.Id)).Id;
                }
                catch (OturumSuresiDolduException ex)
                {
                    await OturumBittiAsync(ex);
                    return;
                }
                catch (InvalidOperationException ex)
                {
                    await Mesaj.Goster(this, ex.Message, "Oturum başlatılamadı", MesajTuru.Uyari);
                    btn.IsEnabled = true;
                    await YukleAsync(); // başka yerden açılmış olabilir
                    return;
                }
            }

            var sonuc = await new OturumPenceresi(_istemci, oturumId).ShowDialog<PencereSonucu>(this);
            if (sonuc == PencereSonucu.YenidenGiris)
            {
                Bitir(PencereSonucu.YenidenGiris); // token süresi doldu: girişe dön
                return;
            }
            await YukleAsync();
        }

        private async Task RaporIndirAsync(DersBilgisi ders, Button btn)
        {
            btn.IsEnabled = false;
            try
            {
                var (icerik, dosyaAdi) = await _istemci.RaporExcelGetirAsync(ders.Id);
                var dosya = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = ders.Kod + " yoklama raporu",
                    SuggestedFileName = dosyaAdi,
                    DefaultExtension = "xlsx",
                    ShowOverwritePrompt = true,
                    FileTypeChoices = new List<FilePickerFileType>
                    {
                        new FilePickerFileType("Excel dosyası") { Patterns = new[] { "*.xlsx" }, AppleUniformTypeIdentifiers = new[] { "org.openxmlformats.spreadsheetml.sheet" } }
                    }
                });
                if (dosya == null) return;

                await using (var akis = await dosya.OpenWriteAsync())
                {
                    akis.SetLength(0);
                    await akis.WriteAsync(icerik);
                }
                string yol = dosya.TryGetLocalPath();
                durumCubugu.Sol.Text = "Rapor kaydedildi: " + (yol ?? dosya.Name);
                if (yol != null && await Mesaj.Onayla(this, "Rapor kaydedildi. Şimdi açılsın mı?", "Rapor", MesajTuru.Basari))
                    Process.Start(new ProcessStartInfo(yol) { UseShellExecute = true });
            }
            catch (OturumSuresiDolduException ex)
            {
                await OturumBittiAsync(ex);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is System.ComponentModel.Win32Exception)
            {
                await Mesaj.Goster(this, ex.Message, "Rapor alınamadı", MesajTuru.Uyari);
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async Task OturumBittiAsync(OturumSuresiDolduException ex)
        {
            await Mesaj.Goster(this, ex.Message, "Yeniden giriş");
            Bitir(PencereSonucu.YenidenGiris);
        }
    }
}
