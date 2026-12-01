using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Yoklama.Api.Dto;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

public sealed class AuthTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    [Fact]
    public async Task Dogru_sifreyle_giris_token_ve_ogretmen_doner()
    {
        var yanit = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris",
            new { eposta = "  AYSE@test.edu.tr ", sifre = TestVerisi.Sifre });

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var giris = await yanit.Content.ReadFromJsonAsync<GirisYaniti>(OrtakJson.Secenekler);
        Assert.False(string.IsNullOrWhiteSpace(giris!.Token));
        Assert.Equal(new OgretmenDto(TestVerisi.AyseId, "Ayşe Öğretmen", TestVerisi.AyseEposta), giris.Ogretmen);
        Assert.Equal(DateTimeKind.Utc, giris.SonGecerlilik.Kind);
    }

    [Fact]
    public async Task Yanlis_sifreyle_giris_reddedilir()
    {
        var yanit = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris",
            new { eposta = TestVerisi.AyseEposta, sifre = "yanlis-sifre" });

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
        var p = await ProblemYaniti.OkuAsync(yanit);
        Assert.Equal("GIRIS_HATALI", p.Kod);
        Assert.Equal("E-posta ya da şifre hatalı.", p.Mesaj);
    }

    [Fact]
    public async Task Olmayan_epostayla_giris_ayni_mesajla_reddedilir()
    {
        var yanit = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris",
            new { eposta = "kimse@test.edu.tr", sifre = TestVerisi.Sifre });

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
        var p = await ProblemYaniti.OkuAsync(yanit);
        Assert.Equal("E-posta ya da şifre hatalı.", p.Mesaj); // e-postanın kayıtlı olup olmadığı belli olmaz
    }

    [Fact]
    public async Task Bos_alanlarla_giris_400_doner()
    {
        var yanit = await uygulama.CreateClient().PostAsJsonAsync("/api/auth/giris", new { eposta = "", sifre = "" });

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        var p = await ProblemYaniti.OkuAsync(yanit);
        Assert.Equal("GECERSIZ_ISTEK", p.Kod);
    }

    [Fact]
    public async Task Bozuk_json_400_problem_doner()
    {
        var icerik = new StringContent("{ bozuk", new MediaTypeHeaderValue("application/json"));
        var yanit = await uygulama.CreateClient().PostAsync("/api/auth/giris", icerik);

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        await ProblemYaniti.OkuAsync(yanit);
    }

    [Fact]
    public async Task Gecersiz_token_401_doner()
    {
        var istemci = uygulama.CreateClient();
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "gecersiz.token.degeri");

        var yanit = await istemci.GetAsync("/api/dersler");

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
        var p = await ProblemYaniti.OkuAsync(yanit);
        Assert.Equal("KIMLIK_DOGRULAMA_GEREKLI", p.Kod);
    }
}
