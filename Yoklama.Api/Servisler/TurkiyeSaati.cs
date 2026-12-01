namespace Yoklama.Api.Servisler;

/// <summary>
/// UTC → Europe/Istanbul dönüşümü. Yalnızca insanların okuduğu çıktılarda (Excel) kullanılır;
/// API yanıtları UTC kalır. Türkiye 2016'dan beri yaz saati uygulamıyor (sürekli UTC+3).
/// </summary>
public static class TurkiyeSaati
{
    public static readonly TimeZoneInfo Bolge = Bul();

    public static DateTime Cevir(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Bolge);

    private static TimeZoneInfo Bul()
    {
        // IANA adı (Linux/macOS ve ICU'lu Windows), sonra eski Windows adı, en son sabit +03:00.
        foreach (var id in new[] { "Europe/Istanbul", "Turkey Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var bolge)) return bolge;
        }
        return TimeZoneInfo.CreateCustomTimeZone("Europe/Istanbul", TimeSpan.FromHours(3), "Türkiye", "Türkiye");
    }
}
