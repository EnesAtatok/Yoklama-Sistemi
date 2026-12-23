using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Yoklama.Ortak;
using SunucuOgrenciKaydi = Yoklama.Ortak.OgrenciKayitIstegi;

namespace WindowsFormsApp56
{
    /// <summary>Gönderimin sonucu; ne yapılacağı docs/api-sozlesmesi.md "çevrimdışı kuyruk" kuralına göre.</summary>
    public enum GonderimDurumu
    {
        /// <summary>201 / 204: yeni kayıt ya da silindi.</summary>
        Kaydedildi,
        /// <summary>200: kayıt zaten vardı. Silmede 404: zaten silinmiş.</summary>
        ZatenVardi,
        /// <summary>401 dışındaki 4xx: tekrar denenmez (rıza yok, derse kayıtlı değil...).</summary>
        Reddedildi,
        /// <summary>401: cihaz anahtarı yanlış. İş kuyrukta kalır.</summary>
        AnahtarHatali,
        /// <summary>5xx, zaman aşımı, ağ hatası. İş kuyrukta kalır.</summary>
        Gecici
    }

    public class GonderimYaniti
    {
        public GonderimDurumu Durum { get; set; }
        public string Kod { get; set; }
        public string Mesaj { get; set; }
        /// <summary>Yoklama gönderiminde sunucunun döndürdüğü kayıt (okunabildiyse).</summary>
        public YoklamaKaydiDto Kayit { get; set; }
        /// <summary>Öğrenci kaydında sunucunun döndürdüğü öğrenci (okunabildiyse).</summary>
        public OgrenciDto Ogrenci { get; set; }
    }

    /// <summary>Sunucudaki ders (GET /api/dersler yanıtının kameranın kullandığı alanları).</summary>
    public class DersOzeti
    {
        public int Id { get; set; }
        public string Kod { get; set; }
        public string Ad { get; set; }
        public override string ToString() => Kod + " - " + Ad;
    }

    /// <summary>Kameranın sunucu uçları (cihaz anahtarıyla).</summary>
    public class YoklamaIstemcisi : IDisposable
    {
        /// <summary>409: numara sunucuda başka bir ad soyadla kayıtlı.</summary>
        public const string NumaraKullanimda = "OGRENCI_NO_KULLANIMDA";

        private readonly HttpClient _http;

        public YoklamaIstemcisi(SunucuAyarlari ayar)
        {
            _http = new HttpClient
            {
                BaseAddress = new Uri(ayar.Adres.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(5)
            };
            _http.DefaultRequestHeaders.Add(CihazBasligi.Ad, ayar.CihazAnahtari);
        }

        public string Adres => _http.BaseAddress.ToString();

        /// <summary>GET /api/oturumlar/aktif. Hata durumunda anlaşılır mesajla InvalidOperationException atar.</summary>
        public async Task<List<AktifOturumDto>> AktifOturumlariGetirAsync()
        {
            HttpResponseMessage yanit;
            try
            {
                yanit = await _http.GetAsync("api/oturumlar/aktif");
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                throw new InvalidOperationException("Sunucuya bağlanılamadı (" + Adres + ").", ex);
            }

            using (yanit)
            {
                if (yanit.StatusCode == HttpStatusCode.Unauthorized)
                    throw new InvalidOperationException("Cihaz anahtarı sunucuda tanımlı değil (" + SunucuAyarlari.DosyaAdi + ").");
                if (!yanit.IsSuccessStatusCode)
                {
                    var (_, mesaj) = await HataOkuAsync(yanit);
                    throw new InvalidOperationException("Oturumlar alınamadı: " + mesaj);
                }
                return await yanit.Content.ReadFromJsonAsync<List<AktifOturumDto>>(OrtakJson.Secenekler)
                       ?? new List<AktifOturumDto>();
            }
        }

        /// <summary>GET /api/dersler: kamera bütün dersleri görür. Hata durumunda InvalidOperationException.</summary>
        public Task<List<DersOzeti>> DersleriGetirAsync() =>
            GetirAsync<List<DersOzeti>>("api/dersler", "Dersler alınamadı");

        /// <summary>GET /api/dersler/{id}/ogrenciler. Hata durumunda InvalidOperationException.</summary>
        public Task<List<OgrenciDto>> DersOgrencileriniGetirAsync(int dersId) =>
            GetirAsync<List<OgrenciDto>>("api/dersler/" + dersId + "/ogrenciler", "Ders öğrencileri alınamadı");

        /// <summary>GET /api/oturumlar/{id}/gelenler: öğretmenin düzeltmeleriyle birlikte güncel durum. Hata durumunda InvalidOperationException.</summary>
        public Task<KameraOturumDurumuDto> OturumDurumunuGetirAsync(int oturumId) =>
            GetirAsync<KameraOturumDurumuDto>("api/oturumlar/" + oturumId + "/gelenler", "Oturum durumu alınamadı");

        /// <summary>POST /api/dersler/{id}/ogrenciler. Zaten kayıtlıysa 200 (ZatenVardi).</summary>
        public async Task<GonderimYaniti> DerseEkleAsync(int dersId, string ogrenciNo)
        {
            var (y, govde) = await GonderAsync(() =>
                _http.PostAsJsonAsync("api/dersler/" + dersId + "/ogrenciler", new { ogrenciNo }, OrtakJson.Secenekler));
            if (govde != null) y.Ogrenci = Oku<OgrenciDto>(govde);
            return y;
        }

        private async Task<T> GetirAsync<T>(string yol, string hataBasligi) where T : class
        {
            HttpResponseMessage yanit;
            try
            {
                yanit = await _http.GetAsync(yol);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                throw new InvalidOperationException("Sunucuya bağlanılamadı (" + Adres + ").", ex);
            }
            using (yanit)
            {
                if (yanit.StatusCode == HttpStatusCode.Unauthorized)
                    throw new InvalidOperationException("Cihaz anahtarı sunucuda tanımlı değil (" + SunucuAyarlari.DosyaAdi + ").");
                if (!yanit.IsSuccessStatusCode)
                {
                    var (_, mesaj) = await HataOkuAsync(yanit);
                    throw new InvalidOperationException(hataBasligi + ": " + mesaj);
                }
                return await yanit.Content.ReadFromJsonAsync<T>(OrtakJson.Secenekler)
                       ?? throw new InvalidOperationException(hataBasligi + ": sunucu boş yanıt döndü.");
            }
        }

        /// <summary>POST /api/yoklama. Hata atmaz; sonucu döndürür.</summary>
        public async Task<GonderimYaniti> YoklamaGonderAsync(YoklamaGonderIstegi istek)
        {
            var (y, govde) = await GonderAsync(() => _http.PostAsJsonAsync("api/yoklama", istek, OrtakJson.Secenekler));
            if (govde != null) y.Kayit = Oku<YoklamaKaydiDto>(govde);
            return y;
        }

        /// <summary>POST /api/ogrenciler. Aynı numara + aynı ad tekrar gelirse 200 (ZatenVardi).</summary>
        public async Task<GonderimYaniti> OgrenciKaydetAsync(SunucuOgrenciKaydi istek)
        {
            var (y, govde) = await GonderAsync(() => _http.PostAsJsonAsync("api/ogrenciler", istek, OrtakJson.Secenekler));
            if (govde != null) y.Ogrenci = Oku<OgrenciDto>(govde);
            return y;
        }

        /// <summary>
        /// GET /api/ogrenciler/{no}. Hata atmaz. Öğrenci varsa Ogrenci dolu gelir; yoksa ZatenVardi ("zaten silinmiş")
        /// ve Ogrenci null; yanıt okunamazsa Gecici.
        /// </summary>
        public async Task<GonderimYaniti> OgrenciGetirAsync(string ogrenciNo)
        {
            var (y, govde) = await GonderAsync(() => _http.GetAsync("api/ogrenciler/" + Uri.EscapeDataString(ogrenciNo)));
            if (y.Durum == GonderimDurumu.Reddedildi && y.Kod == "OGRENCI_BULUNAMADI")
                y.Durum = GonderimDurumu.ZatenVardi;
            else if (y.Durum == GonderimDurumu.ZatenVardi && (y.Ogrenci = Oku<OgrenciDto>(govde)) == null)
                y = new GonderimYaniti { Durum = GonderimDurumu.Gecici, Mesaj = "Sunucunun yanıtı okunamadı." };
            return y;
        }

        /// <summary>DELETE /api/ogrenciler/{no}: öğrenci, ders kayıtları ve yoklama geçmişi silinir. 404 = zaten silinmiş.</summary>
        public async Task<GonderimYaniti> OgrenciSilAsync(string ogrenciNo)
        {
            var (y, _) = await GonderAsync(() => _http.DeleteAsync("api/ogrenciler/" + Uri.EscapeDataString(ogrenciNo)));
            if (y.Durum == GonderimDurumu.Reddedildi && y.Kod == "OGRENCI_BULUNAMADI")
                y.Durum = GonderimDurumu.ZatenVardi;
            return y;
        }

        /// <summary>İsteği gönderir, sonucu sınıflandırır. Başarılıysa gövdeyi de döndürür.</summary>
        private static async Task<(GonderimYaniti yanit, string govde)> GonderAsync(Func<Task<HttpResponseMessage>> istek)
        {
            HttpResponseMessage yanit;
            try
            {
                yanit = await istek();
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                return (new GonderimYaniti { Durum = GonderimDurumu.Gecici, Mesaj = "Sunucuya ulaşılamadı." }, null);
            }

            using (yanit)
            {
                int kod = (int)yanit.StatusCode;
                if (kod >= 200 && kod < 300)
                {
                    string govde = null;
                    try { govde = await yanit.Content.ReadAsStringAsync(); }
                    catch (HttpRequestException) { } // kayıt sunucuda; gövdenin okunamaması işi geçersiz kılmaz
                    var durum = kod == 200 ? GonderimDurumu.ZatenVardi : GonderimDurumu.Kaydedildi;
                    return (new GonderimYaniti { Durum = durum }, govde);
                }

                var (hataKodu, mesaj) = await HataOkuAsync(yanit);
                GonderimDurumu d;
                if (kod == 401) d = GonderimDurumu.AnahtarHatali;
                else if (kod >= 400 && kod < 500) d = GonderimDurumu.Reddedildi;
                else d = GonderimDurumu.Gecici;
                return (new GonderimYaniti { Durum = d, Kod = hataKodu, Mesaj = mesaj }, null);
            }
        }

        private static T Oku<T>(string govde) where T : class
        {
            if (string.IsNullOrWhiteSpace(govde)) return null;
            try { return JsonSerializer.Deserialize<T>(govde, OrtakJson.Secenekler); }
            catch (JsonException) { return null; }
        }

        /// <summary>ProblemDetails'tan "kod" ve "mesaj" alanlarını okur.</summary>
        private static async Task<(string kod, string mesaj)> HataOkuAsync(HttpResponseMessage yanit)
        {
            string varsayilan = "HTTP " + (int)yanit.StatusCode;
            try
            {
                string govde = await yanit.Content.ReadAsStringAsync();
                using (var doc = JsonDocument.Parse(govde))
                {
                    var kok = doc.RootElement;
                    string kod = kok.TryGetProperty("kod", out var k) ? k.GetString() : null;
                    string mesaj = kok.TryGetProperty("mesaj", out var m) ? m.GetString() : null;
                    return (kod, string.IsNullOrWhiteSpace(mesaj) ? varsayilan : mesaj);
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException || ex is HttpRequestException)
            {
                return (null, varsayilan);
            }
        }

        public void Dispose() => _http.Dispose();
    }
}
