using Yoklama.Api.Guvenlik;
using Yoklama.Api.Hatalar;
using Yoklama.Api.Hub;
using Yoklama.Api.Servisler;
using Yoklama.Api.Swagger;
using Yoklama.Api.Uclar;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o => OrtakJson.Uygula(o.SerializerOptions));
// Swashbuckle şema üretirken MVC'nin JSON ayarlarına bakar; ikisi aynı olsun.
builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(o => OrtakJson.Uygula(o.JsonSerializerOptions));

builder.Services.AddYoklamaVeritabani();
builder.Services.AddYoklamaGuvenlik(builder.Configuration);
builder.Services.AddYoklamaHatalari();
builder.Services.AddYoklamaSwagger();
builder.Services.AddYoklamaHizSiniri(builder.Configuration);

builder.Services.AddSignalR().AddJsonProtocol(o => OrtakJson.Uygula(o.PayloadSerializerOptions));
builder.Services.AddSingleton<YoklamaBildirici>();
builder.Services.AddScoped<YoklamaServisi>();
builder.Services.AddScoped<OgrenciServisi>();
builder.Services.AddScoped<RaporServisi>();
builder.Services.AddSingleton<ExcelServisi>();

var app = builder.Build();

// openapi-uret.sh: Swagger CLI uygulamayı yalnızca şema üretmek için yükler; anahtar denetimi ve
// veritabanı hazırlığı atlanır. Karar yalnızca giriş derlemesine bakar (ayar/ortam değişkeni ile tetiklenemez).
if (!AyarDogrulayici.BelgeUretimiMi(System.Reflection.Assembly.GetEntryAssembly()))
{
    // Gizli anahtarlar eksik ya da geliştirme değerindeyse (Development dışında) burada durur.
    AyarDogrulayici.Dogrula(app.Configuration, app.Environment);
    await app.HazirlaAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

// Swagger arayüzü ve /swagger/v1/swagger.json: Development'ta açık, diğer ortamlarda Swagger:Acik=true ile açılır.
// (openapi-uret.sh bu ara katmanı değil şema üreticisini doğrudan kullanır; ayardan etkilenmez.)
if (app.Configuration.GetValue<bool?>("Swagger:Acik") ?? app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(o =>
    {
        o.DocumentTitle = "Yoklama API";
        o.EnablePersistAuthorization();
    });
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseCors(GuvenlikKurulumu.CorsPolitikasi);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthUclari();
app.MapDersUclari();
app.MapOturumUclari();
app.MapYoklamaUclari();
app.MapOgrenciUclari();
app.MapRaporUclari();
app.MapMudurUclari();
app.MapHub<YoklamaHub>(YoklamaHub.Yol).RequireAuthorization(Politikalar.Ogretmen);
app.MapSpaYedegi();

app.Run();

/// <summary>WebApplicationFactory için.</summary>
public partial class Program;
