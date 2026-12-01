using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Yoklama.Api.Dto;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

public sealed class DersTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    [Fact]
    public async Task Ogretmen_yalnizca_kendi_derslerini_gorur()
    {
        var istemci = await uygulama.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var dersler = await istemci.GetFromJsonAsync<List<DersDto>>("/api/dersler", OrtakJson.Secenekler);

        var ders = Assert.Single(dersler!);
        Assert.Equal(new DersDto(TestVerisi.AyseDersId, "TST101", "Test Dersi A", TestVerisi.AyseId), ders);
    }

    [Fact]
    public async Task Ogretmen_baskasinin_dersinin_ogrencilerini_goremez()
    {
        var istemci = await uygulama.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanit = await istemci.GetAsync($"/api/dersler/{TestVerisi.BurakDersId}/ogrenciler");

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        var p = await ProblemYaniti.OkuAsync(yanit);
        Assert.Equal("DERS_BULUNAMADI", p.Kod);
    }

    [Fact]
    public async Task Ders_ogrencileri_riza_durumuyla_ve_numara_sirasiyla_doner()
    {
        var istemci = await uygulama.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var ogrenciler = await istemci.GetFromJsonAsync<List<OgrenciDto>>(
            $"/api/dersler/{TestVerisi.AyseDersId}/ogrenciler", OrtakJson.Secenekler);

        Assert.Collection(ogrenciler!,
            o => { Assert.Equal(TestVerisi.RizaliOgrenciNo, o.OgrenciNo); Assert.Equal(TestVerisi.RizaTarihi, o.RizaTarihi); Assert.Equal("v1", o.RizaSurumu); },
            o => { Assert.Equal(TestVerisi.RizasizOgrenciNo, o.OgrenciNo); Assert.Null(o.RizaTarihi); });
    }

    [Fact]
    public async Task Zamanlar_UTC_ISO8601_ve_alanlar_camelCase_doner()
    {
        var istemci = await uygulama.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var json = await istemci.GetStringAsync($"/api/dersler/{TestVerisi.AyseDersId}/ogrenciler");

        using var belge = JsonDocument.Parse(json);
        var ilk = belge.RootElement[0];
        Assert.Equal("2026-09-01T12:00:00Z", ilk.GetProperty("rizaTarihi").GetString());
        Assert.True(ilk.TryGetProperty("ogrenciNo", out _));
        Assert.Equal(JsonValueKind.Null, belge.RootElement[1].GetProperty("rizaTarihi").ValueKind);
    }

    [Fact]
    public async Task Kamera_cihaz_anahtariyla_herhangi_bir_dersin_ogrencilerini_alir()
    {
        var yanit = await uygulama.CihazIstemcisi().GetAsync($"/api/dersler/{TestVerisi.BurakDersId}/ogrenciler");

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var ogrenciler = await yanit.Content.ReadFromJsonAsync<List<OgrenciDto>>(OrtakJson.Secenekler);
        Assert.Equal(TestVerisi.BurakOgrencisiNo, Assert.Single(ogrenciler!).OgrenciNo);
    }

    [Fact]
    public async Task Kamera_butun_dersleri_listeler()
    {
        // Kayıt ekranında öğrencinin derslerini seçmek için
        var yanit = await uygulama.CihazIstemcisi().GetAsync("/api/dersler");

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var dersler = await yanit.Content.ReadFromJsonAsync<List<DersDto>>(OrtakJson.Secenekler);
        Assert.Equal(new[] { TestVerisi.AyseDersId, TestVerisi.BurakDersId }, dersler!.Select(d => d.Id));
    }

    [Fact]
    public async Task Kamera_ogretmen_ucunu_kullanamaz()
    {
        var kamera = uygulama.CihazIstemcisi();

        var oturumAc = await kamera.PostAsJsonAsync("/api/oturumlar", new { dersId = TestVerisi.AyseDersId });
        var derstenCikar = await kamera.DeleteAsync(
            $"/api/dersler/{TestVerisi.AyseDersId}/ogrenciler/{TestVerisi.RizaliOgrenciId}");

        Assert.Equal(HttpStatusCode.Unauthorized, oturumAc.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, derstenCikar.StatusCode);
    }

    [Fact]
    public async Task Yanlis_cihaz_anahtari_401_doner()
    {
        var yanit = await uygulama.CihazIstemcisi("yanlis-anahtar").GetAsync($"/api/dersler/{TestVerisi.AyseDersId}/ogrenciler");

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
        await ProblemYaniti.OkuAsync(yanit);
    }

    [Fact]
    public async Task Kimliksiz_istek_401_doner()
    {
        var yanit = await uygulama.CreateClient().GetAsync("/api/dersler");

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
        await ProblemYaniti.OkuAsync(yanit);
    }

    [Fact]
    public async Task Bilinmeyen_api_yolu_problem_404_doner()
    {
        var yanit = await uygulama.CreateClient().GetAsync("/api/boyle-bir-uc-yok");

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        await ProblemYaniti.OkuAsync(yanit);
    }
}
