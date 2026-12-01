using System.Text;

namespace Yoklama.Api.Guvenlik;

/// <summary>
/// Uygulama başlarken gizli anahtarları denetler.
/// Her ortamda: JWT anahtarı ve en az bir cihaz anahtarı tanımlı olmalı.
/// Development dışındaki her ortamda ayrıca: anahtarlar appsettings.Development.json'daki (repoda açık duran)
/// geliştirme değerleriyle aynı olamaz ve yeterince uzun olmalı. Aksi halde uygulama başlamaz.
/// </summary>
public static class AyarDogrulayici
{
    public const int JwtEnAzBayt = 32;
    public const int CihazEnAzKarakter = 16;
    private const string GelistirmeDosyasi = "appsettings.Development.json";

    public static void Dogrula(IConfiguration ayarlar, IHostEnvironment ortam)
    {
        var hatalar = new List<string>();

        var jwt = ayarlar[$"{JwtAyarlari.Bolum}:Anahtar"];
        var cihazlar = (ayarlar.GetSection($"{CihazAyarlari.Bolum}:Anahtarlar").Get<string[]>() ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToArray();

        if (string.IsNullOrWhiteSpace(jwt))
            hatalar.Add("Jwt:Anahtar ayarlanmamış. Ortam değişkeni: Jwt__Anahtar (geliştirmede user-secrets de olur).");
        else if (Encoding.UTF8.GetByteCount(jwt) < JwtEnAzBayt)
            hatalar.Add($"Jwt:Anahtar en az {JwtEnAzBayt} bayt olmalı.");

        if (cihazlar.Length == 0)
            hatalar.Add("Cihaz:Anahtarlar boş. En az bir cihaz anahtarı tanımlayın. Ortam değişkeni: Cihaz__Anahtarlar__0.");

        if (!ortam.IsDevelopment())
        {
            var (gelistirmeJwt, gelistirmeCihazlari) = GelistirmeDegerleriniOku(ortam.ContentRootPath);

            if (!string.IsNullOrEmpty(jwt) && jwt == gelistirmeJwt)
                hatalar.Add($"Jwt:Anahtar, {GelistirmeDosyasi} içindeki geliştirme değeriyle aynı. Bu değer repoda açık duruyor; yayında farklı ve gizli bir anahtar kullanın.");

            foreach (var cihaz in cihazlar)
            {
                if (gelistirmeCihazlari.Contains(cihaz))
                    hatalar.Add($"Cihaz:Anahtarlar içinde {GelistirmeDosyasi} dosyasındaki geliştirme anahtarı var. Yayında farklı ve gizli bir anahtar kullanın.");
                else if (cihaz.Length < CihazEnAzKarakter)
                    hatalar.Add($"Cihaz anahtarları en az {CihazEnAzKarakter} karakter olmalı.");
            }
        }

        if (hatalar.Count > 0)
        {
            throw new InvalidOperationException(
                $"Yoklama.Api başlatılamadı ({ortam.EnvironmentName} ortamı). Şu ayarları düzeltin:"
                + Environment.NewLine + " - " + string.Join(Environment.NewLine + " - ", hatalar.Distinct()));
        }
    }

    /// <summary>Swagger CLI'ın giriş derlemesinin adı (Swashbuckle.AspNetCore.Cli).</summary>
    public const string SwaggerCliDerlemesi = "dotnet-swagger";

    /// <summary>
    /// Uygulama, openapi-uret.sh'deki Swagger CLI tarafından yalnızca şema üretmek için mi yükleniyor?
    /// Bilerek yalnızca giriş derlemesinin adına bakar: hiçbir ayar, ayar dosyası ya da ortam değişkeni
    /// başlangıç denetimini atlatamaz.
    /// </summary>
    public static bool BelgeUretimiMi(System.Reflection.Assembly? girisDerlemesi) =>
        girisDerlemesi?.GetName().Name == SwaggerCliDerlemesi;

    private static (string? Jwt, HashSet<string> Cihazlar) GelistirmeDegerleriniOku(string kok)
    {
        var yol = Path.Combine(kok, GelistirmeDosyasi);
        if (!File.Exists(yol)) return (null, []);

        var gelistirme = new ConfigurationBuilder().AddJsonFile(yol, optional: true, reloadOnChange: false).Build();
        var cihazlar = gelistirme.GetSection($"{CihazAyarlari.Bolum}:Anahtarlar").Get<string[]>() ?? [];
        return (gelistirme[$"{JwtAyarlari.Bolum}:Anahtar"], cihazlar.Where(x => !string.IsNullOrEmpty(x)).ToHashSet());
    }
}
