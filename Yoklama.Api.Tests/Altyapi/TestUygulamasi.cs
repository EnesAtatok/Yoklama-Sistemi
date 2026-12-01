using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Yoklama.Api.Dto;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests.Altyapi;

/// <summary>
/// Uygulamayı bellekteki SQLite ile ayağa kaldırır. Migration'lar gerçekten uygulanır (Program.cs içinde),
/// ardından <see cref="TestVerisi"/> yüklenir. Her örnek kendi veritabanına sahiptir.
/// Veritabanı paylaşılan önbellekli (Cache=Shared) bellek içi SQLite'tır: her DbContext kendi bağlantısını açar,
/// böylece eşzamanlı istekler gerçek bir sunucudaki gibi ayrı bağlantılardan yazar. Açık tutulan
/// <c>_canliTut</c> bağlantısı veritabanının test boyunca silinmemesini sağlar.
/// </summary>
public class TestUygulamasi : WebApplicationFactory<Program>
{
    public const string JwtAnahtari = "test-jwt-anahtari-en-az-otuz-iki-bayt-uzunlugunda-0123456789";
    public const string CihazAnahtari = "test-cihaz-anahtari-0123456789";

    private readonly string _baglantiDizesi = $"Data Source=yoklama-test-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
    private SqliteConnection? _canliTut;

    /// <summary>Ortam adı. Varsayılan "Testing": örnek veri tohumlanmaz, geliştirme ayarları yüklenmez.</summary>
    protected virtual string Ortam => "Testing";

    /// <summary>Ortama verilecek ayarlar. null değer = ayarı hiç verme.</summary>
    protected virtual IReadOnlyDictionary<string, string?> Ayarlar => new Dictionary<string, string?>
    {
        ["Jwt:Anahtar"] = JwtAnahtari,
        ["Cihaz:Anahtarlar:0"] = CihazAnahtari,
        // Testler aynı IP'den (TestServer) çok sayıda giriş yapar; sınır yalnızca HizSiniriTestleri'nde düşürülür.
        ["HizSiniri:Giris:IzinSayisi"] = "100000"
    };

    /// <summary>Alt sınıfların test servislerine ekleme yapması için (ör. sahte IP ara katmanı).</summary>
    protected virtual void TestServisleri(IServiceCollection services) { }

    /// <summary>false ise test verisi yüklenmez (ör. başlatma testleri).</summary>
    protected virtual bool TestVerisiYukle => true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _canliTut = new SqliteConnection(_baglantiDizesi);
        _canliTut.Open();
        builder.UseEnvironment(Ortam);
        foreach (var (anahtar, deger) in Ayarlar)
        {
            if (deger is not null) builder.UseSetting(anahtar, deger);
        }

        builder.ConfigureTestServices(services =>
        {
            var eski = services.Single(d => d.ServiceType == typeof(DbContextOptions<YoklamaDbContext>));
            services.Remove(eski);
            services.AddDbContext<YoklamaDbContext>(o => o.UseSqlite(_baglantiDizesi));
            TestServisleri(services);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        if (TestVerisiYukle)
        {
            using var kapsam = host.Services.CreateScope();
            TestVerisi.Yukle(kapsam.ServiceProvider);
        }
        return host;
    }

    public async Task<T> DbIleAsync<T>(Func<YoklamaDbContext, Task<T>> islem)
    {
        using var kapsam = Services.CreateScope();
        return await islem(kapsam.ServiceProvider.GetRequiredService<YoklamaDbContext>());
    }

    public async Task<string> TokenAlAsync(string eposta, string sifre = TestVerisi.Sifre)
    {
        var yanit = await CreateClient().PostAsJsonAsync("/api/auth/giris", new { eposta, sifre });
        yanit.EnsureSuccessStatusCode();
        var giris = await yanit.Content.ReadFromJsonAsync<GirisYaniti>(OrtakJson.Secenekler);
        return giris!.Token;
    }

    public async Task<HttpClient> OgretmenIstemcisiAsync(string eposta, string sifre = TestVerisi.Sifre)
    {
        var istemci = CreateClient();
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAlAsync(eposta, sifre));
        return istemci;
    }

    public HttpClient CihazIstemcisi(string anahtar = CihazAnahtari)
    {
        var istemci = CreateClient();
        istemci.DefaultRequestHeaders.Add(CihazBasligi.Ad, anahtar);
        return istemci;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _canliTut?.Dispose();
    }
}
