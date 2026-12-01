using System.Net;
using System.Net.Http.Json;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

public sealed class OturumTestleri
{
    [Fact]
    public async Task Oturum_baslatilir_ve_acik_doner()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);

        Assert.Equal(TestVerisi.AyseDersId, oturum.DersId);
        Assert.Equal(OturumDurumu.Acik, oturum.Durum);
        Assert.Null(oturum.Bitis);
        Assert.Equal(DateTimeKind.Utc, oturum.Baslangic.Kind);
    }

    [Fact]
    public async Task Ayni_derste_ikinci_acik_oturum_reddedilir()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var ilk = await ayse.OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await ayse.PostAsJsonAsync("/api/oturumlar", new { dersId = TestVerisi.AyseDersId });

        Assert.Equal(HttpStatusCode.Conflict, yanit.StatusCode);
        var p = await ProblemYaniti.OkuAsync(yanit);
        Assert.Equal("ACIK_OTURUM_VAR", p.Kod);
        Assert.Contains($"#{ilk.Id}", p.Mesaj);
    }

    [Fact]
    public async Task Baskasinin_dersinde_oturum_baslatilamaz()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanit = await ayse.PostAsJsonAsync("/api/oturumlar", new { dersId = TestVerisi.BurakDersId });

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        Assert.Equal("DERS_BULUNAMADI", (await ProblemYaniti.OkuAsync(yanit)).Kod);
    }

    [Fact]
    public async Task Oturum_bitirilir_tekrar_bitirmek_hata_vermez_ve_yeni_oturum_acilabilir()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);

        var bitti = await (await ayse.PostAsync($"/api/oturumlar/{oturum.Id}/bitir", null)).OkuAsync<OturumDto>();
        var tekrar = await ayse.PostAsync($"/api/oturumlar/{oturum.Id}/bitir", null);

        Assert.Equal(OturumDurumu.Kapali, bitti.Durum);
        Assert.NotNull(bitti.Bitis);
        Assert.Equal(HttpStatusCode.OK, tekrar.StatusCode);
        Assert.Equal(bitti.Bitis, (await tekrar.OkuAsync<OturumDto>()).Bitis); // ikinci çağrı bitişi değiştirmez
        await ayse.OturumAcAsync(TestVerisi.AyseDersId);
    }

    [Fact]
    public async Task Baskasinin_oturumu_bitirilemez()
    {
        using var u = new TestUygulamasi();
        var burak = await u.OgretmenIstemcisiAsync(TestVerisi.BurakEposta);
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);

        var yanit = await burak.PostAsync($"/api/oturumlar/{oturum.Id}/bitir", null);

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
    }

    [Fact]
    public async Task Kamera_aktif_oturumlari_ders_bilgisiyle_gorur()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);
        await u.KapaliOturumEkleAsync(TestVerisi.BurakDersId, DateTime.UtcNow.AddHours(-3), DateTime.UtcNow.AddHours(-2));

        var aktif = await u.CihazIstemcisi().GetFromJsonAsync<List<AktifOturumDto>>("/api/oturumlar/aktif", OrtakJson.Secenekler);

        var a = Assert.Single(aktif!);
        Assert.Equal(oturum.Id, a.Id);
        Assert.Equal("TST101", a.DersKod);
    }

    [Fact]
    public async Task Ogretmen_aktif_oturum_ucunu_kullanamaz()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanit = await ayse.GetAsync("/api/oturumlar/aktif");

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
    }

    [Fact]
    public async Task Oturum_yoklamasi_tum_ders_ogrencilerini_ve_ozeti_doner()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo);

        var y = await ayse.GetFromJsonAsync<Dto.OturumYoklamaDto>($"/api/oturumlar/{oturum.Id}/yoklama", OrtakJson.Secenekler);

        Assert.Equal(oturum.Id, y!.Oturum.Id);
        Assert.Equal("TST101", y.Ders.Kod);
        Assert.Equal(2, y.ToplamOgrenci);
        Assert.Equal(1, y.GelenSayisi);
        Assert.Equal(1, y.KameraSayisi);
        Assert.Equal(0, y.ElleSayisi);
        Assert.Equal(50.0, y.KatilimYuzdesi);
        Assert.Collection(y.Ogrenciler,
            s => { Assert.True(s.Geldi); Assert.Equal(YoklamaKaynagi.Kamera, s.Kaynak); Assert.Equal(42.5, s.Mesafe); },
            s => { Assert.False(s.Geldi); Assert.Null(s.Zaman); Assert.Null(s.Kaynak); });
    }

    [Fact]
    public async Task Baskasinin_oturum_yoklamasi_gorulemez()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);
        var burak = await u.OgretmenIstemcisiAsync(TestVerisi.BurakEposta);

        var yanit = await burak.GetAsync($"/api/oturumlar/{oturum.Id}/yoklama");

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        Assert.Equal("OTURUM_BULUNAMADI", (await ProblemYaniti.OkuAsync(yanit)).Kod);
    }
}
