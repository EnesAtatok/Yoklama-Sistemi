using System.Net;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

/// <summary>PUT /api/oturumlar/{id}/yoklama/{ogrenciId} (panel).</summary>
public sealed class ElleDuzeltmeTestleri
{
    [Fact]
    public async Task Elle_duzeltme_kaydi_gunceller_ve_kimin_yaptigini_saklar()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        var kamera = await (await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, mesafe: 61))
            .OkuAsync<YoklamaKaydiDto>();

        var yanit = await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.RizaliOgrenciId, geldi: false);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var dto = await yanit.OkuAsync<YoklamaKaydiDto>();
        Assert.Equal(kamera.Id, dto.Id);            // aynı kayıt, silinmedi
        Assert.False(dto.Geldi);
        Assert.Equal(YoklamaKaynagi.Elle, dto.Kaynak);
        Assert.Equal(TestVerisi.AyseId, dto.DuzeltenOgretmenId);
        Assert.NotNull(dto.DuzeltmeZamani);
        Assert.Equal(kamera.Zaman, dto.Zaman);      // ilk tanınma anı korunur
        Assert.Equal(61, dto.Mesafe);               // kamera kanıtı korunur

        var db = await u.DbIleAsync(d => d.Yoklamalar.AsNoTracking().SingleAsync());
        Assert.False(db.Geldi);
        Assert.Equal(TestVerisi.AyseId, db.DuzeltenOgretmenId);
    }

    [Fact]
    public async Task Gelmedi_duzeltmesinden_sonra_kamera_ayni_kaydi_tekrar_gonderirse_kayit_gelmedi_kalir()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        var kamera = u.CihazIstemcisi();
        await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo);
        await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.RizaliOgrenciId, geldi: false);

        var tekrar = await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo);

        Assert.Equal(HttpStatusCode.OK, tekrar.StatusCode);
        var dto = await tekrar.OkuAsync<YoklamaKaydiDto>();
        Assert.False(dto.Geldi);
        Assert.Equal(YoklamaKaynagi.Elle, dto.Kaynak);
        var kayitlar = await u.DbIleAsync(d => d.Yoklamalar.AsNoTracking().ToListAsync());
        Assert.False(Assert.Single(kayitlar).Geldi);
    }

    [Fact]
    public async Task Gelmedi_duzeltmesinden_once_taninan_kayit_kuyruktan_gelirse_gelmedi_kalir()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        var kamera = u.CihazIstemcisi();
        var tanima = DateTimeOffset.UtcNow;
        await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, tanima);
        await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.RizaliOgrenciId, geldi: false);

        var tekrar = await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, tanima);

        Assert.Equal(HttpStatusCode.OK, tekrar.StatusCode);
        Assert.False((await tekrar.OkuAsync<YoklamaKaydiDto>()).Geldi);
    }

    [Fact]
    public async Task Gelmedi_duzeltmesinden_sonra_kamera_yeniden_tanirsa_kayit_tekrar_geldi_olur()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        var kamera = u.CihazIstemcisi();
        var ilk = await (await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, DateTimeOffset.UtcNow))
            .OkuAsync<YoklamaKaydiDto>();
        var duzeltme = await (await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.RizaliOgrenciId, geldi: false))
            .OkuAsync<YoklamaKaydiDto>();

        var yeniAn = new DateTimeOffset(DateTime.SpecifyKind(duzeltme.DuzeltmeZamani!.Value, DateTimeKind.Utc)).AddSeconds(5);
        var yanit = await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, yeniAn, mesafe: 55);

        Assert.Equal(HttpStatusCode.Created, yanit.StatusCode);
        var dto = await yanit.OkuAsync<YoklamaKaydiDto>();
        Assert.Equal(ilk.Id, dto.Id);
        Assert.True(dto.Geldi);
        Assert.Equal(YoklamaKaynagi.Kamera, dto.Kaynak);
        Assert.Equal(55, dto.Mesafe);
        Assert.Equal(TestVerisi.AyseId, dto.DuzeltenOgretmenId); // düzeltme izi kalır

        var durum = await (await kamera.GetAsync($"/api/oturumlar/{oturum.Id}/gelenler")).OkuAsync<KameraOturumDurumuDto>();
        Assert.Equal(TestVerisi.RizaliOgrenciNo, Assert.Single(durum.Gelenler).OgrenciNo);
    }

    [Fact]
    public async Task Kamera_oturum_durumu_geri_alinan_ogrenciyi_gostermez()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        var kamera = u.CihazIstemcisi();
        await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo);

        var once = await (await kamera.GetAsync($"/api/oturumlar/{oturum.Id}/gelenler")).OkuAsync<KameraOturumDurumuDto>();
        await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.RizaliOgrenciId, geldi: false);
        var sonra = await (await kamera.GetAsync($"/api/oturumlar/{oturum.Id}/gelenler")).OkuAsync<KameraOturumDurumuDto>();

        Assert.Single(once.Gelenler);
        Assert.Empty(sonra.Gelenler);
        Assert.True(sonra.Toplam > 0);
        Assert.Equal(HttpStatusCode.NotFound, (await kamera.GetAsync("/api/oturumlar/99999/gelenler")).StatusCode);
    }

    [Fact]
    public async Task Rizasiz_ogrenci_elle_isaretlenebilir()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.RizasizOgrenciId, geldi: true);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var dto = await yanit.OkuAsync<YoklamaKaydiDto>();
        Assert.True(dto.Geldi);
        Assert.Equal(YoklamaKaynagi.Elle, dto.Kaynak);
        Assert.Null(dto.Mesafe);
    }

    [Fact]
    public async Task Kapali_oturumda_elle_duzeltme_yapilabilir()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturumId = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, DateTime.UtcNow.AddDays(-7), DateTime.UtcNow.AddDays(-7).AddHours(2));

        var yanit = await ayse.ElleDuzeltAsync(oturumId, TestVerisi.RizaliOgrenciId, geldi: true);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
    }

    [Fact]
    public async Task Baskasinin_oturumunda_elle_duzeltme_yapilamaz()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);
        var burak = await u.OgretmenIstemcisiAsync(TestVerisi.BurakEposta);

        var yanit = await burak.ElleDuzeltAsync(oturum.Id, TestVerisi.RizaliOgrenciId, geldi: true);

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        Assert.Equal(0, await u.DbIleAsync(d => d.Yoklamalar.CountAsync()));
    }

    [Fact]
    public async Task Derse_kayitli_olmayan_ogrenci_elle_isaretlenemez()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.BurakOgrencisiId, geldi: true);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        Assert.Equal("DERSE_KAYITLI_DEGIL", (await ProblemYaniti.OkuAsync(yanit)).Kod);
    }

    [Fact]
    public async Task Geldi_alani_eksikse_400_doner()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await ayse.PutAsync($"/api/oturumlar/{oturum.Id}/yoklama/{TestVerisi.RizaliOgrenciId}",
            new StringContent("{\"kaynak\":\"elle\"}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        Assert.Equal(0, await u.DbIleAsync(d => d.Yoklamalar.CountAsync()));
    }
}
