using System.Reflection;
using System.Reflection.Emit;
using Yoklama.Api.Guvenlik;
using Yoklama.Api.Tests.Altyapi;

namespace Yoklama.Api.Tests;

/// <summary>
/// openapi-uret.sh için başlangıç denetimi yalnızca giriş derlemesi Swagger CLI (dotnet-swagger) olduğunda atlanır.
/// Bu testler, atlamanın hiçbir ayar, ayar dosyası değeri ya da ortam değişkeniyle tetiklenemediğini gösterir.
/// Ortam değişkeni sürecin tamamını etkilediği için sınıf paralel çalışmaz.
/// </summary>
[CollectionDefinition(nameof(BelgeUretimiTestleri), DisableParallelization = true)]
public sealed class BelgeUretimiKoleksiyonu;

[Collection(nameof(BelgeUretimiTestleri))]
public sealed class BelgeUretimiTestleri
{
    [Fact]
    public void Yalnizca_dotnet_swagger_adli_giris_derlemesi_belge_uretimi_sayilir()
    {
        var swaggerCli = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("dotnet-swagger"), AssemblyBuilderAccess.Run);
        var baskaAd = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("dotnet-swagger-sahte"), AssemblyBuilderAccess.Run);

        Assert.True(AyarDogrulayici.BelgeUretimiMi(swaggerCli));
        Assert.False(AyarDogrulayici.BelgeUretimiMi(baskaAd));
        Assert.False(AyarDogrulayici.BelgeUretimiMi(null));
        Assert.False(AyarDogrulayici.BelgeUretimiMi(typeof(Program).Assembly));
        Assert.False(AyarDogrulayici.BelgeUretimiMi(Assembly.GetEntryAssembly())); // test çalıştırıcısı
    }

    private sealed class SahteBayrakliYayin(IReadOnlyDictionary<string, string?> ayarlar) : TestUygulamasi
    {
        protected override string Ortam => "Production";
        protected override IReadOnlyDictionary<string, string?> Ayarlar => ayarlar;
        protected override bool TestVerisiYukle => false;
    }

    /// <summary>Denetimi atlatmaya çalışan akla gelebilecek ayar adları; hiçbiri okunmaz.</summary>
    private static readonly string[] SahteBayraklar =
    [
        "BelgeUretimi", "OpenApi:Uret", "Swagger:Cli", "SwaggerCli", "DotnetSwagger", "dotnet-swagger",
        "AyarDenetimi:Atla", "BaslangicDenetimi", "SkipStartupValidation", "Yoklama:BelgeUretimi"
    ];

    [Fact]
    public void Ayar_ya_da_ayar_dosyasi_degeriyle_baslangic_denetimi_atlatilamaz()
    {
        // UseSetting, appsettings.*.json ile aynı yapılandırma sistemine yazar.
        var ayarlar = SahteBayraklar.ToDictionary(k => k, _ => (string?)"true");
        using var uygulama = new SahteBayrakliYayin(ayarlar);

        var hata = Record.Exception(() => uygulama.CreateClient());

        Assert.NotNull(hata);
        Assert.Contains("Yoklama.Api başlatılamadı (Production ortamı)", hata!.ToString());
    }

    [Fact]
    public void Ortam_degiskeniyle_baslangic_denetimi_atlatilamaz()
    {
        var adlar = SahteBayraklar.Select(b => b.Replace(":", "__").Replace("-", "_"))
            .Concat(["DOTNET_SWAGGER", "ASPNETCORE_BelgeUretimi", "DOTNET_BelgeUretimi"])
            .ToArray();
        try
        {
            foreach (var ad in adlar) Environment.SetEnvironmentVariable(ad, "true");
            using var uygulama = new SahteBayrakliYayin(new Dictionary<string, string?>());

            var hata = Record.Exception(() => uygulama.CreateClient());

            Assert.NotNull(hata);
            Assert.Contains("Yoklama.Api başlatılamadı (Production ortamı)", hata!.ToString());
        }
        finally
        {
            foreach (var ad in adlar) Environment.SetEnvironmentVariable(ad, null);
        }
    }
}
