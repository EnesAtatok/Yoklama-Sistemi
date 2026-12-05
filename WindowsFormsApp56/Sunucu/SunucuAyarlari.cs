using System;
using System.IO;
using System.Text.Json;
using Yoklama.Ortak;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Sunucu adresi ve cihaz anahtarı. Programın klasöründeki sunucu.json dosyasından okunur;
    /// dosya yoksa geliştirme sunucusunun değerleri kullanılır. "adres" yazılmazsa
    /// <see cref="VarsayilanSunucu.Adres"/> (Windows'ta 5000, macOS'ta 5080 portu).
    /// </summary>
    public class SunucuAyarlari
    {
        public const string DosyaAdi = "sunucu.json";

        public string Adres { get; set; } = VarsayilanSunucu.Adres;

        /// <summary>Sunucudaki Cihaz:Anahtarlar listesinden biri (X-Cihaz-Anahtari başlığı).</summary>
        public string CihazAnahtari { get; set; } = "gelistirme-cihaz-anahtari";

        public static SunucuAyarlari Yukle(string klasor)
        {
            string yol = Path.Combine(klasor, DosyaAdi);
            if (!File.Exists(yol)) return new SunucuAyarlari();

            SunucuAyarlari ayar;
            try
            {
                ayar = JsonSerializer.Deserialize<SunucuAyarlari>(File.ReadAllText(yol), OrtakJson.Secenekler);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(DosyaAdi + " okunamadı: " + ex.Message, ex);
            }
            if (ayar == null || string.IsNullOrWhiteSpace(ayar.CihazAnahtari))
                throw new InvalidOperationException(DosyaAdi + " içinde \"cihazAnahtari\" dolu olmalı.");
            if (string.IsNullOrWhiteSpace(ayar.Adres)) ayar.Adres = VarsayilanSunucu.Adres;
            return ayar;
        }
    }
}
