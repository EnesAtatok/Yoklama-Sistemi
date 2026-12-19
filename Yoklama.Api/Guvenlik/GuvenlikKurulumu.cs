using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Yoklama.Api.Guvenlik;

/// <summary>Uçlarda kullanılan yetki politikaları.</summary>
public static class Politikalar
{
    /// <summary>Panel: JWT ile giriş yapmış öğretmen.</summary>
    public const string Ogretmen = "Ogretmen";
    /// <summary>Kamera: geçerli X-Cihaz-Anahtari başlığı.</summary>
    public const string Cihaz = "Cihaz";
    /// <summary>İkisinden biri yeterli.</summary>
    public const string OgretmenVeyaCihaz = "OgretmenVeyaCihaz";
    /// <summary>Müdür paneli: JWT ile giriş yapmış, rolü "mudur" olan kullanıcı.</summary>
    public const string Mudur = "Mudur";
}

internal static class GuvenlikKurulumu
{
    public const string CorsPolitikasi = "Panel";

    public static IServiceCollection AddYoklamaGuvenlik(this IServiceCollection services, IConfiguration ayarlar)
    {
        services.Configure<JwtAyarlari>(ayarlar.GetSection(JwtAyarlari.Bolum));
        services.Configure<CihazAyarlari>(ayarlar.GetSection(CihazAyarlari.Bolum));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<JwtServisi>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer()
            .AddScheme<AuthenticationSchemeOptions, CihazAnahtariIsleyici>(CihazAnahtariIsleyici.Sema, null);

        // Ayarlar geç okunur: testlerin ve ortam değişkenlerinin verdiği değerler de görülür.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtAyarlari>>((o, jwt) =>
            {
                var a = jwt.Value;
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = a.Yayinci,
                    ValidateAudience = true,
                    ValidAudience = a.Hedef,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = string.IsNullOrEmpty(a.Anahtar) ? null : a.ImzaAnahtari(),
                    NameClaimType = Talepler.AdSoyad
                };
                o.Events = new JwtBearerEvents
                {
                    // SignalR: WebSocket/SSE bağlantısında token başlıkta değil access_token sorgu parametresinde gelir.
                    OnMessageReceived = ctx =>
                    {
                        var token = ctx.Request.Query["access_token"].ToString();
                        if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments("/hub"))
                            ctx.Token = token;
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Politikalar.Ogretmen, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .RequireClaim(Talepler.OgretmenId))
            .AddPolicy(Politikalar.Cihaz, p => p
                .AddAuthenticationSchemes(CihazAnahtariIsleyici.Sema)
                .RequireAuthenticatedUser()
                .RequireClaim(Talepler.Rol, Talepler.CihazRolu))
            .AddPolicy(Politikalar.OgretmenVeyaCihaz, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme, CihazAnahtariIsleyici.Sema)
                .RequireAuthenticatedUser()
                .RequireAssertion(c => c.User.OgretmenIdGetir() is not null || c.User.CihazMi()))
            .AddPolicy(Politikalar.Mudur, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .RequireClaim(Talepler.OgretmenId)
                .RequireClaim(Talepler.Rol, Veri.Roller.Mudur));

        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemYetkiSonucuIsleyici>();

        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IConfiguration>((o, c) =>
        {
            var kaynaklar = c.GetSection("Cors:IzinliKaynaklar").Get<string[]>() ?? [];
            o.AddPolicy(CorsPolitikasi, p => p
                .WithOrigins(kaynaklar)
                .AllowAnyHeader()
                .AllowAnyMethod()
                // Excel indirmesinde dosya adı bu başlıkta; açılmazsa tarayıcı başka adresteki panele göstermez.
                .WithExposedHeaders("Content-Disposition")
                .AllowCredentials()); // SignalR istemcisi varsayılan olarak credentials ile bağlanır
        });

        return services;
    }
}
