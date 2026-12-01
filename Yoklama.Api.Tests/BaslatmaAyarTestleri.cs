using System.Net;
using Microsoft.Extensions.Configuration;
using Yoklama.Api.Tests.Altyapi;

namespace Yoklama.Api.Tests;

/// <summary>Development dışındaki ortamda gizli anahtarlar eksik ya da geliştirme değerindeyse uygulama başlamamalı.</summary>
public sealed class BaslatmaAyarTestleri
{
    private sealed class YayinUygulamasi(IReadOnlyDictionary<string, string?> ayarlar) : TestUygulamasi
    {
        protected override string Ortam => "Production";
        protected override IReadOnlyDictionary<string, string?> Ayarlar => ayarlar;
        protected override bool TestVerisiYukle => false;
    }

    private static readonly string GuvenliJwt = "yayin-jwt-anahtari-" + new string('x', 40);
    private const string GuvenliCihaz = "yayin-cihaz-anahtari-0123456789";

    [Fact]
    public void Anahtarlar_eksikse_uygulama_baslamaz()
    {
        using var uygulama = new YayinUygulamasi(new Dictionary<string, string?>());

        var hata = Record.Exception(() => uygulama.CreateClient());

        Assert.NotNull(hata);
        var metin = hata!.ToString();
        Assert.Contains("Yoklama.Api başlatılamadı (Production ortamı)", metin);
        Assert.Contains("Jwt:Anahtar ayarlanmamış", metin);
        Assert.Contains("Cihaz:Anahtarlar boş", metin);
    }

    [Fact]
    public void Gelistirme_anahtarlariyla_uygulama_baslamaz()
    {
        var (jwt, cihaz) = GelistirmeDegerleri();
        using var uygulama = new YayinUygulamasi(new Dictionary<string, string?>
        {
            ["Jwt:Anahtar"] = jwt,
            ["Cihaz:Anahtarlar:0"] = cihaz
        });

        var hata = Record.Exception(() => uygulama.CreateClient());

        Assert.NotNull(hata);
        var metin = hata!.ToString();
        Assert.Contains("Jwt:Anahtar, appsettings.Development.json içindeki geliştirme değeriyle aynı", metin);
        Assert.Contains("Cihaz:Anahtarlar içinde appsettings.Development.json dosyasındaki geliştirme anahtarı var", metin);
    }

    [Fact]
    public void Kisa_jwt_anahtariyla_uygulama_baslamaz()
    {
        using var uygulama = new YayinUygulamasi(new Dictionary<string, string?>
        {
            ["Jwt:Anahtar"] = "kisa",
            ["Cihaz:Anahtarlar:0"] = GuvenliCihaz
        });

        var hata = Record.Exception(() => uygulama.CreateClient());

        Assert.NotNull(hata);
        Assert.Contains("Jwt:Anahtar en az 32 bayt olmalı", hata!.ToString());
    }

    [Fact]
    public async Task Gecerli_anahtarlarla_uygulama_baslar()
    {
        using var uygulama = new YayinUygulamasi(new Dictionary<string, string?>
        {
            ["Jwt:Anahtar"] = GuvenliJwt,
            ["Cihaz:Anahtarlar:0"] = GuvenliCihaz
        });

        var yanit = await uygulama.CreateClient().GetAsync("/api/dersler");

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
    }

    /// <summary>Değerler kopyalanmaz, repodaki dosyadan okunur; dosya değişse de test geçerli kalır.</summary>
    private static (string Jwt, string Cihaz) GelistirmeDegerleri()
    {
        var klasor = new DirectoryInfo(AppContext.BaseDirectory);
        while (klasor is not null && !File.Exists(Path.Combine(klasor.FullName, "Yoklama.Api", "appsettings.Development.json")))
            klasor = klasor.Parent;
        Assert.NotNull(klasor);

        var ayar = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(klasor!.FullName, "Yoklama.Api", "appsettings.Development.json"))
            .Build();
        return (ayar["Jwt:Anahtar"]!, ayar["Cihaz:Anahtarlar:0"]!);
    }
}
