using System.Text.Json;
using System.Text.Json.Serialization;

namespace Yoklama.Ortak;

/// <summary>
/// API ile aynı JSON ayarları: alan adları camelCase, enumlar küçük harfli metin ("acik", "kamera").
/// Kamera tarafı HttpClient ile istek atarken <see cref="Secenekler"/> kullanmalı.
/// </summary>
public static class OrtakJson
{
    /// <summary>Hazır, paylaşılan seçenekler (değiştirmeyin).</summary>
    public static JsonSerializerOptions Secenekler { get; } = Olustur();

    /// <summary>Verilen seçeneklere ortak ayarları uygular (API bunu kendi seçeneklerine uygular).</summary>
    public static void Uygula(JsonSerializerOptions secenekler)
    {
        secenekler.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        secenekler.PropertyNameCaseInsensitive = true;
        secenekler.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    }

    private static JsonSerializerOptions Olustur()
    {
        var secenekler = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Uygula(secenekler);
        secenekler.MakeReadOnly(populateMissingResolver: true); // çözücü yoksa salt okunur yapılamaz
        return secenekler;
    }
}
