using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Yoklama.Arayuz
{
    /// <summary>Rozet renk üçlüsü: zemin, yazı ve (varsa) nokta.</summary>
    public sealed class RozetRenk
    {
        public RozetRenk(Color zemin, Color yazi, Color nokta)
        {
            Zemin = new ImmutableSolidColorBrush(zemin);
            Yazi = new ImmutableSolidColorBrush(yazi);
            Nokta = new ImmutableSolidColorBrush(nokta);
        }

        public IBrush Zemin { get; }
        public IBrush Yazi { get; }
        public IBrush Nokta { get; }
    }

    /// <summary>
    /// Ortak görünüm: renkler, yazı boyutları ve buton türleri. Öğretmen web paneliyle aynı renk ailesi
    /// (Tailwind slate / blue / green). Buton renkleri TemaStilleri.axaml'da sınıflarla verilir
    /// ("birincil", "tehlike", "acik"); burada yalnızca sınıfı değiştiren yardımcılar var.
    /// Renk değişecekse yalnızca bu dosya ve TemaStilleri.axaml değişir.
    /// </summary>
    public static class Tema
    {
        public static readonly Color ArkaPlanRenk = Color.FromRgb(248, 250, 252);
        public static readonly Color BirincilRenk = Color.FromRgb(37, 99, 235);
        public static readonly Color KameraZeminRenk = Color.FromRgb(15, 23, 42);

        public static readonly IBrush ArkaPlan = F(248, 250, 252);
        public static readonly IBrush Kart = F(255, 255, 255);
        public static readonly IBrush KartKenar = F(226, 232, 240);
        public static readonly IBrush Ayirac = F(241, 245, 249);
        public static readonly IBrush Metin = F(15, 23, 42);
        public static readonly IBrush SolukMetin = F(100, 116, 139);
        public static readonly IBrush PasifMetin = F(148, 163, 184);
        public static readonly IBrush PasifArka = F(226, 232, 240);
        public static readonly IBrush Kenar = F(203, 213, 225);
        public static readonly IBrush Birincil = F(37, 99, 235);
        public static readonly IBrush Basari = F(34, 197, 94);
        public static readonly IBrush BasariKoyu = F(22, 163, 74);
        public static readonly IBrush Tehlike = F(220, 38, 38);
        public static readonly IBrush TehlikeAcik = F(239, 68, 68);

        public static readonly RozetRenk RozetYesil = new RozetRenk(Color.FromRgb(220, 252, 231), Color.FromRgb(22, 101, 52), Color.FromRgb(34, 197, 94));
        public static readonly RozetRenk RozetMavi = new RozetRenk(Color.FromRgb(219, 234, 254), Color.FromRgb(30, 64, 175), Color.FromRgb(59, 130, 246));
        public static readonly RozetRenk RozetSari = new RozetRenk(Color.FromRgb(254, 243, 199), Color.FromRgb(146, 64, 14), Color.FromRgb(245, 158, 11));
        public static readonly RozetRenk RozetKirmizi = new RozetRenk(Color.FromRgb(254, 226, 226), Color.FromRgb(153, 27, 27), Color.FromRgb(239, 68, 68));
        public static readonly RozetRenk RozetGri = new RozetRenk(Color.FromRgb(241, 245, 249), Color.FromRgb(51, 65, 85), Color.FromRgb(148, 163, 184));
        public static readonly RozetRenk RozetMor = new RozetRenk(Color.FromRgb(237, 233, 254), Color.FromRgb(109, 40, 217), Color.FromRgb(139, 92, 246));

        // Yazı boyutları (DIP). Eski Windows Forms sürümündeki 9.5 / 8.5 / 11.5 / 26 punto karşılıkları.
        public const double YaziNormal = 13;
        public const double YaziKucuk = 11.5;
        public const double YaziMini = 10;
        public const double YaziBaslik = 15.5;
        public const double YaziBuyukBaslik = 20;
        public const double YaziSayac = 34;

        /// <summary>Butonu sayfanın ana işlemi yapar (mavi).</summary>
        public static void BirincilYap(Button b) => Tur(b, "birincil");

        /// <summary>Butonu geri alınamayan işlem yapar (kırmızı).</summary>
        public static void TehlikeYap(Button b) => Tur(b, "tehlike");

        /// <summary>Butonu açık mavi yapar (listedeki "Geldi İşaretle" gibi ikincil ama öne çıkan işlem).</summary>
        public static void AcikYap(Button b) => Tur(b, "acik");

        /// <summary>Butonu varsayılan görünüme döndürür (beyaz, ince kenarlı).</summary>
        public static void IkincilYap(Button b) => Tur(b, null);

        private static void Tur(Button b, string sinif)
        {
            b.Classes.Remove("birincil");
            b.Classes.Remove("tehlike");
            b.Classes.Remove("acik");
            if (sinif != null) b.Classes.Add(sinif);
        }

        /// <summary>Küçük gri yazı (açıklamalar, durum satırları).</summary>
        public static TextBlock Aciklama(string metin = "") => new TextBlock
        {
            Text = metin,
            FontSize = YaziKucuk,
            Foreground = SolukMetin,
            TextWrapping = TextWrapping.Wrap
        };

        /// <summary>Kalın etiket (form alanlarının başlığı).</summary>
        public static TextBlock Etiket(string metin) => new TextBlock
        {
            Text = metin,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 0, 0, 4)
        };

        private static IBrush F(byte r, byte g, byte b) => new ImmutableSolidColorBrush(Color.FromRgb(r, g, b));
    }
}
