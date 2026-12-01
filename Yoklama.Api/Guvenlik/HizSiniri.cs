using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Yoklama.Api.Hatalar;

namespace Yoklama.Api.Guvenlik;

/// <summary>Giriş ucunun hız sınırı (HizSiniri:Giris). IP başına, sabit pencere.</summary>
public sealed class GirisHizSiniriAyarlari
{
    public const string Bolum = "HizSiniri:Giris";

    /// <summary>Pencere başına izin verilen deneme sayısı (başarılı girişler dahil). 0 ya da negatif: sınır yok.</summary>
    public int IzinSayisi { get; set; } = 10;

    /// <summary>Pencere uzunluğu (saniye).</summary>
    public int PencereSaniye { get; set; } = 60;
}

internal static class HizSiniri
{
    public const string GirisPolitikasi = "giris";

    public static IServiceCollection AddYoklamaHizSiniri(this IServiceCollection services, IConfiguration ayarlar)
    {
        services.Configure<GirisHizSiniriAyarlari>(ayarlar.GetSection(GirisHizSiniriAyarlari.Bolum));
        services.AddRateLimiter(_ => { });

        // Ayarlar geç okunur (testler ve ortam değişkenleri de görülür).
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<GirisHizSiniriAyarlari>>((o, ayar) =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            o.AddPolicy(GirisPolitikasi, ctx =>
            {
                var a = ayar.Value;
                // Ters vekil arkasında bütün istekler vekilin IP'sinden gelir: README → Yayın → "Hız sınırı".
                var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "bilinmiyor";
                if (a.IzinSayisi <= 0) return RateLimitPartition.GetNoLimiter(ip);

                return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = a.IzinSayisi,
                    Window = TimeSpan.FromSeconds(Math.Max(1, a.PencereSaniye)),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });

            o.OnRejected = async (baglam, _) =>
            {
                var saniye = baglam.Lease.TryGetMetadata(MetadataName.RetryAfter, out var sure)
                    ? (int)Math.Ceiling(sure.TotalSeconds)
                    : ayar.Value.PencereSaniye;
                baglam.HttpContext.Response.Headers.RetryAfter = saniye.ToString(CultureInfo.InvariantCulture);
                await Sorun.YazAsync(baglam.HttpContext, StatusCodes.Status429TooManyRequests, SorunKodlari.CokFazlaDeneme,
                    $"Çok fazla giriş denemesi. {saniye} saniye sonra tekrar deneyin.");
            };
        });

        return services;
    }
}
