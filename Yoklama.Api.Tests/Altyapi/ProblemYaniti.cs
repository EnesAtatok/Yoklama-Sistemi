using System.Net.Http.Json;
using System.Text.Json;

namespace Yoklama.Api.Tests.Altyapi;

/// <summary>Hata gövdesinin testte ihtiyaç duyulan alanları.</summary>
public sealed record ProblemYaniti(int Status, string? Title, string? Detail, string? Kod, string? Mesaj)
{
    public static async Task<ProblemYaniti> OkuAsync(HttpResponseMessage yanit)
    {
        Assert.Equal("application/problem+json", yanit.Content.Headers.ContentType?.MediaType);
        var p = await yanit.Content.ReadFromJsonAsync<ProblemYaniti>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(p);
        Assert.False(string.IsNullOrWhiteSpace(p!.Kod), "ProblemDetails 'kod' alanı boş.");
        Assert.False(string.IsNullOrWhiteSpace(p.Mesaj), "ProblemDetails 'mesaj' alanı boş.");
        return p;
    }
}
