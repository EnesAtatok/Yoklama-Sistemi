using Yoklama.Api.Hatalar;

namespace Yoklama.Api.Servisler;

/// <summary>Kural ihlali: uçta ProblemDetails'e çevrilir.</summary>
public sealed record Hata(int Durum, string Kod, string Mesaj)
{
    public IResult Yanit() => Sorun.Olustur(Durum, Kod, Mesaj);

    public static Hata Bulunamadi(string kod, string mesaj) => new(StatusCodes.Status404NotFound, kod, mesaj);
    public static Hata Cakisma(string kod, string mesaj) => new(StatusCodes.Status409Conflict, kod, mesaj);
    public static Hata Kural(string kod, string mesaj) => new(StatusCodes.Status422UnprocessableEntity, kod, mesaj);
    public static Hata Gecersiz(string mesaj) => new(StatusCodes.Status400BadRequest, SorunKodlari.GecersizIstek, mesaj);
}

/// <summary>Servis sonucu: değer ya da hata. <see cref="Yeni"/> kaydın bu istekte oluşturulduğunu söyler (201/200 ayrımı).</summary>
public sealed record Sonuc<T>(T? Deger, Hata? Hata, bool Yeni = false)
{
    public static implicit operator Sonuc<T>(Hata hata) => new(default, hata);
    public static Sonuc<T> Tamam(T deger, bool yeni = false) => new(deger, null, yeni);
}
