using System.Net;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

/// <summary>POST/DELETE /api/dersler/{id}/ogrenciler (panel).</summary>
public sealed class DersKayitTestleri
{
    private const string YeniNo = "9000000020";

    [Fact]
    public async Task Kamerada_kaydedilen_ogrenci_derse_eklenince_yoklamaya_girebilir()
    {
        // K4'ün akışı uçtan uca: kayıt ekranı → öğretmen derse ekler → kamera yoklama alır.
        using var u = new TestUygulamasi();
        var kamera = u.CihazIstemcisi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        await kamera.OgrenciKaydetAsync(YeniNo, "Yeni Öğrenci");
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        var once = await kamera.YoklamaGonderAsync(oturum.Id, YeniNo);

        var ekle = await ayse.DerseEkleAsync(TestVerisi.AyseDersId, YeniNo);
        var sonra = await kamera.YoklamaGonderAsync(oturum.Id, YeniNo);

        Assert.Equal("DERSE_KAYITLI_DEGIL", (await ProblemYaniti.OkuAsync(once)).Kod);
        Assert.Equal(HttpStatusCode.Created, ekle.StatusCode);
        Assert.Equal(YeniNo, (await ekle.OkuAsync<OgrenciDto>()).OgrenciNo);
        Assert.Equal(HttpStatusCode.Created, sonra.StatusCode);
    }

    [Fact]
    public async Task Kamera_kayit_ekraninda_ogrenciyi_herhangi_bir_derse_ekler_ve_yoklama_alir()
    {
        // Kayıt ekranında ders seçimi: öğretmen beklenmeden öğrenci seçilen derse yazılır (kamera her dersi görür).
        using var u = new TestUygulamasi();
        var kamera = u.CihazIstemcisi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        await kamera.OgrenciKaydetAsync(YeniNo, "Yeni Öğrenci");

        var ekle = await kamera.DerseEkleAsync(TestVerisi.AyseDersId, YeniNo);
        var tekrar = await kamera.DerseEkleAsync(TestVerisi.AyseDersId, YeniNo);
        var baskaDers = await kamera.DerseEkleAsync(TestVerisi.BurakDersId, YeniNo);
        var olmayanDers = await kamera.DerseEkleAsync(999, YeniNo);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        var yoklama = await kamera.YoklamaGonderAsync(oturum.Id, YeniNo);

        Assert.Equal(HttpStatusCode.Created, ekle.StatusCode);
        Assert.Equal(HttpStatusCode.OK, tekrar.StatusCode);
        Assert.Equal(HttpStatusCode.Created, baskaDers.StatusCode);
        Assert.Equal("DERS_BULUNAMADI", (await ProblemYaniti.OkuAsync(olmayanDers)).Kod);
        Assert.Equal(HttpStatusCode.Created, yoklama.StatusCode);
    }

    [Fact]
    public async Task Zaten_kayitli_ogrenci_tekrar_eklenince_200_doner()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanit = await ayse.DerseEkleAsync(TestVerisi.AyseDersId, TestVerisi.RizaliOgrenciNo);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.Equal(2, await u.DbIleAsync(db => db.DersOgrencileri.CountAsync(x => x.DersId == TestVerisi.AyseDersId)));
    }

    [Fact]
    public async Task Eszamanli_ders_kaydi_biri_201_digerleri_200()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => ayse.DerseEkleAsync(TestVerisi.AyseDersId, TestVerisi.BurakOgrencisiNo))));

        Assert.Equal(1, yanitlar.Count(y => y.StatusCode == HttpStatusCode.Created));
        Assert.Equal(7, yanitlar.Count(y => y.StatusCode == HttpStatusCode.OK));
    }

    [Fact]
    public async Task Baskasinin_dersine_ogrenci_eklenemez_ve_cikarilamaz()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var ekle = await ayse.DerseEkleAsync(TestVerisi.BurakDersId, TestVerisi.RizaliOgrenciNo);
        var cikar = await ayse.DeleteAsync($"/api/dersler/{TestVerisi.BurakDersId}/ogrenciler/{TestVerisi.BurakOgrencisiId}");

        Assert.Equal(HttpStatusCode.NotFound, ekle.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, cikar.StatusCode);
        Assert.Equal(1, await u.DbIleAsync(db => db.DersOgrencileri.CountAsync(x => x.DersId == TestVerisi.BurakDersId)));
    }

    [Fact]
    public async Task Kayitli_olmayan_numara_404_gecersiz_numara_400()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yok = await ayse.DerseEkleAsync(TestVerisi.AyseDersId, "9999999999");
        var gecersiz = await ayse.DerseEkleAsync(TestVerisi.AyseDersId, "12");

        Assert.Equal("OGRENCI_BULUNAMADI", (await ProblemYaniti.OkuAsync(yok)).Kod);
        Assert.Equal(HttpStatusCode.BadRequest, gecersiz.StatusCode);
    }

    [Fact]
    public async Task Dersten_cikarilan_ogrencinin_eski_kayitlari_silinmez_ama_listede_gorunmez_yeniden_eklenince_doner()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo);

        var cikar = await ayse.DeleteAsync($"/api/dersler/{TestVerisi.AyseDersId}/ogrenciler/{TestVerisi.RizaliOgrenciId}");
        var sonra = await (await ayse.GetAsync($"/api/oturumlar/{oturum.Id}/yoklama")).OkuAsync<Dto.OturumYoklamaDto>();

        Assert.Equal(HttpStatusCode.NoContent, cikar.StatusCode);
        Assert.DoesNotContain(sonra.Ogrenciler, s => s.OgrenciId == TestVerisi.RizaliOgrenciId);
        Assert.Equal(1, sonra.ToplamOgrenci);
        Assert.Equal(0, sonra.GelenSayisi); // çıkarılan öğrencinin kaydı sayılara da girmez
        Assert.Equal(1, await u.DbIleAsync(db => db.Yoklamalar.CountAsync(y => y.OgrenciId == TestVerisi.RizaliOgrenciId)));

        // Dersten çıkmış öğrenci elle de işaretlenemez.
        var elle = await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.RizaliOgrenciId, geldi: true);
        Assert.Equal("DERSE_KAYITLI_DEGIL", (await ProblemYaniti.OkuAsync(elle)).Kod);

        await ayse.DerseEkleAsync(TestVerisi.AyseDersId, TestVerisi.RizaliOgrenciNo);
        var geri = await (await ayse.GetAsync($"/api/oturumlar/{oturum.Id}/yoklama")).OkuAsync<Dto.OturumYoklamaDto>();
        Assert.True(geri.Ogrenciler.Single(s => s.OgrenciId == TestVerisi.RizaliOgrenciId).Geldi);
    }

    [Fact]
    public async Task Derste_olmayan_ogrenciyi_cikarmak_hata_vermez()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanit = await ayse.DeleteAsync($"/api/dersler/{TestVerisi.AyseDersId}/ogrenciler/{TestVerisi.BurakOgrencisiId}");

        Assert.Equal(HttpStatusCode.NoContent, yanit.StatusCode);
    }
}
