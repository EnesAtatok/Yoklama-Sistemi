using System;
using System.Collections.Generic;
using System.Linq;
using SunucuOgrenciKaydi = Yoklama.Ortak.OgrenciKayitIstegi;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Öğrenci kayıtlarını yerelde tutar ve sunucuya da iletir.
    /// Yerel işlem hemen yapılır (kamera sunucu olmadan da çalışır); sunucu işi <see cref="GidenKutusu"/>'na girer
    /// ve sunucuya ulaşılınca gönderilir. Silme de kuyruğa yazıldığı için sunucu kapalıyken silinen öğrenci
    /// (KVKK) sunucuda da mutlaka silinir.
    /// </summary>
    public class SunuculuOgrenciServisi : IOgrenciServisi
    {
        private readonly IOgrenciServisi _yerel;
        private readonly GidenKutusu _kutu;

        public SunuculuOgrenciServisi(IOgrenciServisi yerel, GidenKutusu kutu)
        {
            _yerel = yerel ?? throw new ArgumentNullException(nameof(yerel));
            _kutu = kutu ?? throw new ArgumentNullException(nameof(kutu));
        }

        /// <summary>Öğrenci silinince çağrılır (ör. bekleyen yoklama hafızasını temizlemek için).</summary>
        public event Action<string> OgrenciSilindi;

        /// <summary>Sunucu bağlantısı; ders listesi gibi anlık sorgular için. Ayar hatalıysa null.</summary>
        public YoklamaIstemcisi Istemci { get; set; }

        /// <summary>
        /// Öğrenciyi seçilen derslere eklemek için kuyruğa iş ekler. Öğrenci kaydından sonra çağrılırsa
        /// sıra korunur: sunucuda önce öğrenci oluşur, sonra derse yazılır.
        /// </summary>
        public void DerslereEkle(string ogrenciNo, IEnumerable<DersOzeti> dersler)
        {
            string no = ogrenciNo.Trim();
            var bekleyen = new HashSet<int>(BekleyenDersler(no));
            foreach (var d in dersler)
            {
                if (!bekleyen.Add(d.Id)) continue;
                _kutu.Ekle(new BekleyenIs { Tur = IsTuru.DerseEkle, OgrenciNo = no, DersId = d.Id, DersKod = d.Kod });
            }
        }

        /// <summary>Öğrencinin kuyrukta bekleyen (henüz sunucuya gitmemiş) ders kayıtları.</summary>
        public IEnumerable<int> BekleyenDersler(string ogrenciNo) =>
            _kutu.Isler.Where(i => i.Tur == IsTuru.DerseEkle && i.OgrenciNo == ogrenciNo.Trim())
                .Select(i => i.DersId.Value)
                .ToList();

        public bool Var(string ogrenciNo) => _yerel.Var(ogrenciNo);

        public IReadOnlyList<OgrenciKayitIstegi> Listele() => _yerel.Listele();

        public string AdSoyadGetir(string ogrenciNo) => _yerel.AdSoyadGetir(ogrenciNo);

        public void Kaydet(OgrenciKayitIstegi istek)
        {
            _yerel.Kaydet(istek); // hata atarsa sunucuya da gitmez
            _kutu.Ekle(KayitIsi(istek));
        }

        public bool Sil(string ogrenciNo)
        {
            if (string.IsNullOrWhiteSpace(ogrenciNo)) return _yerel.Sil(ogrenciNo);
            ogrenciNo = ogrenciNo.Trim();

            string ad = _yerel.AdSoyadGetir(ogrenciNo); // sunucuda aynı kişi mi diye bakmak için, silmeden önce
            bool silindi = _yerel.Sil(ogrenciNo);
            // Henüz gönderilmemiş kaydı ve yoklamaları gönderme; sunucudaki kaydı sil.
            // Yerelde kayıt yoksa da (yarım kalmış silme tekrarlanıyor) sunucuya silme gönderilir; 404 sorun değil.
            _kutu.OgrenciIsleriniKaldir(ogrenciNo);
            _kutu.Ekle(new BekleyenIs { Tur = IsTuru.OgrenciSil, OgrenciNo = ogrenciNo, AdSoyad = ad });
            OgrenciSilindi?.Invoke(ogrenciNo);
            return silindi;
        }

        /// <summary>
        /// Yerelde olup kuyrukta kaydı beklemeyen her öğrenci için kayıt işi ekler (açılışta çağrılır).
        /// Sunucu aynı numara + aynı adı 200 ile karşılar; böylece sunucu bağlantısından önce kaydedilmiş
        /// ya da sunucu veritabanı sıfırlanmış öğrenciler de sunucuya ulaşır. Eklenen iş sayısını döndürür.
        /// </summary>
        public int SunucuyaEsitle()
        {
            var bekleyen = new HashSet<string>(
                _kutu.Isler.Where(i => i.Tur == IsTuru.OgrenciKaydet || i.Tur == IsTuru.OgrenciSil)
                    .Select(i => i.OgrenciNo), StringComparer.Ordinal);
            int n = 0;
            foreach (var o in _yerel.Listele())
            {
                if (string.IsNullOrWhiteSpace(o.OgrenciNo) || bekleyen.Contains(o.OgrenciNo.Trim())) continue;
                _kutu.Ekle(KayitIsi(o));
                n++;
            }
            return n;
        }

        private static BekleyenIs KayitIsi(OgrenciKayitIstegi o)
        {
            string no = o.OgrenciNo.Trim();
            return new BekleyenIs
            {
                Tur = IsTuru.OgrenciKaydet,
                OgrenciNo = no,
                Ogrenci = new SunucuOgrenciKaydi
                {
                    OgrenciNo = no,
                    AdSoyad = o.AdSoyad?.Trim() ?? "",
                    RizaVerildi = o.RizaVerildi,
                    RizaSurumu = o.RizaVerildi ? o.RizaSurumu : null
                }
            };
        }
    }
}
