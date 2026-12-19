using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using Yoklama.Api.Guvenlik;
using Yoklama.Ortak;

namespace Yoklama.Api.Swagger;

internal static class SwaggerKurulumu
{
    public const string BearerSemasi = "Bearer";
    public const string CihazSemasi = "CihazAnahtari";

    public static IServiceCollection AddYoklamaSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Yoklama API",
                Version = "v1",
                Description = "Yüz tanımalı yoklama sistemi sunucusu (K2). Panel uçları JWT, kamera uçları "
                              + CihazBasligi.Ad + " başlığı ister. Zamanlar UTC, ISO 8601. Hatalar ProblemDetails + kod + mesaj."
            });

            o.AddSecurityDefinition(BearerSemasi, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "POST /api/auth/giris yanıtındaki token. Yalnızca token'ı yapıştırın, 'Bearer ' yazmayın."
            });
            o.AddSecurityDefinition(CihazSemasi, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = CihazBasligi.Ad,
                Description = "Kamera cihaz anahtarı."
            });

            o.SupportNonNullableReferenceTypes();
            // Referanslı alanlar (enum, DTO) "allOf + nullable" yazılır; yoksa "kaynak: YoklamaKaynagi?" gibi
            // null olabilen alanların nullable bilgisi kaybolur.
            o.UseAllOfToExtendReferenceSchemas();
            o.SchemaFilter<EnumSemaFiltresi>();
            o.SchemaFilter<ZorunluAlanFiltresi>();
            o.OperationFilter<YetkiOperasyonFiltresi>();
            o.DocumentFilter<HubOlaylariFiltresi>();

            foreach (var assembly in new[] { typeof(Program).Assembly, typeof(OgrenciDto).Assembly })
            {
                var xml = Path.Combine(AppContext.BaseDirectory, assembly.GetName().Name + ".xml");
                if (File.Exists(xml)) o.IncludeXmlComments(xml, includeControllerXmlComments: true);
            }
        });
        return services;
    }
}

/// <summary>Enumlar JSON'daki gibi küçük harfli metin olarak görünsün: "acik" | "kapali".</summary>
internal sealed class EnumSemaFiltresi : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (!context.Type.IsEnum) return;
        if (schema.AllOf is { Count: > 0 }) return; // alanın kendisi: enumun şemasına referans verir, kopyalanmaz
        schema.Type = "string";
        schema.Format = null;
        schema.Enum = Enum.GetNames(context.Type)
            .Select(ad => (IOpenApiAny)new OpenApiString(JsonNamingPolicy.CamelCase.ConvertName(ad)))
            .ToList();
    }
}

/// <summary>
/// Yanıt tipleri: sunucu alanları hiç atlamaz (değer yoksa null yazar), bu yüzden her alan "required" işaretlenir;
/// null olabilmesi "nullable" ile ayrıca belirtilir. Böylece openapi-typescript "id: number" ve
/// "rizaTarihi: string | null" üretir ("id?: number" ya da "rizaTarihi?: string | null" değil).
/// İstek tipleri (adı "Istegi" ile biten): yalnızca null olamayan alanlar zorunludur, null olabilenler gönderilmeyebilir.
/// </summary>
internal sealed class ZorunluAlanFiltresi : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema.Properties is not { Count: > 0 }) return;
        if (context.Type.Namespace?.StartsWith("Microsoft.", StringComparison.Ordinal) == true) return; // ProblemDetails vb.

        var istek = context.Type.Name.EndsWith("Istegi", StringComparison.Ordinal);
        foreach (var (ad, alan) in schema.Properties)
        {
            if (!istek || !alan.Nullable) schema.Required.Add(ad);
        }
    }
}

/// <summary>SignalR olay yükü HTTP ucunda geçmediği için şemaya elle eklenir; K3 tipi buradan üretebilsin.</summary>
internal sealed class HubOlaylariFiltresi : IDocumentFilter
{
    public void Apply(OpenApiDocument doc, DocumentFilterContext context)
    {
        context.SchemaGenerator.GenerateSchema(typeof(Dto.YoklamaAlindiOlayi), context.SchemaRepository);
        context.SchemaGenerator.GenerateSchema(typeof(Dto.OturumListesiDegistiOlayi), context.SchemaRepository);
        context.SchemaGenerator.GenerateSchema(typeof(Dto.OturumBittiOlayi), context.SchemaRepository);

        var neden = context.SchemaRepository.Schemas[nameof(Dto.OturumListesiDegistiOlayi)].Properties["neden"];
        neden.Enum = Dto.ListeDegisimNedeni.Tumu.Select(n => (IOpenApiAny)new OpenApiString(n)).ToList();
    }
}

/// <summary>Uçların yetki politikasına göre Swagger'da kilit (Bearer / cihaz anahtarı) gösterir.</summary>
internal sealed class YetkiOperasyonFiltresi : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var meta = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        if (meta.OfType<IAllowAnonymous>().Any()) return;

        var politikalar = meta.OfType<IAuthorizeData>().Select(a => a.Policy).OfType<string>().ToHashSet();
        if (politikalar.Count == 0) return;

        var semalar = new List<string>();
        if (politikalar.Contains(Politikalar.Ogretmen) || politikalar.Contains(Politikalar.OgretmenVeyaCihaz) ||
            politikalar.Contains(Politikalar.Mudur))
            semalar.Add(SwaggerKurulumu.BearerSemasi);
        if (politikalar.Contains(Politikalar.Cihaz) || politikalar.Contains(Politikalar.OgretmenVeyaCihaz))
            semalar.Add(SwaggerKurulumu.CihazSemasi);

        // Ayrı gereksinim nesneleri = "biri yeterli" (VEYA).
        foreach (var sema in semalar)
        {
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = sema } }] = []
            });
        }

        var kim = string.Join(" veya ", semalar.Select(s => s == SwaggerKurulumu.BearerSemasi ? "öğretmen (JWT)" : "kamera (cihaz anahtarı)"));
        operation.Description = string.IsNullOrEmpty(operation.Description)
            ? $"Yetki: {kim}."
            : $"{operation.Description}\n\nYetki: {kim}.";
    }
}
