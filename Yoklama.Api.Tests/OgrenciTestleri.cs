using System.Net;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

/// <summary>/api/ogrenciler (kamera kayıt ekranı).</summary>
public sealed class OgrenciTestleri
{
    private const string YeniNo = "9000000010";

    [Fact]
    public async Task Yeni_ogrenci_kaydedilir_riza_tarihi_sunucu_saatinden_yazilir()
    {
        using var u = new TestUygulamasi();
        var once = DateTime.UtcNow;

        var yanit = await u.CihazIstemcisi().OgrenciKaydetAsync(YeniNo, "  Yeni   Öğrenci ");

        Assert.Equal(HttpStatusCode.Created, yanit.StatusCode);
        Assert.Equal($"/api/ogrenciler/{YeniNo}", yanit.Headers.Location?.OriginalString);
        var o = await yanit.OkuAsync<OgrenciDto>();
        Assert.Equal(YeniNo, o.OgrenciNo);
        Assert.Equal("Yeni Öğrenci", o.AdSoyad); // boşluklar düzenlenir
        Assert.Equal("v1", o.RizaSurumu);
        Assert.InRange(o.RizaTarihi!.Value, once.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task Rizasiz_kayitta_riza_alanlari_bos_kalir()
    {
        using var u = new TestUygulamasi();

        var o = await (await u.CihazIstemcisi().OgrenciKaydetAsync(YeniNo, "Rızasız Kayıt", rizaVerildi: false, rizaSurumu: "v1"))
            .OkuAsync<OgrenciDto>();

        Assert.Null(o.RizaTarihi);
        Assert.Null(o.RizaSurumu);
    }

    [Fact]
    public async Task Ayni_numara_ve_ayni_adla_tekrar_gonderim_200_ve_mevcut_kayit_doner()
    {
        using var u = new TestUygulamasi();
        var kamera = u.CihazIstemcisi();
        var ilk = await (await kamera.OgrenciKaydetAsync(YeniNo, "Yeni Öğrenci")).OkuAsync<OgrenciDto>();

        var tekrar = await kamera.OgrenciKaydetAsync(YeniNo, "Yeni  Öğrenci ", rizaVerildi: false);

        Assert.Equal(HttpStatusCode.OK, tekrar.StatusCode);
        Assert.Equal(ilk, await tekrar.OkuAsync<OgrenciDto>()); // rıza tekrar gönderimle değişmez
    }

    [Fact]
    public async Task Ayni_numara_farkli_adla_409_OGRENCI_NO_KULLANIMDA()
    {
        using var u = new TestUygulamasi();

        var yanit = await u.CihazIstemcisi().OgrenciKaydetAsync(TestVerisi.RizaliOgrenciNo, "Başka Biri");

        Assert.Equal(HttpStatusCode.Conflict, yanit.StatusCode);
        Assert.Equal("OGRENCI_NO_KULLANIMDA", (await ProblemYaniti.OkuAsync(yanit)).Kod);
        Assert.Equal("Rızalı Öğrenci", await u.DbIleAsync(db =>
            db.Ogrenciler.Where(o => o.OgrenciNo == TestVerisi.RizaliOgrenciNo).Select(o => o.AdSoyad).SingleAsync()));
    }

    [Fact]
    public async Task Eszamanli_ayni_kayit_biri_201_digerleri_200_ve_tek_ogrenci()
    {
        using var u = new TestUygulamasi();
        var kamera = u.CihazIstemcisi();

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => kamera.OgrenciKaydetAsync(YeniNo, "Yeni Öğrenci"))));

        Assert.Equal(1, yanitlar.Count(y => y.StatusCode == HttpStatusCode.Created));
        Assert.Equal(7, yanitlar.Count(y => y.StatusCode == HttpStatusCode.OK));
        Assert.Single((await Task.WhenAll(yanitlar.Select(y => y.OkuAsync<OgrenciDto>()))).Select(o => o.Id).Distinct());
        Assert.Equal(1, await u.DbIleAsync(db => db.Ogrenciler.CountAsync(o => o.OgrenciNo == YeniNo)));
    }

    [Fact]
    public async Task Eszamanli_ayni_numara_farkli_adlarla_biri_201_digerleri_409()
    {
        using var u = new TestUygulamasi();
        var kamera = u.CihazIstemcisi();

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(i => Task.Run(() => kamera.OgrenciKaydetAsync(YeniNo, $"Öğrenci {i}"))));

        Assert.Equal(1, yanitlar.Count(y => y.StatusCode == HttpStatusCode.Created));
        Assert.Equal(7, yanitlar.Count(y => y.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await u.DbIleAsync(db => db.Ogrenciler.CountAsync(o => o.OgrenciNo == YeniNo)));
    }

    [Theory]
    [InlineData("123", "Ad Soyad", true, "v1", "haneli")]
    [InlineData("90000000AB", "Ad Soyad", true, "v1", "haneli")]
    [InlineData(YeniNo, "   ", true, "v1", "Ad soyad boş")]
    [InlineData(YeniNo, "Ad Soyad", true, null, "rizaSurumu")]
    public async Task Gecersiz_kayit_400_doner(string no, string ad, bool riza, string? surum, string beklenen)
    {
        using var u = new TestUygulamasi();

        var yanit = await u.CihazIstemcisi().OgrenciKaydetAsync(no, ad, riza, surum);

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        Assert.Contains(beklenen, (await ProblemYaniti.OkuAsync(yanit)).Mesaj);
    }

    [Fact]
    public async Task Ogretmen_ogrenci_kaydedemez()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanit = await ayse.OgrenciKaydetAsync(YeniNo, "Yeni Öğrenci");

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
    }

    [Fact]
    public async Task Numarayla_ogrenci_getirilir_olmayan_404()
    {
        using var u = new TestUygulamasi();
        var kamera = u.CihazIstemcisi();

        var o = await (await kamera.GetAsync($"/api/ogrenciler/{TestVerisi.RizaliOgrenciNo}")).OkuAsync<OgrenciDto>();
        var yok = await kamera.GetAsync("/api/ogrenciler/9999999999");

        Assert.Equal(TestVerisi.RizaliOgrenciId, o.Id);
        Assert.Equal(HttpStatusCode.NotFound, yok.StatusCode);
        Assert.Equal("OGRENCI_BULUNAMADI", (await ProblemYaniti.OkuAsync(yok)).Kod);
    }

    [Fact]
    public async Task Riza_geri_alininca_tarih_ve_surum_bosalir_ve_kamera_kaydi_RIZA_YOK_ile_reddedilir()
    {
        using var u = new TestUygulamasi();
        var kamera = u.CihazIstemcisi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);

        var guncel = await kamera.OgrenciGuncelleAsync(TestVerisi.RizaliOgrenciNo, "Rızalı Öğrenci", rizaVerildi: false);
        var yoklama = await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo);

        Assert.Equal(HttpStatusCode.OK, guncel.StatusCode);
        var o = await guncel.OkuAsync<OgrenciDto>();
        Assert.Null(o.RizaTarihi);
        Assert.Null(o.RizaSurumu);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, yoklama.StatusCode);
        Assert.Equal("RIZA_YOK", (await ProblemYaniti.OkuAsync(yoklama)).Kod);
    }

    [Fact]
    public async Task Riza_verilince_tarih_yazilir_ayni_surumle_tekrar_verilince_korunur_surum_degisince_yenilenir()
    {
        using var u = new TestUygulamasi();
        var kamera = u.CihazIstemcisi();

        var verildi = await (await kamera.OgrenciGuncelleAsync(TestVerisi.RizasizOgrenciNo, "Rızasız Öğrenci", true, "v1")).OkuAsync<OgrenciDto>();
        await Task.Delay(20);
        var ayni = await (await kamera.OgrenciGuncelleAsync(TestVerisi.RizasizOgrenciNo, "Adı Değişti", true, "v1")).OkuAsync<OgrenciDto>();
        await Task.Delay(20);
        var yeniSurum = await (await kamera.OgrenciGuncelleAsync(TestVerisi.RizasizOgrenciNo, "Adı Değişti", true, "v2")).OkuAsync<OgrenciDto>();

        Assert.NotNull(verildi.RizaTarihi);
        Assert.Equal(verildi.RizaTarihi, ayni.RizaTarihi);
        Assert.Equal("Adı Değişti", ayni.AdSoyad);
        Assert.True(yeniSurum.RizaTarihi > verildi.RizaTarihi);
        Assert.Equal("v2", yeniSurum.RizaSurumu);
    }

    [Fact]
    public async Task Olmayan_ogrenci_guncellenemez()
    {
        using var u = new TestUygulamasi();

        var yanit = await u.CihazIstemcisi().OgrenciGuncelleAsync("9999999999", "Kimse", false);

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
    }
}
