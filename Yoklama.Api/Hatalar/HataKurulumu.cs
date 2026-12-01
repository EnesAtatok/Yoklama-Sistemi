using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Veri;

namespace Yoklama.Api.Hatalar;

internal static class HataKurulumu
{
    public static IServiceCollection AddYoklamaHatalari(this IServiceCollection services)
    {
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            // Çerçevenin ürettiği hatalar (404, 405, 415, 500 ...) da aynı biçime ve Türkçe metne getirilir.
            var p = ctx.ProblemDetails;
            var durum = p.Status ?? ctx.HttpContext.Response.StatusCode;
            p.Status = durum;
            p.Title = Sorun.Baslik(durum);
            p.Detail ??= Sorun.VarsayilanMesaj(durum);
            p.Extensions.TryAdd("kod", Sorun.VarsayilanKod(durum));
            p.Extensions.TryAdd("mesaj", p.Detail);
            p.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier;
        });
        services.AddExceptionHandler<GenelHataIsleyici>();

        // Gövde okunamazsa (bozuk JSON, yanlış tür) her ortamda istisna fırlatılsın ki GenelHataIsleyici
        // aynı biçimde 400 yazsın (yoksa geliştirmede HTML hata sayfası, yayında boş 400 döner).
        services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
        return services;
    }
}

internal sealed class GenelHataIsleyici(IProblemDetailsService problemServisi, ILogger<GenelHataIsleyici> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception hata, CancellationToken ct)
    {
        int durum;
        string kod, mesaj;

        if (hata is BadHttpRequestException kotuIstek)
        {
            durum = kotuIstek.StatusCode;
            kod = Sorun.VarsayilanKod(durum);
            mesaj = durum == StatusCodes.Status415UnsupportedMediaType
                ? Sorun.VarsayilanMesaj(durum)
                : "İstek okunamadı. Gövdenin geçerli JSON olduğundan ve alanların doğru türde olduğundan emin olun.";
            logger.LogInformation(hata, "Geçersiz istek: {Yol}", ctx.Request.Path);
        }
        else if (hata is DbUpdateException db && TekilIhlal.Mi(db))
        {
            // Uçların kendisi yakalamadığı bir yarış kalırsa bile 500 değil 409 dönsün.
            durum = StatusCodes.Status409Conflict;
            kod = SorunKodlari.Cakisma;
            mesaj = "Kayıt aynı anda başka bir istekle değişti. İsteği tekrar deneyin.";
            logger.LogWarning(hata, "Tekil indeks çakışması: {Yontem} {Yol}", ctx.Request.Method, ctx.Request.Path);
        }
        else
        {
            durum = StatusCodes.Status500InternalServerError;
            kod = SorunKodlari.SunucuHatasi;
            mesaj = Sorun.VarsayilanMesaj(durum);
            logger.LogError(hata, "Beklenmeyen hata: {Yontem} {Yol}", ctx.Request.Method, ctx.Request.Path);
        }

        ctx.Response.StatusCode = durum;
        return await problemServisi.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = ctx,
            Exception = hata,
            ProblemDetails = new ProblemDetails
            {
                Status = durum,
                Detail = mesaj,
                Extensions = { ["kod"] = kod, ["mesaj"] = mesaj }
            }
        });
    }
}
