using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Yoklama.Ortak;

namespace Yoklama.Ogretmen
{
    // API'nin öğretmen uçlarındaki modeller (Yoklama.Api/Dto). Alan adları API ile aynı olmalı.

    public class OgretmenBilgisi
    {
        public int Id { get; set; }
        public string AdSoyad { get; set; }
        public string Eposta { get; set; }
    }

    public class GirisYaniti
    {
        public string Token { get; set; }
        public DateTime SonGecerlilik { get; set; }
        public OgretmenBilgisi Ogretmen { get; set; }
        /// <summary>"ogretmen" ya da "mudur".</summary>
        public string Rol { get; set; }
    }

    /// <summary>Müdür panelindeki ders (GET /api/mudur/dersler).</summary>
    public class MudurDersi
    {
        public int Id { get; set; }
        public string Kod { get; set; }
        public string Ad { get; set; }
        public int OgretmenId { get; set; }
        public string OgretmenAdSoyad { get; set; }
        public int OgrenciSayisi { get; set; }
        public bool AcikOturumVar { get; set; }
    }

    public class DersBilgisi
    {
        public int Id { get; set; }
        public string Kod { get; set; }
        public string Ad { get; set; }
    }

    public class OgrenciSatiri
    {
        public int OgrenciId { get; set; }
        public string OgrenciNo { get; set; }
        public string AdSoyad { get; set; }
        public DateTime? RizaTarihi { get; set; }
        public bool Geldi { get; set; }
        public DateTime? Zaman { get; set; }
        public YoklamaKaynagi? Kaynak { get; set; }
        public double? Mesafe { get; set; }
    }

    public class OturumYoklamasi
    {
        public OturumDto Oturum { get; set; }
        public DersBilgisi Ders { get; set; }
        public List<OgrenciSatiri> Ogrenciler { get; set; } = new List<OgrenciSatiri>();
        public int ToplamOgrenci { get; set; }
        public int GelenSayisi { get; set; }
        public int ElleSayisi { get; set; }
        public int KameraSayisi { get; set; }
        public double KatilimYuzdesi { get; set; }
    }

    /// <summary>Token süresi doldu ya da geçersiz (401): yeniden giriş gerekir.</summary>
    public class OturumSuresiDolduException : Exception
    {
        public OturumSuresiDolduException() : base("Oturumunuzun süresi doldu. Lütfen yeniden giriş yapın.") { }
    }

    /// <summary>Sunucunun öğretmen uçları (JWT ile). Hatalar anlaşılır mesajlı InvalidOperationException olur.</summary>
    public sealed class OgretmenIstemcisi : IDisposable
    {
        public const string AyarDosyasi = "ogretmen.json";

        private readonly HttpClient _http;

        public OgretmenIstemcisi(string adres)
        {
            Adres = adres.TrimEnd('/') + "/";
            _http = new HttpClient { BaseAddress = new Uri(Adres), Timeout = TimeSpan.FromSeconds(10) };
        }

        public string Adres { get; }
        public OgretmenBilgisi Ogretmen { get; private set; }

        /// <summary>Giriş yapan müdürse true: Derslerim yerine müdür paneli açılır.</summary>
        public bool MudurMu { get; private set; }

        /// <summary>
        /// ogretmen.json'daki "adres"i okur (isteğe bağlı dosya). Dosya ya da alan yoksa, bozuksa
        /// <see cref="VarsayilanSunucu.Adres"/> (Windows'ta 5000, macOS'ta 5080 portu).
        /// </summary>
        public static string AdresiOku(string klasor)
        {
            try
            {
                string yol = Path.Combine(klasor, AyarDosyasi);
                if (File.Exists(yol))
                {
                    using (var belge = JsonDocument.Parse(File.ReadAllText(yol)))
                        if (belge.RootElement.TryGetProperty("adres", out var a) && !string.IsNullOrWhiteSpace(a.GetString()))
                            return a.GetString();
                }
            }
            catch (Exception ex) when (ex is IOException || ex is JsonException) { }
            return VarsayilanSunucu.Adres;
        }

        public async Task GirisYapAsync(string eposta, string sifre)
        {
            var y = await GonderAsync(() => _http.PostAsJsonAsync("api/auth/giris", new { eposta, sifre }, OrtakJson.Secenekler),
                "Giriş yapılamadı", girisMi: true);
            using (y)
            {
                var giris = await y.Content.ReadFromJsonAsync<GirisYaniti>(OrtakJson.Secenekler);
                _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", giris.Token);
                Ogretmen = giris.Ogretmen;
                MudurMu = giris.Rol == "mudur";
            }
        }

        public void CikisYap()
        {
            _http.DefaultRequestHeaders.Authorization = null;
            Ogretmen = null;
            MudurMu = false;
        }

        // --- Müdür uçları ---

        /// <summary>Bütün öğretmenler (müdür hariç), ada göre sıralı.</summary>
        public Task<List<OgretmenBilgisi>> MudurOgretmenleriGetirAsync() =>
            GetirAsync<List<OgretmenBilgisi>>("api/mudur/ogretmenler", "Öğretmenler alınamadı");

        /// <summary>Bütün dersler ve öğretmenleri, koda göre sıralı.</summary>
        public Task<List<MudurDersi>> MudurDersleriGetirAsync() =>
            GetirAsync<List<MudurDersi>>("api/mudur/dersler", "Dersler alınamadı");

        /// <summary>Dersi öğretmene atar; ders önceki öğretmenden alınır.</summary>
        public async Task<MudurDersi> DersAtaAsync(int dersId, int ogretmenId)
        {
            using (var y = await GonderAsync(() => _http.PutAsJsonAsync("api/mudur/dersler/" + dersId + "/ogretmen",
                new { ogretmenId }, OrtakJson.Secenekler), "Ders atanamadı"))
                return await y.Content.ReadFromJsonAsync<MudurDersi>(OrtakJson.Secenekler);
        }

        public async Task<MudurDersi> DersOlusturAsync(string kod, string ad, int ogretmenId)
        {
            using (var y = await GonderAsync(() => _http.PostAsJsonAsync("api/mudur/dersler",
                new { kod, ad, ogretmenId }, OrtakJson.Secenekler), "Ders oluşturulamadı"))
                return await y.Content.ReadFromJsonAsync<MudurDersi>(OrtakJson.Secenekler);
        }

        public Task<List<DersBilgisi>> DersleriGetirAsync() =>
            GetirAsync<List<DersBilgisi>>("api/dersler", "Dersler alınamadı");

        public Task<List<OgrenciDto>> DersOgrencileriniGetirAsync(int dersId) =>
            GetirAsync<List<OgrenciDto>>("api/dersler/" + dersId + "/ogrenciler", "Ders öğrencileri alınamadı");

        /// <summary>Öğretmenin oturumları, en yeni başta.</summary>
        public Task<List<OturumDto>> OturumlariGetirAsync() =>
            GetirAsync<List<OturumDto>>("api/oturumlar", "Oturumlar alınamadı");

        public Task<OturumYoklamasi> YoklamaGetirAsync(int oturumId) =>
            GetirAsync<OturumYoklamasi>("api/oturumlar/" + oturumId + "/yoklama", "Yoklama listesi alınamadı");

        public async Task<OturumDto> OturumBaslatAsync(int dersId)
        {
            using (var y = await GonderAsync(() => _http.PostAsJsonAsync("api/oturumlar", new { dersId }, OrtakJson.Secenekler),
                "Oturum başlatılamadı"))
                return await y.Content.ReadFromJsonAsync<OturumDto>(OrtakJson.Secenekler);
        }

        public async Task OturumBitirAsync(int oturumId)
        {
            using (await GonderAsync(() => _http.PostAsync("api/oturumlar/" + oturumId + "/bitir", null), "Oturum bitirilemedi")) { }
        }

        public async Task ElleDuzeltAsync(int oturumId, int ogrenciId, bool geldi)
        {
            using (await GonderAsync(() => _http.PutAsJsonAsync("api/oturumlar/" + oturumId + "/yoklama/" + ogrenciId,
                new { geldi }, OrtakJson.Secenekler), "Düzeltme kaydedilemedi")) { }
        }

        /// <summary>Ders raporu (.xlsx) baytları ve sunucunun önerdiği dosya adı.</summary>
        public async Task<(byte[] icerik, string dosyaAdi)> RaporExcelGetirAsync(int dersId)
        {
            using (var y = await GonderAsync(() => _http.GetAsync("api/raporlar/ders/" + dersId + "/excel"), "Rapor alınamadı"))
            {
                string ad = y.Content.Headers.ContentDisposition?.FileNameStar ?? y.Content.Headers.ContentDisposition?.FileName;
                return (await y.Content.ReadAsByteArrayAsync(), string.IsNullOrWhiteSpace(ad) ? "rapor.xlsx" : ad.Trim('"'));
            }
        }

        private async Task<T> GetirAsync<T>(string yol, string hataBasligi) where T : class, new()
        {
            using (var y = await GonderAsync(() => _http.GetAsync(yol), hataBasligi))
                return await y.Content.ReadFromJsonAsync<T>(OrtakJson.Secenekler) ?? new T();
        }

        /// <summary>İsteği gönderir; başarılı yanıtı döndürür, değilse anlaşılır mesajla hata atar.</summary>
        private async Task<HttpResponseMessage> GonderAsync(Func<Task<HttpResponseMessage>> istek, string hataBasligi, bool girisMi = false)
        {
            HttpResponseMessage y;
            try
            {
                y = await istek();
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                throw new InvalidOperationException("Sunucuya bağlanılamadı (" + Adres + "). Sunucunun çalıştığından emin olun.", ex);
            }

            if (y.IsSuccessStatusCode) return y;
            using (y)
            {
                if (y.StatusCode == HttpStatusCode.Unauthorized && !girisMi) throw new OturumSuresiDolduException();
                if ((int)y.StatusCode == 429)
                    throw new InvalidOperationException("Çok fazla deneme yapıldı. Bir dakika sonra tekrar deneyin.");
                throw new InvalidOperationException(hataBasligi + ": " + await MesajOkuAsync(y));
            }
        }

        /// <summary>RFC 7807 problem yanıtından okunur mesaj çıkarır.</summary>
        private static async Task<string> MesajOkuAsync(HttpResponseMessage y)
        {
            try
            {
                string govde = await y.Content.ReadAsStringAsync();
                using (var belge = JsonDocument.Parse(govde))
                {
                    var kok = belge.RootElement;
                    if (kok.TryGetProperty("errors", out var hatalar) && hatalar.ValueKind == JsonValueKind.Object)
                        foreach (var alan in hatalar.EnumerateObject())
                            foreach (var m in alan.Value.EnumerateArray())
                                return m.GetString();
                    if (kok.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String) return d.GetString();
                    if (kok.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String) return t.GetString();
                }
            }
            catch (Exception) { }
            return "HTTP " + (int)y.StatusCode;
        }

        public void Dispose() => _http.Dispose();
    }

    internal static class Zaman
    {
        /// <summary>Sunucu saatleri UTC'dir (bazen Kind belirtilmeden gelir); yerel saate çevirir.</summary>
        public static DateTime Yerel(DateTime d) =>
            d.Kind == DateTimeKind.Local ? d : DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime();
    }
}
