using Yoklama.Api.Guvenlik;
using Yoklama.Api.Servisler;
using Yoklama.Ortak;

namespace Yoklama.Api.Uclar;

internal static class YoklamaUclari
{
    public static IEndpointRouteBuilder MapYoklamaUclari(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/yoklama", Gonder)
            .WithTags("Yoklama")
            .RequireAuthorization(Politikalar.Cihaz)
            .WithName("YoklamaGonder")
            .WithSummary("Kameranın tanıdığı öğrenciyi kaydeder. İlk kayıtta 201, aynı kayıt tekrar gelirse 200 ve mevcut kayıt.")
            .WithDescription("Ret kodları (kalıcı, kuyruktan atılmalı): 404 OTURUM_BULUNAMADI / OGRENCI_BULUNAMADI, "
                             + "422 DERSE_KAYITLI_DEGIL / RIZA_YOK / OTURUM_KAPALI / ZAMAN_GECERSIZ, 400 GECERSIZ_ISTEK. "
                             + "5xx ve ağ hataları tekrar denenmeli.")
            .Produces<YoklamaKaydiDto>(StatusCodes.Status201Created)
            .Produces<YoklamaKaydiDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static async Task<IResult> Gonder(YoklamaGonderIstegi istek, YoklamaServisi s, CancellationToken ct)
    {
        var sonuc = await s.KameraYoklamasiAsync(istek, ct);
        if (sonuc.Hata is not null) return sonuc.Hata.Yanit();
        return sonuc.Yeni
            ? TypedResults.Created($"/api/oturumlar/{sonuc.Deger!.OturumId}/yoklama", sonuc.Deger)
            : TypedResults.Ok(sonuc.Deger);
    }
}
