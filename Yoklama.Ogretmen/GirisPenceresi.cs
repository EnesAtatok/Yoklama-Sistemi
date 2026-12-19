using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Yoklama.Arayuz;

namespace Yoklama.Ogretmen
{
    /// <summary>Öğretmen girişi (POST /api/auth/giris). Giriş başarılıysa true ile kapanır.</summary>
    public class GirisPenceresi : SonucluPencere<bool>
    {
        private readonly OgretmenIstemcisi _istemci;
        private readonly TextBox txtEposta = new TextBox { Watermark = "ornek@okul.edu.tr", FontSize = 14 };
        private readonly TextBox txtSifre = new TextBox { PasswordChar = '•', FontSize = 14 };
        private readonly Button btnGiris = new Button { Content = "Giriş Yap", HorizontalAlignment = HorizontalAlignment.Stretch, Height = 42, IsDefault = true };
        private readonly TextBlock lblHata = new TextBlock { Foreground = Tema.Tehlike, FontSize = Tema.YaziKucuk, TextWrapping = TextWrapping.Wrap, MinHeight = 34, Margin = new Thickness(0, 6, 0, 4) };

        public GirisPenceresi(OgretmenIstemcisi istemci)
        {
            _istemci = istemci;
            ArayuzuKur();
        }

        private void ArayuzuKur()
        {
            Title = "Yoklama Sistemi - Öğretmen Girişi";
            Width = 440;
            Height = 500;
            CanResize = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            btnGiris.Click += async (s, e) => await GirisYapAsync();
            Tema.BirincilYap(btnGiris);

            var icerik = new StackPanel
            {
                Margin = new Thickness(16, 18, 16, 6),
                Children =
                {
                    new Logo(44) { HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = "Öğretmen / Müdür Girişi", FontSize = Tema.YaziBuyukBaslik, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 2) },
                    new TextBlock { Text = "Yüz tanımalı yoklama sistemi", Foreground = Tema.SolukMetin, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 20) },
                    Tema.Etiket("E-posta"), txtEposta,
                    new Border { Height = 12 },
                    Tema.Etiket("Şifre"), txtSifre,
                    lblHata,
                    btnGiris,
                    new TextBlock
                    {
                        Text = "Sunucu: " + _istemci.Adres.TrimEnd('/'),
                        Foreground = Tema.PasifMetin,
                        FontSize = Tema.YaziKucuk,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 14, 0, 0)
                    }
                }
            };
            Content = new Kart(null, icerik) { Margin = new Thickness(36, 28) };
            Opened += (s, e) => txtEposta.Focus();
        }

        private async Task GirisYapAsync()
        {
            lblHata.Text = "";
            if (string.IsNullOrWhiteSpace(txtEposta.Text) || string.IsNullOrEmpty(txtSifre.Text))
            {
                lblHata.Text = "E-posta ve şifreyi girin.";
                return;
            }

            btnGiris.IsEnabled = false;
            btnGiris.Content = "Giriş yapılıyor...";
            try
            {
                await _istemci.GirisYapAsync(txtEposta.Text.Trim(), txtSifre.Text);
                Bitir(true);
            }
            catch (InvalidOperationException ex)
            {
                lblHata.Text = ex.Message.Replace("Giriş yapılamadı: ", "");
                txtSifre.SelectAll();
                txtSifre.Focus();
            }
            finally
            {
                btnGiris.IsEnabled = true;
                btnGiris.Content = "Giriş Yap";
            }
        }
    }
}
