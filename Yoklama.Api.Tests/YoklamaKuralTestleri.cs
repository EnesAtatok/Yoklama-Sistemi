using System.Net;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

/// <summary>POST /api/yoklama kuralları (kamera).</summary>
public sealed class YoklamaKuralTestleri
{
    [Fact]
    public async Task Rizali_ve_derse_kayitli_ogrenci_kaydedilir()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, mesafe: 51.3);

        Assert.Equal(HttpStatusCode.Created, yanit.StatusCode);
        var kayit = await yanit.OkuAsync<YoklamaKaydiDto>();
        Assert.Equal(TestVerisi.RizaliOgrenciId, kayit.OgrenciId);
        Assert.Equal(TestVerisi.RizaliOgrenciNo, kayit.OgrenciNo);
        Assert.Equal(YoklamaKaynagi.Kamera, kayit.Kaynak);
        Assert.Equal(51.3, kayit.Mesafe);
        Assert.True(kayit.Geldi);
        Assert.Null(kayit.DuzeltenOgretmenId);
    }

    [Fact]
    public async Task Kapali_oturuma_kamera_kaydi_reddedilir()
    {
        using var u = new TestUygulamasi();
        var simdi = DateTime.UtcNow;
        var oturumId = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, simdi.AddHours(-3), simdi.AddHours(-2));

        var yanit = await u.CihazIstemcisi().YoklamaGonderAsync(oturumId, TestVerisi.RizaliOgrenciNo);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        Assert.Equal("OTURUM_KAPALI", (await ProblemYaniti.OkuAsync(yanit)).Kod);
        Assert.Equal(0, await u.DbIleAsync(db => db.Yoklamalar.CountAsync()));
    }

    [Fact]
    public async Task Kapali_oturuma_aralik_icindeki_zamanla_cevrimdisi_kayit_kabul_edilir()
    {
        using var u = new TestUygulamasi();
        var simdi = DateTime.UtcNow;
        var oturumId = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, simdi.AddHours(-3), simdi.AddHours(-2));
        var zaman = new DateTimeOffset(simdi.AddHours(-3).AddMinutes(5)).ToOffset(TimeSpan.FromHours(3)); // +03:00 ile gönder

        var yanit = await u.CihazIstemcisi().YoklamaGonderAsync(oturumId, TestVerisi.RizaliOgrenciNo, zaman);

        Assert.Equal(HttpStatusCode.Created, yanit.StatusCode);
        var kayit = await yanit.OkuAsync<YoklamaKaydiDto>();
        Assert.Equal(zaman.UtcDateTime, kayit.Zaman, TimeSpan.FromMilliseconds(1));
        Assert.Equal(DateTimeKind.Utc, kayit.Zaman.Kind);
    }

    [Fact]
    public async Task Derse_kayitli_olmayan_ogrenciye_kamera_kaydi_reddedilir()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.BurakOgrencisiNo);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        Assert.Equal("DERSE_KAYITLI_DEGIL", (await ProblemYaniti.OkuAsync(yanit)).Kod);
    }

    [Fact]
    public async Task Rizasiz_ogrenciye_kamera_kaydi_reddedilir()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.RizasizOgrenciNo);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        var p = await ProblemYaniti.OkuAsync(yanit);
        Assert.Equal("RIZA_YOK", p.Kod);
        Assert.Contains("elle", p.Mesaj);
    }

    [Fact]
    public async Task Ayni_ogrenci_iki_kez_gonderilince_tek_kayit_olusur()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);
        var kamera = u.CihazIstemcisi();

        var ilk = await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, mesafe: 40);
        var ikinci = await kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, mesafe: 70);

        Assert.Equal(HttpStatusCode.Created, ilk.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ikinci.StatusCode);
        var a = await ilk.OkuAsync<YoklamaKaydiDto>();
        var b = await ikinci.OkuAsync<YoklamaKaydiDto>();
        Assert.Equal(a, b); // mevcut kayıt olduğu gibi döner; ikinci mesafe yazılmaz
        Assert.Equal(1, await u.DbIleAsync(db => db.Yoklamalar.CountAsync()));
    }

    [Fact]
    public async Task Olmayan_ogrenci_ve_oturum_404_gecersiz_numara_400_doner()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);
        var kamera = u.CihazIstemcisi();

        var olmayanOgrenci = await kamera.YoklamaGonderAsync(oturum.Id, "9999999999");
        var olmayanOturum = await kamera.YoklamaGonderAsync(98765, TestVerisi.RizaliOgrenciNo);
        var kisaNumara = await kamera.YoklamaGonderAsync(oturum.Id, "123");

        Assert.Equal("OGRENCI_BULUNAMADI", (await ProblemYaniti.OkuAsync(olmayanOgrenci)).Kod);
        Assert.Equal("OTURUM_BULUNAMADI", (await ProblemYaniti.OkuAsync(olmayanOturum)).Kod);
        Assert.Equal(HttpStatusCode.BadRequest, kisaNumara.StatusCode);
        Assert.Contains($"{OgrenciNoKurali.Uzunluk} haneli", (await ProblemYaniti.OkuAsync(kisaNumara)).Mesaj);
    }

    [Fact]
    public async Task Ileri_tarihli_zaman_reddedilir()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, DateTimeOffset.UtcNow.AddHours(1));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        Assert.Equal("ZAMAN_GECERSIZ", (await ProblemYaniti.OkuAsync(yanit)).Kod);
    }

    [Fact]
    public async Task Oturum_alani_eksikse_400_doner()
    {
        using var u = new TestUygulamasi();

        var yanit = await u.CihazIstemcisi().PostAsync("/api/yoklama",
            new StringContent($"{{\"ogrenciNo\":\"{TestVerisi.RizaliOgrenciNo}\"}}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        await ProblemYaniti.OkuAsync(yanit);
    }

    [Fact]
    public async Task Ogretmen_tokeniyla_kamera_ucu_kullanilamaz()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await ayse.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo);

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
    }
}
