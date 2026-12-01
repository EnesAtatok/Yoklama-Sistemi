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

builder.Services.AddSignalR().AddJsonProtocol(o => OrtakJson.Uygula(o.PayloadSerializerOptions));
builder.Services.AddSingleton<YoklamaBildirici>();
builder.Services.AddScoped<YoklamaServisi>();

var app = builder.Build();

// openapi-uret.sh: Swagger CLI uygulamayı yalnızca şema üretmek için yükler; anahtar denetimi ve
// veritabanı hazırlığı atlanır (sunucu açılmaz, istek karşılanmaz). Giriş derlemesi CLI değilse her zaman çalışır.
var belgeUretimi = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name == "dotnet-swagger";
if (!belgeUretimi)
{
    // Gizli anahtarlar eksik ya da geliştirme değerindeyse (Development dışında) burada durur.
    AyarDogrulayici.Dogrula(app.Configuration, app.Environment);
    await app.HazirlaAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseSwagger();
app.UseSwaggerUI(o =>
{
    o.DocumentTitle = "Yoklama API";
    o.EnablePersistAuthorization();
});

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseCors(GuvenlikKurulumu.CorsPolitikasi);
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthUclari();
app.MapDersUclari();
app.MapOturumUclari();
app.MapYoklamaUclari();
app.MapHub<YoklamaHub>(YoklamaHub.Yol).RequireAuthorization(Politikalar.Ogretmen);
app.MapSpaYedegi();

app.Run();

/// <summary>WebApplicationFactory için.</summary>
public partial class Program;
