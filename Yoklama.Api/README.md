# Yoklama.Api (K2)

Yüz tanımalı yoklama sisteminin sunucusu: ASP.NET Core 8 Web API, EF Core + SQLite, SignalR.
Kuralları uygular, kaydeder, panele canlı bildirir. Uç ve olay sözleşmesi: [`docs/api-sozlesmesi.md`](../docs/api-sozlesmesi.md).

| Proje | Hedef | Ne |
|---|---|---|
| `Yoklama.Api` | net8.0 | Sunucu |
| `Yoklama.Ortak` | net8.0 | Kamerayla ortak DTO'lar, `OgrenciNoKurali`, `OrtakJson` (kamera bu projeyi referans almalı) |
| `Yoklama.Api.Tests` | net8.0 | xUnit + WebApplicationFactory, bellekte SQLite |

## Geliştirme

Gereksinim: .NET 8 SDK.

```sh
cd Yoklama.Api
dotnet run                 # http://localhost:5000, Swagger: http://localhost:5000/swagger (yalnızca Development'ta açık)
```

**macOS:** 5000 portunu AirPlay Alıcısı kullanır (Sistem Ayarları → Genel → AirDrop ve Handoff). Ya onu kapat ya da
`dotnet run -- --urls http://localhost:5080` ile çalıştırıp panelin `.env` dosyasında
`VITE_API_PROXY_TARGET=http://localhost:5080` yaz.

### Tohum verisi

`Development` ortamında, veritabanı **boşsa**, açılışta `../docs/test-verisi/ornek-veri.json` yerinden okunup yüklenir
(2 öğretmen, 3 ders, 30 öğrenci, 51 ders kaydı, 12 oturum, 165 yoklama). Dosyadaki `+03:00` tarihler UTC'ye çevrilir.
Baştan yüklemek için `Yoklama.Api/yoklama.db` dosyasını silip yeniden başlat.

### Geliştirme şifreleri ve anahtarları

Hepsi `appsettings.Development.json`'dadır, herkese açıktır ve **yalnızca geliştirmede** geçerlidir.

| Ne | Değer |
|---|---|
| Öğretmen girişi | `selin.karaca@ornek.edu.tr` (BLM301, BLM305) ve `kemal.turkmen@ornek.edu.tr` (BLM311), şifre `Yoklama2026!` |
| Cihaz anahtarı (kamera) | `X-Cihaz-Anahtari: gelistirme-cihaz-anahtari` |
| JWT imza anahtarı | `Jwt:Anahtar` (geliştirme değeri) |
| CORS | `http://localhost:5173` (Vite). Panel Vite proxy'si kullanıyorsa gerekmez. |

Kendi değerini kullanmak istersen user-secrets: `dotnet user-secrets set "Cihaz:Anahtarlar:0" "baska-anahtar"`.

### Testler

```sh
dotnet test ../Yoklama.Api.Tests
```

Testler kendi küçük verisini kullanır; rapor sayıları ayrıca `ornek-veri.json` ile doğrulanır. SignalR testleri gerçek
WebSocket bağlantısı kurar. Solution'daki WinForms projesi macOS'ta derlenmez; yalnızca bu iki projeyi derle.

### Migration

```sh
dotnet tool restore                                   # dotnet-ef ve Swagger CLI (.config/dotnet-tools.json)
dotnet ef migrations add <Ad> --output-dir Veri/Migrations
dotnet ef migrations has-pending-model-changes        # modelle migration'lar uyumlu mu
```

### OpenAPI şeması (K3'ün tipleri)

```sh
./Yoklama.Api/openapi-uret.sh       # repo kökünden; docs/openapi.json'ı yeniden üretir
```

Sunucu başlatmaz, port ve veritabanı gerektirmez. Uç ya da DTO değiştiğinde çalıştırıp `docs/openapi.json`'ı commit'le.
K3: `cd Yoklama.Panel && npm run api:tipler:dosya`.

## Yayın

### Ortam değişkenleri

| Değişken | Zorunlu | Örnek / açıklama |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | evet | `Production` |
| `Jwt__Anahtar` | evet | En az 32 bayt, rastgele: `openssl rand -base64 48` |
| `Cihaz__Anahtarlar__0` | evet | En az 16 karakter. Birden fazla kamera için `__1`, `__2` ... |
| `ConnectionStrings__Yoklama` | önerilir | `Data Source=/var/lib/yoklama/yoklama.db` (yayın klasörünün **dışında**) |
| `ASPNETCORE_URLS` | hayır | `http://0.0.0.0:5000` |
| `Jwt__SureDakika` | hayır | Token geçerliliği, varsayılan `480` |
| `Cors__IzinliKaynaklar__0` | hayır | Yalnızca panel başka bir adresten sunuluyorsa |
| `Swagger__Acik` | hayır | `true`: Swagger arayüzü ve `/swagger/v1/swagger.json` açılır. Yayında varsayılan kapalı |
| `HizSiniri__Giris__IzinSayisi` | hayır | Giriş ucunda IP başına pencere başına deneme, varsayılan `10`; `0` sınırı kapatır |
| `HizSiniri__Giris__PencereSaniye` | hayır | Pencere uzunluğu, varsayılan `60` |

**Başlangıç denetimi:** Development dışındaki her ortamda JWT anahtarı ya da cihaz anahtarı eksikse, kısaysa ya da
`appsettings.Development.json`'daki geliştirme değeriyle aynıysa uygulama **başlamaz** ve hangi değişkenin
ayarlanacağını yazar. Bu denetim hiçbir ayarla kapatılamaz.

**Hız sınırı:** Giriş ucu istemcinin IP'sine göre sınırlanır. Uygulama ters vekil arkasındaysa bütün istekler vekilin
IP'sinden gelir ve herkes aynı sınırı paylaşır. Bu durumda `X-Forwarded-For`'u işlemek için
`ForwardedHeadersOptions` (yalnızca kendi vekilinize güvenerek) eklenmeli ya da sınır vekilde uygulanmalı; uygulamada
bu henüz yapılandırılmadı.

**HTTPS:** Uygulama HTTPS yönlendirmesi yapmaz. Token ve cihaz anahtarı açık metin gitmesin diye ya Kestrel'e sertifika
verin ya da önüne HTTPS sonlandıran bir ters vekil (Caddy, nginx, IIS) koyun.

### Yayın ve panel

```sh
cd Yoklama.Panel && npm ci && npm run build                 # Yoklama.Panel/dist
find ../Yoklama.Api/wwwroot -mindepth 1 ! -name .gitkeep -delete && cp -r dist/* ../Yoklama.Api/wwwroot/
cd ../Yoklama.Api && dotnet publish -c Release -o ../yayin  # wwwroot yayına girer
```

Panel aynı adresten sunulur (CORS gerekmez). `/api`, `/hub` ve `/swagger` dışındaki GET istekleri `index.html`'e düşer
(React Router). `wwwroot` içeriği repoya girmez (`.gitignore`).

### Veritabanı

- SQLite tek dosyadır. Bağlantı dizesindeki göreli yol uygulama klasörüne göredir; yayında **mutlak yol** verin ki
  yeni sürüm kopyalanırken veritabanı ezilmesin.
- **Yedek:** çalışırken dosyayı düz kopyalamayın. SQLite'ın çevrimiçi yedeğini kullanın:
  `sqlite3 /var/lib/yoklama/yoklama.db ".backup '/yedek/yoklama-$(date +%F).db'"` (zamanlanmış görevle günlük).
- **Migration:** uygulama açılışta bekleyen migration'ları kendisi uygular (`Database.MigrateAsync`). Yeni sürüme
  geçmeden önce yedek alın. Elle uygulamak isterseniz SQL betiği:
  `dotnet ef migrations script --idempotent -o yoklama.sql`.
- Tohum verisi yalnızca Development'ta yüklenir; yayında öğretmen ve ders kayıtları elle eklenir
  (şifre hash'i ASP.NET Core `PasswordHasher` ile üretilmeli).

### .NET sürümü notu

.NET 8 (LTS) desteği **Kasım 2026'da sona erdi**; güvenlik yamaları gelmiyor. API'yi .NET 10'a (LTS) taşımak için
(henüz yapılmadı):

- Üç projede `TargetFramework` → `net10.0`. `Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore.*`,
  `Microsoft.AspNetCore.SignalR.Client`, `Microsoft.AspNetCore.Mvc.Testing` paketleri ve `dotnet-ef` aracı → 10.x.
- **Swagger en büyük iş:** Swashbuckle'ın yeni sürümleri (ya da yerleşik `Microsoft.AspNetCore.OpenApi`)
  OpenAPI 3.1 ve Microsoft.OpenApi 2.x kullanır. `Swagger/SwaggerKurulumu.cs`'teki dört filtre yeniden yazılmalı
  (`OpenApiSchema.Nullable` yerine tür dizisi). Swagger CLI aracı da güncellenmeli. `openapi.json` 3.1 olur;
  openapi-typescript bunu okur ama K3 tipleri yeniden üretip kontrol etmeli.
- `ListeDegisimNedeni` metin sabitleri, .NET 9+ `JsonStringEnumMemberName` ile enum'a çevrilebilir.
- `Yoklama.Ortak` net8.0 kalabilir (net10 uygulamalar referans alabilir), ama kamera (net8.0-windows) da aynı
  nedenle `net10.0-windows`'a taşınmalı.
- Taşıma sonrası: testler, `has-pending-model-changes` ve `openapi-uret.sh` çıktısının farkı kontrol edilmeli.

## Klasörler

| Klasör | İçerik |
|---|---|
| `Uclar/` | Minimal API uçları (ince: servisi çağırıp sonucu HTTP yanıtına çevirir) |
| `Servisler/` | Kurallar: `YoklamaServisi`, `OgrenciServisi`, `RaporServisi`, `ExcelServisi` |
| `Hub/` | `YoklamaHub` ve olayları gönderen `YoklamaBildirici` |
| `Veri/` | `YoklamaDbContext`, varlıklar, migration'lar, örnek veri tohumu |
| `Guvenlik/` | JWT, cihaz anahtarı, politikalar, başlangıç denetimi |
| `Hatalar/` | ProblemDetails biçimi ve hata kodları |
| `Swagger/` | Şema filtreleri (adlar ve zorunlu/nullable alanlar K3'ün tip üretimi için) |
