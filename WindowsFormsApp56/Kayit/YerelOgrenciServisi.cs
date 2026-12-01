using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Öğrenci kayıtlarını bu bilgisayardaki bir JSON dosyasında tutar.
    /// </summary>
    public class YerelOgrenciServisi : IOgrenciServisi
    {
        private static readonly JsonSerializerOptions JsonAyarlari = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping // Türkçe harfler kaçışsız yazılsın
        };

        private readonly string _dosyaYolu;

        /// <param name="dosyaYolu">Kayıt dosyası (ör. TrainedFaces/ogrenciler.json). Yoksa ilk kayıtta oluşturulur.</param>
        public YerelOgrenciServisi(string dosyaYolu)
        {
            if (string.IsNullOrWhiteSpace(dosyaYolu))
                throw new ArgumentException("Dosya yolu boş olamaz.", nameof(dosyaYolu));

            _dosyaYolu = Path.GetFullPath(dosyaYolu);
        }

        /// <inheritdoc />
        public bool Var(string ogrenciNo)
        {
            return Bul(Oku(), ogrenciNo) != null;
        }

        /// <summary>
        /// Yeni öğrenciyi dosyaya ekler. Numara veya ad boşsa ArgumentException,
        /// numara zaten kayıtlıysa InvalidOperationException fırlatır.
        /// </summary>
        public void Kaydet(OgrenciKayitIstegi istek)
        {
            if (istek == null) throw new ArgumentNullException(nameof(istek));
            if (string.IsNullOrWhiteSpace(istek.OgrenciNo))
                throw new ArgumentException("Öğrenci numarası boş olamaz.", nameof(istek));
            if (string.IsNullOrWhiteSpace(istek.AdSoyad))
                throw new ArgumentException("Ad soyad boş olamaz.", nameof(istek));

            var liste = Oku(); // dosya bozuksa burada durur, üzerine yazılmaz
            if (Bul(liste, istek.OgrenciNo) != null)
                throw new InvalidOperationException("Bu öğrenci numarası zaten kayıtlı: " + istek.OgrenciNo.Trim());

            liste.Add(new OgrenciKayitIstegi
            {
                OgrenciNo = istek.OgrenciNo.Trim(),
                AdSoyad = istek.AdSoyad.Trim(),
                RizaVerildi = istek.RizaVerildi,
                RizaTarihi = istek.RizaTarihi,
                RizaSurumu = istek.RizaSurumu
            });
            Yaz(liste);
        }

        /// <inheritdoc />
        public IReadOnlyList<OgrenciKayitIstegi> Listele()
        {
            return Oku();
        }

        /// <inheritdoc />
        public string AdSoyadGetir(string ogrenciNo)
        {
            return Bul(Oku(), ogrenciNo)?.AdSoyad;
        }

        /// <inheritdoc />
        public bool Sil(string ogrenciNo)
        {
            var liste = Oku(); // dosya bozuksa burada durur, üzerine yazılmaz
            var kayit = Bul(liste, ogrenciNo);
            if (kayit == null) return false;

            liste.Remove(kayit);
            Yaz(liste);
            return true;
        }

        private static OgrenciKayitIstegi Bul(List<OgrenciKayitIstegi> liste, string ogrenciNo)
        {
            if (string.IsNullOrWhiteSpace(ogrenciNo)) return null;

            ogrenciNo = ogrenciNo.Trim();
            return liste.Find(o => string.Equals(o.OgrenciNo, ogrenciNo, StringComparison.Ordinal));
        }

        /// <summary>Dosyayı okur. Dosya yoksa boş liste döner, içerik bozuksa InvalidOperationException fırlatır.</summary>
        private List<OgrenciKayitIstegi> Oku()
        {
            if (!File.Exists(_dosyaYolu)) return new List<OgrenciKayitIstegi>();

            List<OgrenciKayitIstegi> liste;
            try
            {
                liste = JsonSerializer.Deserialize<List<OgrenciKayitIstegi>>(File.ReadAllText(_dosyaYolu), JsonAyarlari);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(BozukDosyaMesaji(), ex);
            }

            // "null" veya "[null]" geçerli JSON'dur ama geçerli bir kayıt dosyası değildir
            if (liste == null || liste.Contains(null))
                throw new InvalidOperationException(BozukDosyaMesaji());

            return liste;
        }

        /// <summary>
        /// Önce geçici dosyaya yazar, sonra asıl dosyanın yerine koyar;
        /// yazma yarıda kesilirse asıl dosya bozulmaz.
        /// </summary>
        private void Yaz(List<OgrenciKayitIstegi> liste)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_dosyaYolu));

            // Taşımanın tek adımda olması için geçici dosya aynı klasörde (aynı diskte) olmalı
            string gecici = _dosyaYolu + ".tmp";
            using (var fs = new FileStream(gecici, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(fs, liste, JsonAyarlari);
                fs.Flush(true); // taşımadan önce veri diske gerçekten yazılsın
            }
            File.Move(gecici, _dosyaYolu, true);
        }

        private string BozukDosyaMesaji()
        {
            return "Öğrenci kayıt dosyası bozuk, okunamadı: " + _dosyaYolu;
        }
    }
}
