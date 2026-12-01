using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Öğrenciyi kamera bilgisayarından siler (KVKK: rıza geri alındığında ya da öğrenci istediğinde).
    /// Sıra bilerek şöyledir:
    /// 1) Yüz görüntüleri (biyometrik veri, en hassas olan) önce silinir.
    /// 2) Öğrenci kaydı (ad soyad, rıza) silinir.
    /// 3) Tanıma modeli kalan yüzlerle yeniden eğitilir; silinen öğrenci artık tanınmaz.
    /// Her adım tekrar çalıştırılabilir: yarıda kalan bir silme aynı öğrenci için yeniden denenince kaldığı yerden tamamlanır.
    /// Sunucudaki kayıt (DELETE /api/ogrenciler/{ogrenciNo}) 2. adımda, servis SunuculuOgrenciServisi ise
    /// gönderim kuyruğuna yazılarak silinir.
    /// </summary>
    public class OgrenciSilici
    {
        private readonly BusinessRecognition _tanima;
        private readonly IOgrenciServisi _servis;

        public OgrenciSilici(BusinessRecognition tanima, IOgrenciServisi servis)
        {
            _tanima = tanima ?? throw new ArgumentNullException(nameof(tanima));
            _servis = servis ?? throw new ArgumentNullException(nameof(servis));
        }

        /// <summary>Öğrencinin kamera bilgisayarındaki yüz görüntülerinin yolları.</summary>
        public IReadOnlyList<string> YuzDosyalari(string ogrenciNo)
        {
            return YuzDosyalariniBul(_tanima.Classifier.FacesFolder, ogrenciNo);
        }

        /// <summary>
        /// Öğrencinin yüz görüntülerini ve kaydını siler, modeli yeniden eğitir.
        /// Bir yüz dosyası silinemezse kayıt SİLİNMEZ ve IOException fırlatılır: öğrenci listede kalır,
        /// böylece kimse "silindi" sanmaz ve silme yeniden denenebilir.
        /// </summary>
        public SilmeSonucu Sil(string ogrenciNo)
        {
            if (string.IsNullOrWhiteSpace(ogrenciNo))
                throw new ArgumentException("Öğrenci numarası boş olamaz.", nameof(ogrenciNo));
            ogrenciNo = ogrenciNo.Trim();

            // 1) Yüz görüntüleri
            var silinemeyenler = new List<string>();
            int silinenYuz = 0;
            foreach (var yol in YuzDosyalari(ogrenciNo))
            {
                try
                {
                    File.Delete(yol);
                    silinenYuz++;
                }
                catch (IOException) { silinemeyenler.Add(Path.GetFileName(yol)); }
                catch (UnauthorizedAccessException) { silinemeyenler.Add(Path.GetFileName(yol)); }
            }

            if (silinemeyenler.Count > 0)
            {
                // Silinenler gittiği için model yine de güncellensin; kayıt ise yerinde kalsın.
                ModeliYenidenEgit();
                throw new IOException(
                    silinemeyenler.Count + " yüz görüntüsü silinemedi (" + string.Join(", ", silinemeyenler) + "). " +
                    "Dosya başka bir program tarafından kullanılıyor olabilir. Öğrenci kaydı silinmedi; tekrar deneyin.");
            }

            // 2) Öğrenci kaydı
            bool kayitSilindi = _servis.Sil(ogrenciNo);

            // 3) Model
            bool modelHatasi = !ModeliYenidenEgit();

            return new SilmeSonucu(silinenYuz, kayitSilindi, modelHatasi);
        }

        /// <summary>Kalan yüzlerle modeli eğitir. Hata olursa false döner (silme yine de tamamlanmış sayılır).</summary>
        private bool ModeliYenidenEgit()
        {
            try
            {
                _tanima.Classifier.Train(); // hiç yüz kalmadıysa false döner, model boş kalır: bu da doğru sonuç
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Klasörde yalnızca bu öğrenciye ait dosyaları bulur: "{no}_{sıra}.png".
        /// Desen tam eşleşir; "123_1.png" aranırken "1234_1.png" ya da "123_x.png" eşleşmez.
        /// </summary>
        public static IReadOnlyList<string> YuzDosyalariniBul(string klasor, string ogrenciNo)
        {
            if (string.IsNullOrWhiteSpace(klasor) || string.IsNullOrWhiteSpace(ogrenciNo) || !Directory.Exists(klasor))
                return new string[0];

            var desen = new Regex("^" + Regex.Escape(ogrenciNo.Trim()) + @"_\d+\.png$", RegexOptions.IgnoreCase);
            return Directory.GetFiles(klasor, "*.png")
                .Where(yol => desen.IsMatch(Path.GetFileName(yol)))
                .OrderBy(yol => yol, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
    }

    /// <summary>Silme işleminin sonucu (kullanıcıya gösterilecek özet için).</summary>
    public class SilmeSonucu
    {
        public SilmeSonucu(int silinenYuzSayisi, bool kayitSilindi, bool modelEgitimHatasi)
        {
            SilinenYuzSayisi = silinenYuzSayisi;
            KayitSilindi = kayitSilindi;
            ModelEgitimHatasi = modelEgitimHatasi;
        }

        public int SilinenYuzSayisi { get; }

        /// <summary>Kayıt dosyasında öğrenci vardı ve silindiyse true.</summary>
        public bool KayitSilindi { get; }

        /// <summary>Model yeniden eğitilemediyse true; kullanıcı ana ekrandan "Eğit"e basmalı.</summary>
        public bool ModelEgitimHatasi { get; }
    }
}
