using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Yoklama.Api.Tests.Altyapi;

namespace Yoklama.Api.Tests;

/// <summary>CORS: Excel dosya adı başlığı başka adresteki panele açık olmalı.</summary>
public sealed class CorsTestleri
{
    private const string Panel = "http://localhost:5173";

    [Fact]
    public async Task Izinli_kaynaga_Content_Disposition_basligi_acilir()
    {
        using var u = new OrtamUygulamasi("Testing", new Dictionary<string, string?> { ["Cors:IzinliKaynaklar:0"] = Panel });
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var istek = new HttpRequestMessage(HttpMethod.Get, $"/api/raporlar/ders/{TestVerisi.AyseDersId}/excel");
        istek.Headers.Add("Origin", Panel);

        var yanit = await ayse.SendAsync(istek);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.Equal(Panel, Assert.Single(yanit.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Contains("Content-Disposition", string.Join(",", yanit.Headers.GetValues("Access-Control-Expose-Headers")),
            StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(yanit.Content.Headers.ContentDisposition);
    }

    [Fact]
    public async Task Izinsiz_kaynaga_CORS_basliklari_verilmez()
    {
        using var u = new OrtamUygulamasi("Testing", new Dictionary<string, string?> { ["Cors:IzinliKaynaklar:0"] = Panel });
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var istek = new HttpRequestMessage(HttpMethod.Get, $"/api/raporlar/ders/{TestVerisi.AyseDersId}/excel");
        istek.Headers.Add("Origin", "http://kotu.example");

        var yanit = await ayse.SendAsync(istek);

        Assert.False(yanit.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(yanit.Headers.Contains("Access-Control-Expose-Headers"));
    }
}

/// <summary>SignalR OturumBitti olayı.</summary>
public sealed class OturumBittiTestleri
{
    private static async Task<(TestUygulamasi U, HttpClient Ayse, int OturumId, HubConnection Hub, List<JsonElement> Olaylar)> HazirlaAsync()
    {
        var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        var hub = await u.HubBaglantisiAsync(await u.TokenAlAsync(TestVerisi.AyseEposta));
        var olaylar = new List<JsonElement>();
        hub.On<JsonElement>("OturumBitti", o => { lock (olaylar) olaylar.Add(o); });
        await hub.InvokeAsync("OturumaAboneOl", oturum.Id);
        return (u, ayse, oturum.Id, hub, olaylar);
    }

    [Fact]
    public async Task Oturum_bitirilince_gruba_OturumBitti_oturumId_ve_bitis_ile_gelir()
    {
        var (u, ayse, oturumId, hub, olaylar) = await HazirlaAsync();
        using var _u = u;
        await using var _h = hub;

        var bitti = await (await ayse.PostAsync($"/api/oturumlar/{oturumId}/bitir", null)).OkuAsync<Ortak.OturumDto>();
        await BekleAsync(() => olaylar.Count > 0);

        var olay = Assert.Single(olaylar);
        Assert.Equal(oturumId, olay.GetProperty("oturumId").GetInt32());
        Assert.Equal(bitti.Bitis!.Value, olay.GetProperty("bitis").GetDateTime().ToUniversalTime(), TimeSpan.FromMilliseconds(1));
        Assert.EndsWith("Z", olay.GetProperty("bitis").GetString());
    }

    [Fact]
    public async Task Zaten_kapali_oturum_tekrar_bitirilince_OturumBitti_gonderilmez()
    {
        var (u, ayse, oturumId, hub, olaylar) = await HazirlaAsync();
        using var _u = u;
        await using var _h = hub;
        await ayse.PostAsync($"/api/oturumlar/{oturumId}/bitir", null);
        await BekleAsync(() => olaylar.Count > 0);

        var tekrar = await ayse.PostAsync($"/api/oturumlar/{oturumId}/bitir", null);
        await Task.Delay(300);

        Assert.Equal(HttpStatusCode.OK, tekrar.StatusCode);
        Assert.Single(olaylar);
    }

    [Fact]
    public async Task Eszamanli_bitir_isteklerinde_OturumBitti_bir_kez_gider()
    {
        var (u, ayse, oturumId, hub, olaylar) = await HazirlaAsync();
        using var _u = u;
        await using var _h = hub;

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => ayse.PostAsync($"/api/oturumlar/{oturumId}/bitir", null))));
        await BekleAsync(() => olaylar.Count > 0);
        await Task.Delay(300);

        Assert.All(yanitlar, y => Assert.Equal(HttpStatusCode.OK, y.StatusCode));
        Assert.Single((await Task.WhenAll(yanitlar.Select(y => y.OkuAsync<Ortak.OturumDto>()))).Select(o => o.Bitis).Distinct());
        Assert.Single(olaylar);
    }

    private static async Task BekleAsync(Func<bool> kosul)
    {
        for (var i = 0; i < 50 && !kosul(); i++) await Task.Delay(100);
        Assert.True(kosul(), "Olay 5 sn içinde gelmedi.");
    }
}

/// <summary>POST /api/auth/giris hız sınırı (IP başına).</summary>
public sealed class HizSiniriTestleri
{
    /// <summary>TestServer'da istemci IP'si yoktur; testte X-Test-Ip başlığından atanır.</summary>
    private sealed class TestIpFiltresi : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> sonraki) => app =>
        {
            app.Use((ctx, devam) =>
            {
                if (ctx.Request.Headers.TryGetValue("X-Test-Ip", out var ip))
                    ctx.Connection.RemoteIpAddress = IPAddress.Parse(ip.ToString());
                return devam(ctx);
            });
            sonraki(app);
        };
    }

    private static OrtamUygulamasi Uygulama(int izin) => new("Testing",
        new Dictionary<string, string?>
        {
            ["HizSiniri:Giris:IzinSayisi"] = izin.ToString(),
            ["HizSiniri:Giris:PencereSaniye"] = "60"
        },
        s => s.AddSingleton<IStartupFilter, TestIpFiltresi>());

    private static Task<HttpResponseMessage> GirisAsync(HttpClient istemci, string ip, string sifre)
    {
        var istek = new HttpRequestMessage(HttpMethod.Post, "/api/auth/giris")
        {
            Content = JsonContent.Create(new { eposta = TestVerisi.AyseEposta, sifre })
        };
        istek.Headers.Add("X-Test-Ip", ip);
        return istemci.SendAsync(istek);
    }

    [Fact]
    public async Task Sinir_asilinca_429_COK_FAZLA_DENEME_ve_Retry_After_doner()
    {
        using var u = Uygulama(izin: 3);
        var istemci = u.CreateClient();

        var ilkUc = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++) ilkUc.Add((await GirisAsync(istemci, "10.0.0.1", "yanlis")).StatusCode);
        var dorduncu = await GirisAsync(istemci, "10.0.0.1", TestVerisi.Sifre); // doğru şifre de olsa reddedilir

        Assert.All(ilkUc, d => Assert.Equal(HttpStatusCode.Unauthorized, d));
        Assert.Equal(HttpStatusCode.TooManyRequests, dorduncu.StatusCode);
        var p = await ProblemYaniti.OkuAsync(dorduncu);
        Assert.Equal("COK_FAZLA_DENEME", p.Kod);
        Assert.Equal(429, p.Status);
        Assert.Contains("saniye sonra tekrar deneyin", p.Mesaj);
        Assert.True(int.Parse(dorduncu.Headers.GetValues("Retry-After").Single()) is > 0 and <= 60);
        Assert.Contains("rfc6585#section-4", await dorduncu.Content.ReadAsStringAsync()); // diğer hatalar gibi "type" var
    }

    [Fact]
    public async Task Sinir_IP_basinadir_baska_IP_etkilenmez()
    {
        using var u = Uygulama(izin: 2);
        var istemci = u.CreateClient();
        await GirisAsync(istemci, "10.0.0.1", "yanlis");
        await GirisAsync(istemci, "10.0.0.1", "yanlis");

        var ayniIp = await GirisAsync(istemci, "10.0.0.1", TestVerisi.Sifre);
        var baskaIp = await GirisAsync(istemci, "10.0.0.2", TestVerisi.Sifre);

        Assert.Equal(HttpStatusCode.TooManyRequests, ayniIp.StatusCode);
        Assert.Equal(HttpStatusCode.OK, baskaIp.StatusCode);
    }

    [Fact]
    public async Task Sinir_yalnizca_giris_ucundadir()
    {
        using var u = Uygulama(izin: 1);
        var istemci = u.CreateClient();
        var giris = await (await GirisAsync(istemci, "10.0.0.1", TestVerisi.Sifre)).OkuAsync<Dto.GirisYaniti>();
        istemci.DefaultRequestHeaders.Authorization = new("Bearer", giris.Token);

        var engellenen = await GirisAsync(istemci, "10.0.0.1", TestVerisi.Sifre);
        var dersler = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
        {
            var istek = new HttpRequestMessage(HttpMethod.Get, "/api/dersler");
            istek.Headers.Add("X-Test-Ip", "10.0.0.1");
            return istemci.SendAsync(istek);
        }));

        Assert.Equal(HttpStatusCode.TooManyRequests, engellenen.StatusCode);
        Assert.All(dersler, d => Assert.Equal(HttpStatusCode.OK, d.StatusCode));
    }

    [Fact]
    public async Task Sifir_sinir_kapatir()
    {
        using var u = Uygulama(izin: 0);
        var istemci = u.CreateClient();

        var durumlar = new List<HttpStatusCode>();
        for (var i = 0; i < 15; i++) durumlar.Add((await GirisAsync(istemci, "10.0.0.1", "yanlis")).StatusCode);

        Assert.All(durumlar, d => Assert.Equal(HttpStatusCode.Unauthorized, d));
    }
}

/// <summary>Swagger: Development'ta açık, diğer ortamlarda kapalı; Swagger:Acik ile açılır.</summary>
public sealed class SwaggerTestleri
{
    private static async Task<(HttpStatusCode Json, HttpStatusCode Arayuz)> DurumAsync(OrtamUygulamasi u)
    {
        var istemci = u.CreateClient();
        return ((await istemci.GetAsync("/swagger/v1/swagger.json")).StatusCode,
                (await istemci.GetAsync("/swagger/index.html")).StatusCode);
    }

    [Fact]
    public async Task Production_varsayilaninda_swagger_kapali()
    {
        using var u = new OrtamUygulamasi("Production");

        var (json, arayuz) = await DurumAsync(u);
        var kok = await u.CreateClient().GetAsync("/swagger/v1/swagger.json");

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (json, arayuz));
        Assert.Equal("application/problem+json", kok.Content.Headers.ContentType?.MediaType); // SPA'ya düşmez
    }

    [Fact]
    public async Task Production_ayarla_acilir()
    {
        using var u = new OrtamUygulamasi("Production", new Dictionary<string, string?> { ["Swagger:Acik"] = "true" });

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), await DurumAsync(u));
    }

    [Fact]
    public async Task Development_varsayilaninda_acik_ayarla_kapatilabilir()
    {
        // Tohum yolu ve müdür tohumu boşaltılır: test kendi verisini kullanır.
        using var acik = new OrtamUygulamasi("Development", new Dictionary<string, string?>
        {
            ["Tohum:OrnekVeriYolu"] = "",
            ["Tohum:MudurEposta"] = ""
        });
        using var kapali = new OrtamUygulamasi("Development", new Dictionary<string, string?>
        {
            ["Tohum:OrnekVeriYolu"] = "",
            ["Tohum:MudurEposta"] = "",
            ["Swagger:Acik"] = "false"
        });

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), await DurumAsync(acik));
        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), await DurumAsync(kapali));
    }
}
