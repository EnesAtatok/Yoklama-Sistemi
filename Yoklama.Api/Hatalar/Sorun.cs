using Microsoft.AspNetCore.Http.HttpResults;

namespace Yoklama.Api.Hatalar;

/// <summary>
/// Makinenin okuyacağı hata kodları (ProblemDetails'teki "kod" alanı).
/// Kamera çevrimdışı kuyruğu: 4xx + bu kodlar kalıcı hatadır (kayıt kuyruktan atılır), 5xx/ağ hatası tekrar denenir.
/// </summary>
public static class SorunKodlari
{
    public const string GecersizIstek = "GECERSIZ_ISTEK";
    public const string KimlikDogrulamaGerekli = "KIMLIK_DOGRULAMA_GEREKLI";
    public const string GirisHatali = "GIRIS_HATALI";
    public const string YetkiYok = "YETKI_YOK";
    public const string Bulunamadi = "BULUNAMADI";
    public const string DersBulunamadi = "DERS_BULUNAMADI";
    public const string DersKoduKullanimda = "DERS_KODU_KULLANIMDA";
    public const string OturumBulunamadi = "OTURUM_BULUNAMADI";
    public const string OgrenciBulunamadi = "OGRENCI_BULUNAMADI";
    public const string OgrenciNoKullanimda = "OGRENCI_NO_KULLANIMDA";
    public const string Cakisma = "CAKISMA";
    public const string AcikOturumVar = "ACIK_OTURUM_VAR";
    public const string OturumKapali = "OTURUM_KAPALI";
    public const string DerseKayitliDegil = "DERSE_KAYITLI_DEGIL";
    public const string RizaYok = "RIZA_YOK";
    public const string ZamanGecersiz = "ZAMAN_GECERSIZ";
    public const string KuralIhlali = "KURAL_IHLALI";
    public const string CokFazlaDeneme = "COK_FAZLA_DENEME";
    public const string SunucuHatasi = "SUNUCU_HATASI";
}

/// <summary>
/// Tek biçimli hata yanıtları: ProblemDetails + "kod" + "mesaj".
/// Panel (istemci.ts) hata metnini önce "mesaj" alanından okur.
/// </summary>
public static class Sorun
{
    public static ProblemHttpResult Olustur(int durum, string kod, string mesaj) =>
        TypedResults.Problem(
            detail: mesaj,
            statusCode: durum,
            title: Baslik(durum),
            // .NET 8'in hazır listesinde 429 yok; diğer hatalar gibi bir "type" adresi taşısın.
            type: durum == StatusCodes.Status429TooManyRequests ? "https://tools.ietf.org/html/rfc6585#section-4" : null,
            extensions: new Dictionary<string, object?> { ["kod"] = kod, ["mesaj"] = mesaj });

    public static ValidationProblem Dogrulama(IDictionary<string, string[]> hatalar)
    {
        var mesaj = string.Join(" ", hatalar.SelectMany(h => h.Value));
        return TypedResults.ValidationProblem(
            hatalar,
            detail: mesaj,
            title: Baslik(StatusCodes.Status400BadRequest),
            extensions: new Dictionary<string, object?> { ["kod"] = SorunKodlari.GecersizIstek, ["mesaj"] = mesaj });
    }

    public static ProblemHttpResult Bulunamadi(string mesaj, string kod = SorunKodlari.Bulunamadi) =>
        Olustur(StatusCodes.Status404NotFound, kod, mesaj);

    public static ProblemHttpResult Cakisma(string mesaj, string kod = SorunKodlari.Cakisma) =>
        Olustur(StatusCodes.Status409Conflict, kod, mesaj);

    public static ProblemHttpResult KuralIhlali(string mesaj, string kod = SorunKodlari.KuralIhlali) =>
        Olustur(StatusCodes.Status422UnprocessableEntity, kod, mesaj);

    /// <summary>Uç dışında (ara katman, yetki işleyicisi) doğrudan yanıta yazar.</summary>
    public static Task YazAsync(HttpContext ctx, int durum, string kod, string mesaj)
    {
        ctx.Response.StatusCode = durum;
        return Olustur(durum, kod, mesaj).ExecuteAsync(ctx);
    }

    public static string Baslik(int durum) => durum switch
    {
        400 => "İstek geçersiz",
        401 => "Kimlik doğrulaması gerekli",
        403 => "Yetkiniz yok",
        404 => "Bulunamadı",
        405 => "Yöntem desteklenmiyor",
        409 => "Çakışma",
        415 => "Desteklenmeyen içerik türü",
        422 => "İşlem kurallara aykırı",
        429 => "Çok fazla istek",
        >= 500 => "Sunucu hatası",
        _ => "İstek işlenemedi"
    };

    public static string VarsayilanKod(int durum) => durum switch
    {
        400 or 415 => SorunKodlari.GecersizIstek,
        401 => SorunKodlari.KimlikDogrulamaGerekli,
        403 => SorunKodlari.YetkiYok,
        404 => SorunKodlari.Bulunamadi,
        409 => SorunKodlari.Cakisma,
        422 => SorunKodlari.KuralIhlali,
        429 => SorunKodlari.CokFazlaDeneme,
        >= 500 => SorunKodlari.SunucuHatasi,
        _ => SorunKodlari.GecersizIstek
    };

    public static string VarsayilanMesaj(int durum) => durum switch
    {
        404 => "İstenen adres ya da kayıt bulunamadı.",
        405 => "Bu adres bu HTTP yöntemini desteklemiyor.",
        415 => "İstek gövdesi application/json olmalı.",
        >= 500 => "Beklenmeyen bir sunucu hatası oluştu.",
        _ => Baslik(durum) + "."
    };
}
