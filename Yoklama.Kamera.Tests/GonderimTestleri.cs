using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WindowsFormsApp56;
using Xunit;

namespace Yoklama.Kamera.Tests
{
    public sealed class GonderimTestleri : IDisposable
    {
        private const string No = "9000000001";
        private const int Oturum = 7;
        private const string NumaraBaskasinin = "{\"kod\":\"OGRENCI_NO_KULLANIMDA\",\"mesaj\":\"başka ad\"}";
        private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(3));

        private readonly string _klasor = Path.Combine(Path.GetTempPath(), "kamera-test-" + Guid.NewGuid().ToString("N"));
        private readonly GidenKutusu _kutu;
        private readonly YoklamaGonderici _gonderici;
        private readonly SunuculuOgrenciServisi _servis;

        public GonderimTestleri()
        {
            Directory.CreateDirectory(_klasor);
            _kutu = new GidenKutusu(_klasor);
            _gonderici = new YoklamaGonderici(_kutu);
            _gonderici.OturumSec(Oturum);
            _servis = new SunuculuOgrenciServisi(new YerelOgrenciServisi(Path.Combine(_klasor, "ogrenciler.json")), _kutu);
        }

        public void Dispose() => Directory.Delete(_klasor, true);

        private static YoklamaIstemcisi Istemci(SahteSunucu s) =>
            new YoklamaIstemcisi(new SunucuAyarlari { Adres = s.Adres, CihazAnahtari = "test" });

        private static OgrenciKayitIstegi Ogrenci(string ad = "Ayşe Kaya") =>
            new OgrenciKayitIstegi { OgrenciNo = No, AdSoyad = ad, RizaVerildi = true, RizaSurumu = "1" };

        private static string OgrenciJson(string ad) =>
            "{\"id\":1,\"ogrenciNo\":\"" + No + "\",\"adSoyad\":\"" + ad + "\",\"rizaTarihi\":null,\"rizaSurumu\":null}";

        /// <summary>Öğrenciyi beş kare üst üste tanır; kuyruğa girdiyse true.</summary>
        private bool Tani(DateTimeOffset an) =>
            Enumerable.Range(0, 5).Select(i => _gonderici.Tanindi(No, 50, an.AddMilliseconds(i * 100))).ToList().Any(x => x);

        [Fact]
        public async Task Numara_sunucuda_baskasininsa_yoklama_ve_ders_kaydi_gonderilmez()
        {
            using var s = new SahteSunucu(i => i == "POST /api/ogrenciler" ? (409, NumaraBaskasinin) : (201, "{}"));
            using var istemci = Istemci(s);
            _servis.Kaydet(Ogrenci());
            _servis.DerslereEkle(No, new[] { new DersOzeti { Id = 3, Kod = "BLM301" } });
            Assert.True(Tani(T0));

            var olaylar = await _kutu.IsleAsync(istemci);

            Assert.Equal(new[] { "POST /api/ogrenciler" }, s.Istekler);
            Assert.All(olaylar, o => Assert.Equal(GonderimDurumu.Reddedildi, o.Yanit.Durum));
            Assert.Equal(0, _kutu.Sayi);
            Assert.False(Tani(T0.AddMinutes(5))); // sonraki tanımalar da kuyruğa girmez
        }

        [Fact]
        public async Task Cakisan_ogrenci_silinip_dogru_adla_kaydedilince_yoklamasi_gonderilir()
        {
            var ad = "Mehmet Demir";
            using var s = new SahteSunucu(i => i.StartsWith("GET ") ? (200, OgrenciJson(ad))
                : i == "POST /api/ogrenciler" && !_servis.AdSoyadGetir(No).Equals(ad) ? (409, NumaraBaskasinin) : (201, "{}"));
            using var istemci = Istemci(s);
            _servis.OgrenciSilindi += _gonderici.OgrenciUnut;
            _servis.Kaydet(Ogrenci());
            await _kutu.IsleAsync(istemci);
            Assert.True(_kutu.NumaraCakisiyor(No));

            _servis.Sil(No);
            _servis.Kaydet(Ogrenci(ad));
            Assert.True(Tani(T0));
            await _kutu.IsleAsync(istemci);

            Assert.Contains("POST /api/yoklama", s.Istekler);
        }

        [Theory]
        [InlineData("Mehmet Demir", false)]
        [InlineData("Ayşe  Kaya", true)] // sunucu gibi fazla boşluk sayılmaz
        public async Task Silme_yalnizca_sunucudaki_ad_ayniysa_gonderilir(string sunucudakiAd, bool silinmeli)
        {
            using var s = new SahteSunucu(i => i.StartsWith("GET ") ? (200, OgrenciJson(sunucudakiAd)) : (204, null));
            using var istemci = Istemci(s);
            _servis.Kaydet(Ogrenci());
            _servis.Sil(No);

            var olay = Assert.Single(await _kutu.IsleAsync(istemci));

            Assert.Equal(silinmeli, s.Istekler.Contains("DELETE /api/ogrenciler/" + No));
            Assert.Equal(silinmeli ? GonderimDurumu.Kaydedildi : GonderimDurumu.Reddedildi, olay.Yanit.Durum);
        }

        [Fact]
        public async Task Sunucu_hata_verirken_silme_kuyrukta_kalir()
        {
            using var s = new SahteSunucu(_ => (503, null));
            using var istemci = Istemci(s);
            _servis.Kaydet(Ogrenci());
            _servis.Sil(No);
            await _kutu.IsleAsync(istemci);
            Assert.Equal(1, _kutu.Sayi);
        }

        [Theory]
        [InlineData("DERSE_KAYITLI_DEGIL", true)]
        [InlineData("RIZA_YOK", true)]
        [InlineData("OTURUM_KAPALI", false)]
        public void Duzelebilecek_retten_sonra_bekleyip_yeniden_gonderilir(string kod, bool yenidenGonderilmeli)
        {
            Assert.True(Tani(T0));
            _gonderici.Reddedildi(Oturum, No, kod, T0);

            Assert.False(Tani(T0.AddSeconds(5))); // hemen değil
            Assert.Equal(yenidenGonderilmeli, Tani(T0.AddSeconds(31)));
        }
    }
}
