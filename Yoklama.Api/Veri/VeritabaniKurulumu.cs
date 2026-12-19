using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Yoklama.Api.Veri;

internal static class VeritabaniKurulumu
{
    /// <summary>
    /// DbContext'i kaydeder. Bağlantı dizesi ayar okunduğu anda (geç) çözülür; göreli dosya yolu
    /// çalışılan klasöre değil uygulama köküne (ContentRoot) göre yorumlanır.
    /// </summary>
    public static IServiceCollection AddYoklamaVeritabani(this IServiceCollection services)
    {
        services.AddDbContext<YoklamaDbContext>((sp, o) =>
        {
            var ayarlar = sp.GetRequiredService<IConfiguration>();
            var ortam = sp.GetRequiredService<IHostEnvironment>();
            var ham = ayarlar.GetConnectionString("Yoklama")
                      ?? throw new InvalidOperationException("ConnectionStrings:Yoklama ayarlanmamış.");

            var csb = new SqliteConnectionStringBuilder(ham);
            if (csb.DataSource != ":memory:" && !csb.DataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
                && !Path.IsPathRooted(csb.DataSource))
            {
                csb.DataSource = Path.Combine(ortam.ContentRootPath, csb.DataSource);
            }
            o.UseSqlite(csb.ToString());
        });
        services.AddScoped<IPasswordHasher<Ogretmen>, PasswordHasher<Ogretmen>>();
        return services;
    }

    /// <summary>Migration'ları uygular; Development ortamında veritabanı boşsa örnek veriyi yükler.</summary>
    public static async Task HazirlaAsync(this WebApplication app)
    {
        await using var kapsam = app.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<YoklamaDbContext>();
        var logger = kapsam.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Yoklama.Api.Veritabani");

        await db.Database.MigrateAsync();

        if (!app.Environment.IsDevelopment()) return;

        var hasher = kapsam.ServiceProvider.GetRequiredService<IPasswordHasher<Ogretmen>>();
        await OrnekVeriyiYukleAsync(app, db, hasher, logger);
        await MuduruHazirlaAsync(app.Configuration, db, hasher, logger);
    }

    private static async Task OrnekVeriyiYukleAsync(WebApplication app, YoklamaDbContext db, IPasswordHasher<Ogretmen> hasher, ILogger logger)
    {
        var yol = app.Configuration["Tohum:OrnekVeriYolu"];
        if (string.IsNullOrWhiteSpace(yol)) return;

        var sifre = app.Configuration["Tohum:GelistirmeSifresi"];
        if (string.IsNullOrWhiteSpace(sifre))
        {
            logger.LogWarning("Tohum:GelistirmeSifresi ayarlanmamış, örnek veri yüklenmedi.");
            return;
        }

        var tamYol = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, yol));
        await OrnekVeriTohumu.YukleAsync(db, tamYol, sifre, hasher, logger);
    }

    /// <summary>
    /// Tohum:MudurEposta / Tohum:MudurSifresi verilmişse ve o e-postada hesap yoksa müdür hesabını açar.
    /// Mevcut veritabanında da çalışır (örnek veri yalnızca boş veritabanına yüklenir). Var olan hesaba dokunmaz.
    /// </summary>
    private static async Task MuduruHazirlaAsync(IConfiguration ayarlar, YoklamaDbContext db, IPasswordHasher<Ogretmen> hasher, ILogger logger)
    {
        var eposta = ayarlar["Tohum:MudurEposta"]?.Trim().ToLowerInvariant();
        var sifre = ayarlar["Tohum:MudurSifresi"];
        if (string.IsNullOrEmpty(eposta) || string.IsNullOrEmpty(sifre)) return;
        if (await db.Ogretmenler.AnyAsync(o => o.Eposta == eposta)) return;

        var mudur = new Ogretmen
        {
            AdSoyad = ayarlar["Tohum:MudurAdSoyad"] is { Length: > 0 } ad ? ad : "Müdür",
            Eposta = eposta,
            Rol = Roller.Mudur
        };
        mudur.SifreHash = hasher.HashPassword(mudur, sifre);
        db.Ogretmenler.Add(mudur);
        await db.SaveChangesAsync();
        logger.LogInformation("Müdür hesabı oluşturuldu: {Eposta}", eposta);
    }
}
