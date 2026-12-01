using Microsoft.Extensions.DependencyInjection;

namespace Yoklama.Api.Tests.Altyapi;

/// <summary>Ortamı ve ek ayarları verilen test uygulaması. Ek ayarlar temel test ayarlarının üzerine yazılır.</summary>
public sealed class OrtamUygulamasi(
    string ortam,
    IReadOnlyDictionary<string, string?>? ekAyarlar = null,
    Action<IServiceCollection>? servisler = null) : TestUygulamasi
{
    protected override string Ortam => ortam;

    protected override IReadOnlyDictionary<string, string?> Ayarlar
    {
        get
        {
            var hepsi = new Dictionary<string, string?>(base.Ayarlar);
            foreach (var (k, v) in ekAyarlar ?? new Dictionary<string, string?>()) hepsi[k] = v;
            return hepsi;
        }
    }

    protected override void TestServisleri(IServiceCollection services) => servisler?.Invoke(services);
}
