using System.Net;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Tests.Altyapi;

namespace Yoklama.Api.Tests;

/// <summary>DELETE /api/ogrenciler/{ogrenciNo}: KVKK gereği öğrenciyle birlikte ders ve yoklama kayıtları da silinir.</summary>
public sealed class OgrenciSilmeTestleri
{
    [Fact]
    public async Task Ogrenci_silinince_yoklama_ve_ders_kayitlari_da_gider()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var kamera = u.CihazIstemcisi();
        var acik = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        await kamera.YoklamaGonderAsync(acik.Id, TestVerisi.RizaliOgrenciNo);
        var eski = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, DateTime.UtcNow.AddDays(-7), DateTime.UtcNow.AddDays(-7).AddHours(2));
        await ayse.ElleDuzeltAsync(eski, TestVerisi.RizaliOgrenciId, geldi: true);
        await ayse.ElleDuzeltAsync(eski, TestVerisi.RizasizOgrenciId, geldi: true); // başka öğrencinin kaydı kalmalı
        Assert.Equal(2, await u.DbIleAsync(db => db.Yoklamalar.CountAsync(y => y.OgrenciId == TestVerisi.RizaliOgrenciId)));

        var yanit = await kamera.DeleteAsync($"/api/ogrenciler/{TestVerisi.RizaliOgrenciNo}");

        Assert.Equal(HttpStatusCode.NoContent, yanit.StatusCode);
        Assert.Equal(0, await u.DbIleAsync(db => db.Ogrenciler.CountAsync(o => o.Id == TestVerisi.RizaliOgrenciId)));
        Assert.Equal(0, await u.DbIleAsync(db => db.Yoklamalar.CountAsync(y => y.OgrenciId == TestVerisi.RizaliOgrenciId)));
        Assert.Equal(0, await u.DbIleAsync(db => db.DersOgrencileri.CountAsync(x => x.OgrenciId == TestVerisi.RizaliOgrenciId)));
        Assert.Equal(1, await u.DbIleAsync(db => db.Yoklamalar.CountAsync(y => y.OgrenciId == TestVerisi.RizasizOgrenciId)));

        var liste = await (await ayse.GetAsync($"/api/oturumlar/{acik.Id}/yoklama")).OkuAsync<Dto.OturumYoklamaDto>();
        Assert.DoesNotContain(liste.Ogrenciler, s => s.OgrenciId == TestVerisi.RizaliOgrenciId);
    }

    [Fact]
    public async Task Olmayan_ogrenciyi_silmek_404_doner()
    {
        using var u = new TestUygulamasi();
        var kamera = u.CihazIstemcisi();
        await kamera.DeleteAsync($"/api/ogrenciler/{TestVerisi.RizaliOgrenciNo}");

        var ikinci = await kamera.DeleteAsync($"/api/ogrenciler/{TestVerisi.RizaliOgrenciNo}");

        Assert.Equal(HttpStatusCode.NotFound, ikinci.StatusCode);
        Assert.Equal("OGRENCI_BULUNAMADI", (await ProblemYaniti.OkuAsync(ikinci)).Kod);
    }

    [Fact]
    public async Task Ogretmen_ogrenci_silemez()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanit = await ayse.DeleteAsync($"/api/ogrenciler/{TestVerisi.RizaliOgrenciNo}");

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
        Assert.Equal(1, await u.DbIleAsync(db => db.Ogrenciler.CountAsync(o => o.Id == TestVerisi.RizaliOgrenciId)));
    }
}
