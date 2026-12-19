using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Yoklama.Api.Dto;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

/// <summary>Müdür girişi ve /api/mudur uçları. Veri değiştiren testler kendi uygulamasını açar.</summary>
public sealed class MudurTestleri
{
    private const string MudurEposta = "mudur@test.edu.tr";

    private static async Task<TestUygulamasi> UygulamaAsync()
    {
        var u = new TestUygulamasi();
        _ = u.CreateClient(); // ana makineyi kurar, test verisi yüklenir
        await u.DbIleAsync(async db =>
        {
            var hasher = new PasswordHasher<Ogretmen>();
            var mudur = new Ogretmen { AdSoyad = "Test Müdür", Eposta = MudurEposta, Rol = Roller.Mudur };
            mudur.SifreHash = hasher.HashPassword(mudur, TestVerisi.Sifre);
            db.Ogretmenler.Add(mudur);
            return await db.SaveChangesAsync();
        });
        return u;
    }

    private static async Task<List<MudurDersDto>> DersleriAlAsync(HttpClient mudur) =>
        (await mudur.GetFromJsonAsync<List<MudurDersDto>>("/api/mudur/dersler", OrtakJson.Secenekler))!;

    private static async Task<List<DersDto>> OgretmenDersleriAsync(TestUygulamasi u, string eposta) =>
        (await (await u.OgretmenIstemcisiAsync(eposta)).GetFromJsonAsync<List<DersDto>>("/api/dersler", OrtakJson.Secenekler))!;

    [Fact]
    public async Task Giris_yaniti_rolu_icerir()
    {
        using var u = await UygulamaAsync();
        var istemci = u.CreateClient();

        var mudur = await (await istemci.PostAsJsonAsync("/api/auth/giris", new { eposta = MudurEposta, sifre = TestVerisi.Sifre }))
            .Content.ReadFromJsonAsync<GirisYaniti>(OrtakJson.Secenekler);
        var ogretmen = await (await istemci.PostAsJsonAsync("/api/auth/giris", new { eposta = TestVerisi.AyseEposta, sifre = TestVerisi.Sifre }))
            .Content.ReadFromJsonAsync<GirisYaniti>(OrtakJson.Secenekler);

        Assert.Equal("mudur", mudur!.Rol);
        Assert.Equal("ogretmen", ogretmen!.Rol);
    }

    [Fact]
    public async Task Ogretmen_ve_anonim_mudur_uclarina_giremez()
    {
        using var u = await UygulamaAsync();

        var ogretmen = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).GetAsync("/api/mudur/dersler");
        var anonim = await u.CreateClient().GetAsync("/api/mudur/ogretmenler");
        var cihaz = await u.CihazIstemcisi().GetAsync("/api/mudur/dersler");

        Assert.Equal(HttpStatusCode.Forbidden, ogretmen.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonim.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, cihaz.StatusCode);
    }

    [Fact]
    public async Task Mudur_ogretmenleri_ve_butun_dersleri_gorur()
    {
        using var u = await UygulamaAsync();
        var mudur = await u.OgretmenIstemcisiAsync(MudurEposta);

        var ogretmenler = await mudur.GetFromJsonAsync<List<MudurOgretmenDto>>("/api/mudur/ogretmenler", OrtakJson.Secenekler);
        var dersler = await DersleriAlAsync(mudur);

        Assert.Equal([TestVerisi.AyseId, TestVerisi.BurakId], ogretmenler!.Select(o => o.Id)); // müdür listede yok
        Assert.Equal(["TST101", "TST201"], dersler.Select(d => d.Kod));
        var a = dersler[0];
        Assert.Equal((TestVerisi.AyseId, "Ayşe Öğretmen", 2, false), (a.OgretmenId, a.OgretmenAdSoyad, a.OgrenciSayisi, a.AcikOturumVar));
    }

    [Fact]
    public async Task Ders_baska_ogretmene_atanir_ve_eski_ogretmen_artik_goremez()
    {
        using var u = await UygulamaAsync();
        var mudur = await u.OgretmenIstemcisiAsync(MudurEposta);

        var yanit = await mudur.PutAsJsonAsync($"/api/mudur/dersler/{TestVerisi.BurakDersId}/ogretmen", new { ogretmenId = TestVerisi.AyseId });

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var dto = await yanit.Content.ReadFromJsonAsync<MudurDersDto>(OrtakJson.Secenekler);
        Assert.Equal((TestVerisi.AyseId, "Ayşe Öğretmen"), (dto!.OgretmenId, dto.OgretmenAdSoyad));
        Assert.Equal([TestVerisi.AyseDersId, TestVerisi.BurakDersId], (await OgretmenDersleriAsync(u, TestVerisi.AyseEposta)).Select(d => d.Id));
        Assert.Empty(await OgretmenDersleriAsync(u, TestVerisi.BurakEposta));
    }

    [Fact]
    public async Task Acik_oturumu_olan_ders_atanamaz()
    {
        using var u = await UygulamaAsync();
        await (await u.OgretmenIstemcisiAsync(TestVerisi.BurakEposta)).OturumAcAsync(TestVerisi.BurakDersId);
        var mudur = await u.OgretmenIstemcisiAsync(MudurEposta);

        var yanit = await mudur.PutAsJsonAsync($"/api/mudur/dersler/{TestVerisi.BurakDersId}/ogretmen", new { ogretmenId = TestVerisi.AyseId });

        Assert.Equal(HttpStatusCode.Conflict, yanit.StatusCode);
        Assert.Equal("ACIK_OTURUM_VAR", (await ProblemYaniti.OkuAsync(yanit)).Kod);
        Assert.True((await DersleriAlAsync(mudur)).Single(d => d.Id == TestVerisi.BurakDersId).AcikOturumVar);
    }

    [Fact]
    public async Task Mudure_ya_da_olmayan_kisiye_ders_atanamaz()
    {
        using var u = await UygulamaAsync();
        var mudur = await u.OgretmenIstemcisiAsync(MudurEposta);
        var mudurId = await u.DbIleAsync(db => Task.FromResult(db.Ogretmenler.Single(o => o.Rol == Roller.Mudur).Id));

        var mudureAtama = await mudur.PutAsJsonAsync($"/api/mudur/dersler/{TestVerisi.AyseDersId}/ogretmen", new { ogretmenId = mudurId });
        var olmayan = await mudur.PutAsJsonAsync($"/api/mudur/dersler/{TestVerisi.AyseDersId}/ogretmen", new { ogretmenId = 999 });
        var olmayanDers = await mudur.PutAsJsonAsync("/api/mudur/dersler/999/ogretmen", new { ogretmenId = TestVerisi.AyseId });

        Assert.Equal(HttpStatusCode.BadRequest, mudureAtama.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, olmayan.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, olmayanDers.StatusCode);
    }

    [Fact]
    public async Task Mudur_yeni_ders_olusturur_ve_ogretmen_dersi_gorur()
    {
        using var u = await UygulamaAsync();
        var mudur = await u.OgretmenIstemcisiAsync(MudurEposta);

        var yanit = await mudur.PostAsJsonAsync("/api/mudur/dersler", new { kod = " blm401 ", ad = " Bilgisayar Grafikleri ", ogretmenId = TestVerisi.BurakId });

        Assert.Equal(HttpStatusCode.Created, yanit.StatusCode);
        var dto = await yanit.Content.ReadFromJsonAsync<MudurDersDto>(OrtakJson.Secenekler);
        Assert.Equal(("BLM401", "Bilgisayar Grafikleri", TestVerisi.BurakId, 0, false),
            (dto!.Kod, dto.Ad, dto.OgretmenId, dto.OgrenciSayisi, dto.AcikOturumVar));
        Assert.Contains(await OgretmenDersleriAsync(u, TestVerisi.BurakEposta), d => d.Kod == "BLM401");
    }

    [Fact]
    public async Task Ayni_kodla_ya_da_eksik_bilgiyle_ders_olusturulamaz()
    {
        using var u = await UygulamaAsync();
        var mudur = await u.OgretmenIstemcisiAsync(MudurEposta);

        var tekrar = await mudur.PostAsJsonAsync("/api/mudur/dersler", new { kod = "tst101", ad = "Kopya", ogretmenId = TestVerisi.AyseId });
        var eksik = await mudur.PostAsJsonAsync("/api/mudur/dersler", new { kod = "", ad = "", ogretmenId = 0 });

        Assert.Equal(HttpStatusCode.Conflict, tekrar.StatusCode);
        Assert.Equal("DERS_KODU_KULLANIMDA", (await ProblemYaniti.OkuAsync(tekrar)).Kod);
        Assert.Equal(HttpStatusCode.BadRequest, eksik.StatusCode);
        Assert.Equal(2, (await DersleriAlAsync(mudur)).Count);
    }
}
