using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Yoklama.Api.Hatalar;
using Yoklama.Ortak;

namespace Yoklama.Api.Guvenlik;

/// <summary>401 ve 403 yanıtlarını da diğer hatalar gibi Türkçe ProblemDetails olarak yazar.</summary>
internal sealed class ProblemYetkiSonucuIsleyici : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _varsayilan = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext ctx, AuthorizationPolicy policy, PolicyAuthorizationResult sonuc)
    {
        if (sonuc.Challenged)
        {
            var jwt = policy.AuthenticationSchemes.Contains(JwtBearerDefaults.AuthenticationScheme);
            var cihaz = policy.AuthenticationSchemes.Contains(CihazAnahtariIsleyici.Sema);
            var mesaj = (jwt, cihaz) switch
            {
                (true, true) => $"Giriş yapmanız (Authorization: Bearer <token>) ya da geçerli bir {CihazBasligi.Ad} başlığı göndermeniz gerekiyor.",
                (false, true) => $"Geçerli bir {CihazBasligi.Ad} başlığı gerekiyor.",
                _ => "Giriş yapmanız gerekiyor. Authorization: Bearer <token> başlığını gönderin; oturumunuz sona erdiyse yeniden giriş yapın."
            };
            if (jwt) ctx.Response.Headers.WWWAuthenticate = "Bearer";
            await Sorun.YazAsync(ctx, StatusCodes.Status401Unauthorized, SorunKodlari.KimlikDogrulamaGerekli, mesaj);
            return;
        }

        if (sonuc.Forbidden)
        {
            await Sorun.YazAsync(ctx, StatusCodes.Status403Forbidden, SorunKodlari.YetkiYok, "Bu işlem için yetkiniz yok.");
            return;
        }

        await _varsayilan.HandleAsync(next, ctx, policy, sonuc);
    }
}
