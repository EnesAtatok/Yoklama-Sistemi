using System.Globalization;
using System.Security.Claims;

namespace Yoklama.Api.Guvenlik;

/// <summary>JWT ve cihaz kimliğindeki talep (claim) adları.</summary>
public static class Talepler
{
    public const string OgretmenId = "sub";
    public const string Eposta = "email";
    public const string AdSoyad = "name";
    public const string Rol = "rol";
    public const string CihazRolu = "cihaz";

    /// <summary>JWT ile giriş yapmış öğretmenin kimliği; öğretmen değilse null.</summary>
    public static int? OgretmenIdGetir(this ClaimsPrincipal k)
    {
        var deger = k.FindFirst(OgretmenId)?.Value;
        return int.TryParse(deger, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
    }

    /// <summary>İstek geçerli bir cihaz anahtarıyla geldiyse true.</summary>
    public static bool CihazMi(this ClaimsPrincipal k) => k.HasClaim(Rol, CihazRolu);

    /// <summary>JWT ile giriş yapmış müdürse true.</summary>
    public static bool MudurMu(this ClaimsPrincipal k) => k.HasClaim(Rol, Veri.Roller.Mudur);
}
