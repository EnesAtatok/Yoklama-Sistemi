using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Yoklama.Api.Veri;

namespace Yoklama.Api.Guvenlik;

public sealed class JwtServisi(IOptions<JwtAyarlari> ayarlar, TimeProvider saat)
{
    public (string Token, DateTime SonGecerlilik) Olustur(Ogretmen ogretmen)
    {
        var a = ayarlar.Value;
        var simdi = saat.GetUtcNow().UtcDateTime;
        var son = simdi.AddMinutes(a.SureDakika);

        var tanim = new SecurityTokenDescriptor
        {
            Issuer = a.Yayinci,
            Audience = a.Hedef,
            IssuedAt = simdi,
            NotBefore = simdi,
            Expires = son,
            Subject = new ClaimsIdentity(
            [
                new Claim(Talepler.OgretmenId, ogretmen.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(Talepler.Eposta, ogretmen.Eposta),
                new Claim(Talepler.AdSoyad, ogretmen.AdSoyad),
                new Claim(Talepler.Rol, ogretmen.Rol)
            ]),
            SigningCredentials = new SigningCredentials(a.ImzaAnahtari(), SecurityAlgorithms.HmacSha256)
        };

        return (new JsonWebTokenHandler().CreateToken(tanim), son);
    }
}
