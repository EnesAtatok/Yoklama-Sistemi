using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Yoklama.Ortak;

namespace Yoklama.Api.Guvenlik;

/// <summary>Kamera isteklerini X-Cihaz-Anahtari başlığıyla doğrular.</summary>
public sealed class CihazAnahtariIsleyici(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptionsMonitor<CihazAyarlari> cihazAyarlari)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Sema = "Cihaz";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(CihazBasligi.Ad, out var deger) || string.IsNullOrEmpty(deger.ToString()))
            return Task.FromResult(AuthenticateResult.NoResult());

        var gelen = Encoding.UTF8.GetBytes(deger.ToString());
        var eslesti = false;
        foreach (var anahtar in cihazAyarlari.CurrentValue.Anahtarlar)
        {
            if (string.IsNullOrEmpty(anahtar)) continue;
            // Sabit süreli karşılaştırma; döngü erken bitmez.
            eslesti |= CryptographicOperations.FixedTimeEquals(gelen, Encoding.UTF8.GetBytes(anahtar));
        }

        if (!eslesti)
            return Task.FromResult(AuthenticateResult.Fail("Cihaz anahtarı geçersiz."));

        var kimlik = new ClaimsIdentity([new Claim(Talepler.Rol, Talepler.CihazRolu)], Sema);
        var bilet = new AuthenticationTicket(new ClaimsPrincipal(kimlik), Sema);
        return Task.FromResult(AuthenticateResult.Success(bilet));
    }
}
