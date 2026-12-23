using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Yoklama.Ortak;
using SunucuOgrenciKaydi = Yoklama.Ortak.OgrenciKayitIstegi;

namespace WindowsFormsApp56
{
    public enum IsTuru { Yoklama, OgrenciKaydet, OgrenciSil, DerseEkle }

    /// <summary>Sunucuya gönderilmeyi bekleyen tek bir iş.</summary>
    public class BekleyenIs
    {
        public IsTuru Tur { get; set; }
        public string OgrenciNo { get; set; }
        /// <summary>Tur = Yoklama ise dolu.</summary>
        public YoklamaGonderIstegi Yoklama { get; set; }
        /// <summary>Tur = OgrenciKaydet ise dolu.</summary>
        public SunucuOgrenciKaydi Ogrenci { get; set; }
        /// <summary>Tur = DerseEkle ise dolu.</summary>
        public int? DersId { get; set; }
        /// <summary>Tur = DerseEkle ise dersin kodu (yalnızca ekranda göstermek için).</summary>
        public string DersKod { get; set; }
        /// <summary>
        /// Tur = OgrenciSil ise silinen öğrencinin kameradaki adı. Doluysa silmeden önce sunucudaki adla karşılaştırılır:
        /// numara sunucuda başka birine aitse o kişinin kaydı silinmez. Eski kuyruk dosyalarında boştur.
        /// </summary>
        public string AdSoyad { get; set; }
        public DateTimeOffset Eklenme { get; set; }
    }

    /// <summary>Bir işin gönderim sonucu (ekranda gösterilir).</summary>
    public class GonderimOlayi
    {
        public BekleyenIs Is { get; set; }
        public GonderimYaniti Yanit { get; set; }
    }

    /// <summary>
    /// Sunucuya gidecek işlerin diskte saklanan sırası (çevrimdışı kuyruk).
    /// - İşler eklenme sırasıyla gönderilir: öğrenci kaydı hep ders kaydından ve yoklamasından önce,
    ///   silme hep en sonda gider.
    /// - Ağ hatası, 5xx ve 401'de iş ve arkasındakiler bekler; diğer 4xx'lerde iş kuyruktan çıkar
    ///   (docs/api-sozlesmesi.md, "Kameranın çevrimdışı kuyruğu için kural").
    /// - Öğrencinin numarası sunucuda başka birine aitse (OGRENCI_NO_KULLANIMDA) o numaranın yoklama ve ders
    ///   işleri gönderilmez: yoksa sunucudaki diğer kişi "geldi" görünürdü.
    /// - Her değişiklik hemen diske yazılır; program kapanıp açılınca kalan işler gönderilir.
    /// Dosyada öğrenci no ve ad bulunur (kişisel veri): TrainedFaces klasöründe durur, repoya girmez.
    /// Bütün metotlar arayüz iş parçacığından çağrılmalı (kilit yok).
    /// </summary>
    public class GidenKutusu
    {
        public const string DosyaAdi = "gonderilecekler.json";

        private readonly string _dosyaYolu;
        private readonly List<BekleyenIs> _isler;
        /// <summary>Sunucuda başka bir ad soyadla kayıtlı olduğu öğrenilen numaralar.</summary>
        private readonly HashSet<string> _cakisanNumaralar = new HashSet<string>(StringComparer.Ordinal);
        private bool _calisiyor;

        public GidenKutusu(string klasor)
        {
            _dosyaYolu = Path.Combine(klasor, DosyaAdi);
            _isler = Oku(out string uyari);
            YuklemeUyarisi = uyari;
        }

        /// <summary>Dosya bozuk çıktıysa açıklama; yoksa null.</summary>
        public string YuklemeUyarisi { get; }

        public int Sayi => _isler.Count;

        public IReadOnlyList<BekleyenIs> Isler => _isler;

        /// <summary>
        /// Numara sunucuda başka birine mi ait? Diske yazılmaz: program her açılışta öğrencileri yeniden bildirdiği için
        /// (SunuculuOgrenciServisi.SunucuyaEsitle) çakışma, o öğrencinin yoklamasından önce yeniden öğrenilir.
        /// </summary>
        public bool NumaraCakisiyor(string ogrenciNo) => ogrenciNo != null && _cakisanNumaralar.Contains(ogrenciNo);

        public void Ekle(BekleyenIs isim)
        {
            if (isim == null) throw new ArgumentNullException(nameof(isim));
            if (isim.Eklenme == default) isim.Eklenme = DateTimeOffset.Now;
            _isler.Add(isim);
            Yaz();
        }

        /// <summary>
        /// Öğrencinin bekleyen kayıt, ders kaydı ve yoklama işlerini kaldırır (öğrenci silinince gönderilmesinler).
        /// Kaldırılan iş sayısını döndürür.
        /// </summary>
        public int OgrenciIsleriniKaldir(string ogrenciNo)
        {
            _cakisanNumaralar.Remove(ogrenciNo); // aynı numara doğru adla yeniden kaydedilebilir
            int n = _isler.RemoveAll(i => i.Tur != IsTuru.OgrenciSil &&
                                          string.Equals(i.OgrenciNo, ogrenciNo, StringComparison.Ordinal));
            if (n > 0) Yaz();
            return n;
        }

        /// <summary>İşleri sırayla gönderir. Gönderilemeyen ilk işte durur, kalanlar sonraki çağrıya kalır.</summary>
        public async Task<List<GonderimOlayi>> IsleAsync(YoklamaIstemcisi istemci)
        {
            var olaylar = new List<GonderimOlayi>();
            if (istemci == null || _calisiyor || _isler.Count == 0) return olaylar;
            _calisiyor = true;
            try
            {
                while (_isler.Count > 0)
                {
                    var isim = _isler[0];
                    var yanit = await GonderAsync(istemci, isim);
                    olaylar.Add(new GonderimOlayi { Is = isim, Yanit = yanit });

                    if (yanit.Durum == GonderimDurumu.Gecici || yanit.Durum == GonderimDurumu.AnahtarHatali)
                        break;
                    if (isim.Tur == IsTuru.OgrenciKaydet) CakismayiIsle(isim, yanit);
                    // Gönderim sırasında iş kaldırılmış olabilir (ör. öğrenci silindi); o yüzden nesneyle sil
                    _isler.Remove(isim);
                    Yaz();
                }
            }
            finally
            {
                _calisiyor = false;
            }
            return olaylar;
        }

        private void CakismayiIsle(BekleyenIs isim, GonderimYaniti yanit)
        {
            if (yanit.Durum != GonderimDurumu.Reddedildi) _cakisanNumaralar.Remove(isim.OgrenciNo);
            else if (yanit.Kod == YoklamaIstemcisi.NumaraKullanimda && _isler.Contains(isim)) // bu arada silinmediyse
                _cakisanNumaralar.Add(isim.OgrenciNo);
        }

        private static GonderimYaniti CakismaYaniti(string mesaj) => new GonderimYaniti
        {
            Durum = GonderimDurumu.Reddedildi, Kod = YoklamaIstemcisi.NumaraKullanimda, Mesaj = mesaj
        };

        /// <summary>Numara sunucuda başka bir ada kayıtlıysa silmez; o kişinin yoklama geçmişi kaybolmasın.</summary>
        private static async Task<GonderimYaniti> SilAsync(YoklamaIstemcisi istemci, BekleyenIs isim)
        {
            if (!string.IsNullOrWhiteSpace(isim.AdSoyad))
            {
                var y = await istemci.OgrenciGetirAsync(isim.OgrenciNo);
                if (y.Ogrenci == null) return y; // yok (zaten silinmiş), ulaşılamadı ya da anahtar hatalı
                if (!AyniAd(y.Ogrenci.AdSoyad, isim.AdSoyad))
                    return CakismaYaniti("Numara sunucuda başka bir ad soyadla kayıtlı; o kişinin kaydı silinmedi.");
            }
            return await istemci.OgrenciSilAsync(isim.OgrenciNo);
        }

        /// <summary>Sunucuyla aynı kural: baştaki/sondaki boşluklar atılır, aradakiler teke iner.</summary>
        private static bool AyniAd(string a, string b) => string.Equals(BosluklariDuzenle(a), BosluklariDuzenle(b), StringComparison.Ordinal);

        private static string BosluklariDuzenle(string ad) =>
            string.Join(" ", (ad ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

        private Task<GonderimYaniti> GonderAsync(YoklamaIstemcisi istemci, BekleyenIs isim)
        {
            if ((isim.Tur == IsTuru.Yoklama || isim.Tur == IsTuru.DerseEkle) && NumaraCakisiyor(isim.OgrenciNo))
                return Task.FromResult(CakismaYaniti("Numara sunucuda başka bir ad soyadla kayıtlı; o kişiye yazılmasın diye gönderilmedi."));

            switch (isim.Tur)
            {
                case IsTuru.Yoklama: return istemci.YoklamaGonderAsync(isim.Yoklama);
                case IsTuru.OgrenciKaydet: return istemci.OgrenciKaydetAsync(isim.Ogrenci);
                case IsTuru.OgrenciSil: return SilAsync(istemci, isim);
                case IsTuru.DerseEkle: return istemci.DerseEkleAsync(isim.DersId.Value, isim.OgrenciNo);
                default:
                    return Task.FromResult(new GonderimYaniti
                    {
                        Durum = GonderimDurumu.Reddedildi, Mesaj = "Bilinmeyen iş türü: " + isim.Tur
                    });
            }
        }

        private List<BekleyenIs> Oku(out string uyari)
        {
            uyari = null;
            if (!File.Exists(_dosyaYolu)) return new List<BekleyenIs>();
            try
            {
                var liste = JsonSerializer.Deserialize<List<BekleyenIs>>(File.ReadAllText(_dosyaYolu), OrtakJson.Secenekler);
                if (liste != null && !liste.Contains(null) && liste.All(Gecerli)) return liste;
            }
            catch (JsonException) { }

            // Bozuk dosya silinmez, kenara alınır: içindeki silme işleri elle kurtarılabilsin
            string yedek = _dosyaYolu + "." + DateTime.Now.ToString("yyyyMMddHHmmss") + ".bozuk";
            File.Move(_dosyaYolu, yedek);
            uyari = "Gönderim kuyruğu dosyası bozuk çıktı, boş kuyrukla başlandı. Eski dosya: " + yedek;
            return new List<BekleyenIs>();
        }

        private static bool Gecerli(BekleyenIs i)
        {
            switch (i.Tur)
            {
                case IsTuru.Yoklama: return i.Yoklama != null;
                case IsTuru.OgrenciKaydet: return i.Ogrenci != null;
                case IsTuru.OgrenciSil: return !string.IsNullOrWhiteSpace(i.OgrenciNo);
                case IsTuru.DerseEkle: return i.DersId > 0 && !string.IsNullOrWhiteSpace(i.OgrenciNo);
                default: return false;
            }
        }

        /// <summary>Geçici dosyaya yazıp yerine taşır; yazma yarıda kesilirse eski dosya bozulmaz.</summary>
        private void Yaz()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_dosyaYolu));
            string gecici = _dosyaYolu + ".tmp";
            using (var fs = new FileStream(gecici, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(fs, _isler, OrtakJson.Secenekler);
                fs.Flush(true);
            }
            File.Move(gecici, _dosyaYolu, true);
        }
    }
}
