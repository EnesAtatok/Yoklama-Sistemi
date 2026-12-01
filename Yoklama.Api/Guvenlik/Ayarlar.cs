using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Yoklama.Api.Guvenlik;

public sealed class JwtAyarlari
{
    public const string Bolum = "Jwt";

    /// <summary>HMAC-SHA256 imza anahtarı. Gizli: yalnızca user-secrets / ortam değişkeni (Jwt__Anahtar).</summary>
    public string? Anahtar { get; set; }
    public string Yayinci { get; set; } = "Yoklama.Api";
    public string Hedef { get; set; } = "Yoklama.Panel";
    public int SureDakika { get; set; } = 480;

    public SymmetricSecurityKey ImzaAnahtari() =>
        new(Encoding.UTF8.GetBytes(Anahtar ?? throw new InvalidOperationException("Jwt:Anahtar ayarlanmamış.")));
}

public sealed class CihazAyarlari
{
    public const string Bolum = "Cihaz";

    /// <summary>Kabul edilen cihaz anahtarları. Gizli: ortam değişkeni Cihaz__Anahtarlar__0, __1 ...</summary>
    public string[] Anahtarlar { get; set; } = [];
}
