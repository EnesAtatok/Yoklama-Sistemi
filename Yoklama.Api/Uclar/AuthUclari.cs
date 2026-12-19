using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Dto;
using Yoklama.Api.Guvenlik;
using Yoklama.Api.Hatalar;
using Yoklama.Api.Veri;

namespace Yoklama.Api.Uclar;

internal static class AuthUclari
{
    private const string HataliGirisMesaji = "E-posta ya da şifre hatalı.";

    // Olmayan e-postada da hash doğrulaması yapılır; yanıt süresi e-postanın kayıtlı olup olmadığını ele vermesin.
    private static readonly Lazy<string> SahteHash = new(() =>
        new PasswordHasher<Ogretmen>().HashPassword(new Ogretmen(), Guid.NewGuid().ToString()));

    public static IEndpointRouteBuilder MapAuthUclari(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth").WithTags("Kimlik");

        g.MapPost("/giris", GirisYap)
            .AllowAnonymous()
            .RequireRateLimiting(HizSiniri.GirisPolitikasi)
            .WithName("GirisYap")
            .WithSummary("Öğretmen ya da müdür girişi; JWT ve rol döner. IP başına hız sınırı var (varsayılan dakikada 10 deneme), aşılınca 429.")
            .Produces<GirisYaniti>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return app;
    }

    private static async Task<IResult> GirisYap(
        GirisIstegi istek,
        YoklamaDbContext db,
        IPasswordHasher<Ogretmen> hasher,
        JwtServisi jwt,
        CancellationToken ct)
    {
        var eposta = (istek.Eposta ?? "").Trim().ToLowerInvariant();
        var hatalar = new Dictionary<string, string[]>();
        if (eposta.Length == 0) hatalar["eposta"] = ["E-posta boş olamaz."];
        if (string.IsNullOrEmpty(istek.Sifre)) hatalar["sifre"] = ["Şifre boş olamaz."];
        if (hatalar.Count > 0) return Sorun.Dogrulama(hatalar);

        var ogretmen = await db.Ogretmenler.SingleOrDefaultAsync(o => o.Eposta == eposta, ct);
        if (ogretmen is null)
        {
            hasher.VerifyHashedPassword(new Ogretmen(), SahteHash.Value, istek.Sifre);
            return Sorun.Olustur(StatusCodes.Status401Unauthorized, SorunKodlari.GirisHatali, HataliGirisMesaji);
        }

        var sonuc = hasher.VerifyHashedPassword(ogretmen, ogretmen.SifreHash, istek.Sifre);
        if (sonuc == PasswordVerificationResult.Failed)
            return Sorun.Olustur(StatusCodes.Status401Unauthorized, SorunKodlari.GirisHatali, HataliGirisMesaji);

        if (sonuc == PasswordVerificationResult.SuccessRehashNeeded)
        {
            ogretmen.SifreHash = hasher.HashPassword(ogretmen, istek.Sifre);
            await db.SaveChangesAsync(ct);
        }

        var (token, son) = jwt.Olustur(ogretmen);
        return TypedResults.Ok(new GirisYaniti(token, son, ogretmen.Dto(), ogretmen.Rol));
    }
}
