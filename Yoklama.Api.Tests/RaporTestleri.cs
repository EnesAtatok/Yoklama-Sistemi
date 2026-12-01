using System.Net;
using Yoklama.Api.Dto;
using Yoklama.Api.Tests.Altyapi;

namespace Yoklama.Api.Tests;

/// <summary>GET /api/raporlar/ders/{id}: sayım kuralları (küçük test verisiyle).</summary>
public sealed class RaporTestleri
{
    [Fact]
    public async Task Rapor_kapali_oturumlari_sayar_acik_oturum_ve_gelmedi_duzeltmesi_katilim_sayilmaz()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var kamera = u.CihazIstemcisi();
        var simdi = DateTime.UtcNow;
        var o1 = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, simdi.AddDays(-14), simdi.AddDays(-14).AddHours(2));
        var o2 = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, simdi.AddDays(-7), simdi.AddDays(-7).AddHours(2));
        await kamera.YoklamaGonderAsync(o1, TestVerisi.RizaliOgrenciNo, new DateTimeOffset(simdi.AddDays(-14).AddMinutes(3)));
        await kamera.YoklamaGonderAsync(o2, TestVerisi.RizaliOgrenciNo, new DateTimeOffset(simdi.AddDays(-7).AddMinutes(3)));
        await ayse.ElleDuzeltAsync(o2, TestVerisi.RizaliOgrenciId, geldi: false); // yanlış tanıma: devamsız sayılmalı
        await ayse.ElleDuzeltAsync(o1, TestVerisi.RizasizOgrenciId, geldi: true); // elle geldi: katılım
        var acik = await ayse.OturumAcAsync(TestVerisi.AyseDersId);               // açık oturum sayılmaz
        await kamera.YoklamaGonderAsync(acik.Id, TestVerisi.RizaliOgrenciNo);

        var rapor = await (await ayse.GetAsync($"/api/raporlar/ders/{TestVerisi.AyseDersId}")).OkuAsync<DersRaporOzetiDto>();

        Assert.Equal("TST101", rapor.DersKod);
        Assert.Equal(2, rapor.ToplamOturumSayisi);
        Assert.Collection(rapor.Ogrenciler,
            r => Assert.Equal(new DersRaporOgrenciDto(TestVerisi.RizaliOgrenciId, TestVerisi.RizaliOgrenciNo, "Rızalı Öğrenci", 1, 1, 50.0), r),
            r => Assert.Equal(new DersRaporOgrenciDto(TestVerisi.RizasizOgrenciId, TestVerisi.RizasizOgrenciNo, "Rızasız Öğrenci", 1, 1, 50.0), r));
    }

    [Fact]
    public async Task Dersten_cikarilan_ogrenci_raporda_gorunmez()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var o1 = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, DateTime.UtcNow.AddDays(-7), DateTime.UtcNow.AddDays(-7).AddHours(2));
        await ayse.ElleDuzeltAsync(o1, TestVerisi.RizaliOgrenciId, geldi: true);

        await ayse.DeleteAsync($"/api/dersler/{TestVerisi.AyseDersId}/ogrenciler/{TestVerisi.RizaliOgrenciId}");
        var rapor = await (await ayse.GetAsync($"/api/raporlar/ders/{TestVerisi.AyseDersId}")).OkuAsync<DersRaporOzetiDto>();

        Assert.Equal(TestVerisi.RizasizOgrenciId, Assert.Single(rapor.Ogrenciler).OgrenciId);
    }

    [Fact]
    public async Task Kapali_oturum_yoksa_yuzde_sifir_doner()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var rapor = await (await ayse.GetAsync($"/api/raporlar/ders/{TestVerisi.AyseDersId}")).OkuAsync<DersRaporOzetiDto>();

        Assert.Equal(0, rapor.ToplamOturumSayisi);
        Assert.All(rapor.Ogrenciler, r => Assert.Equal((0, 0, 0.0), (r.KatildigiOturumSayisi, r.DevamsizlikSayisi, r.KatilimYuzdesi)));
    }

    [Fact]
    public async Task Baskasinin_dersinin_raporu_ve_exceli_alinamaz()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var rapor = await ayse.GetAsync($"/api/raporlar/ders/{TestVerisi.BurakDersId}");
        var excel = await ayse.GetAsync($"/api/raporlar/ders/{TestVerisi.BurakDersId}/excel");

        Assert.Equal(HttpStatusCode.NotFound, rapor.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, excel.StatusCode);
        Assert.Equal("DERS_BULUNAMADI", (await ProblemYaniti.OkuAsync(excel)).Kod);
    }

    [Fact]
    public async Task Kamera_rapor_alamaz()
    {
        using var u = new TestUygulamasi();

        var yanit = await u.CihazIstemcisi().GetAsync($"/api/raporlar/ders/{TestVerisi.AyseDersId}");

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
    }
}
