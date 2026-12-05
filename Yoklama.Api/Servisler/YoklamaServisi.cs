using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Dto;
using Yoklama.Api.Guvenlik;
using Yoklama.Api.Hatalar;
using Yoklama.Api.Hub;
using Yoklama.Api.Uclar;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Servisler;

/// <summary>Oturum ve yoklama kuralları. Uçlar yalnızca bu servisi çağırıp sonucu HTTP yanıtına çevirir.</summary>
public sealed class YoklamaServisi(YoklamaDbContext db, YoklamaBildirici bildirici, TimeProvider saat, ILogger<YoklamaServisi> logger)
{
    /// <summary>Kamera saati ile sunucu saati arasındaki kabul edilen fark.</summary>
    public static readonly TimeSpan SaatToleransi = TimeSpan.FromMinutes(2);

    private DateTime Simdi => saat.GetUtcNow().UtcDateTime;

    // ---------------------------------------------------------------- Oturumlar

    public async Task<Sonuc<OturumDto>> OturumBaslatAsync(ClaimsPrincipal kullanici, int dersId, CancellationToken ct)
    {
        if (!await db.ErisilebilirDersler(kullanici).AnyAsync(d => d.Id == dersId, ct))
            return Hata.Bulunamadi(SorunKodlari.DersBulunamadi, "Ders bulunamadı.");

        var acik = await db.Oturumlar.AsNoTracking()
            .Where(o => o.DersId == dersId && o.Durum == OturumDurumu.Acik)
            .Select(o => (int?)o.Id)
            .FirstOrDefaultAsync(ct);
        if (acik is int acikId)
            return AcikOturumHatasi(acikId);

        var oturum = new Oturum { DersId = dersId, Baslangic = Simdi, Durum = OturumDurumu.Acik };
        db.Oturumlar.Add(oturum);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException hata) when (TekilIhlal.Mi(hata))
        {
            // Eşzamanlı başka bir istek aynı derste oturumu az önce açtı (filtreli tekil indeks).
            logger.LogInformation(hata, "Eşzamanlı oturum başlatma: ders {DersId} için tekil indeks devreye girdi.", dersId);
            db.ChangeTracker.Clear();
            var digerId = await db.Oturumlar.AsNoTracking()
                .Where(o => o.DersId == dersId && o.Durum == OturumDurumu.Acik)
                .Select(o => (int?)o.Id)
                .FirstOrDefaultAsync(ct);
            return AcikOturumHatasi(digerId);
        }
        return Sonuc<OturumDto>.Tamam(oturum.Dto(), yeni: true);
    }

    private static Hata AcikOturumHatasi(int? acikId) => Hata.Cakisma(SorunKodlari.AcikOturumVar,
        acikId is null
            ? "Bu derste zaten açık bir oturum var. Yeni oturum açmadan önce onu bitirin."
            : $"Bu derste zaten açık bir oturum var (#{acikId}). Yeni oturum açmadan önce onu bitirin.");

    /// <summary>
    /// Oturumu kapatır ve gruba OturumBitti gönderir. Zaten kapalıysa olduğu gibi döner (çift tıklama hata vermez)
    /// ve olay tekrar gönderilmez.
    /// </summary>
    public async Task<Sonuc<OturumDto>> OturumBitirAsync(ClaimsPrincipal kullanici, int oturumId, CancellationToken ct)
    {
        if (!await db.ErisilebilirOturumlar(kullanici).AnyAsync(o => o.Id == oturumId, ct))
            return Hata.Bulunamadi(SorunKodlari.OturumBulunamadi, "Oturum bulunamadı.");

        // Koşullu tek güncelleme: eşzamanlı iki "bitir" isteğinden yalnızca durumu gerçekten değiştiren olay gönderir.
        var bitis = Simdi;
        var kapatilan = await db.Oturumlar
            .Where(o => o.Id == oturumId && o.Durum == OturumDurumu.Acik)
            .ExecuteUpdateAsync(x => x.SetProperty(o => o.Durum, OturumDurumu.Kapali).SetProperty(o => o.Bitis, bitis), ct);
        if (kapatilan == 1)
            await bildirici.OturumBittiAsync(oturumId, bitis);

        var oturum = await db.Oturumlar.AsNoTracking().FirstAsync(o => o.Id == oturumId, ct);
        return Sonuc<OturumDto>.Tamam(oturum.Dto());
    }

    public Task<List<AktifOturumDto>> AktifOturumlarAsync(CancellationToken ct) =>
        db.Oturumlar.AsNoTracking()
            .Where(o => o.Durum == OturumDurumu.Acik)
            .OrderBy(o => o.Baslangic)
            .Select(o => new AktifOturumDto(o.Id, o.DersId, o.Ders.Kod, o.Ders.Ad, o.Baslangic))
            .ToListAsync(ct);

    /// <summary>Kamera için: oturumda şu an "geldi" olanlar ve dersin öğrenci sayısı.</summary>
    public async Task<Sonuc<KameraOturumDurumuDto>> KameraOturumDurumuAsync(int oturumId, CancellationToken ct)
    {
        var oturum = await db.Oturumlar.AsNoTracking().FirstOrDefaultAsync(o => o.Id == oturumId, ct);
        if (oturum is null)
            return Hata.Bulunamadi(SorunKodlari.OturumBulunamadi, "Oturum bulunamadı.");

        var toplam = await db.DersOgrencileri.CountAsync(x => x.DersId == oturum.DersId, ct);
        var gelenler = await db.Yoklamalar.AsNoTracking()
            .Where(y => y.OturumId == oturumId && y.Geldi)
            .OrderByDescending(y => y.Zaman)
            .Select(y => new GelenOgrenciDto(y.Ogrenci.OgrenciNo, y.Ogrenci.AdSoyad, y.Zaman, y.Kaynak))
            .ToListAsync(ct);

        return Sonuc<KameraOturumDurumuDto>.Tamam(new KameraOturumDurumuDto(oturum.Id, oturum.Durum, toplam, gelenler));
    }

    public async Task<Sonuc<OturumYoklamaDto>> OturumYoklamasiAsync(ClaimsPrincipal kullanici, int oturumId, CancellationToken ct)
    {
        var oturum = await db.ErisilebilirOturumlar(kullanici).AsNoTracking()
            .Include(o => o.Ders)
            .FirstOrDefaultAsync(o => o.Id == oturumId, ct);
        if (oturum is null)
            return Hata.Bulunamadi(SorunKodlari.OturumBulunamadi, "Oturum bulunamadı.");

        var ogrenciler = await db.DersOgrencileri.AsNoTracking()
            .Where(x => x.DersId == oturum.DersId)
            .Select(x => x.Ogrenci)
            .OrderBy(o => o.OgrenciNo)
            .ToListAsync(ct);
        var kayitlar = await db.Yoklamalar.AsNoTracking()
            .Where(y => y.OturumId == oturumId)
            .ToDictionaryAsync(y => y.OgrenciId, ct);

        var satirlar = ogrenciler.Select(o =>
        {
            kayitlar.TryGetValue(o.Id, out var y);
            return new OgrenciYoklamaSatiriDto(
                o.Id, o.OgrenciNo, o.AdSoyad, o.RizaTarihi,
                Geldi: y?.Geldi == true,
                Zaman: y?.Zaman,
                Kaynak: y?.Kaynak,
                Mesafe: y?.Mesafe,
                DuzeltenOgretmenId: y?.DuzeltenOgretmenId,
                DuzeltmeZamani: y?.DuzeltmeZamani);
        }).ToList();

        var gelen = satirlar.Count(s => s.Geldi);
        var elle = satirlar.Count(s => s.Geldi && s.Kaynak == YoklamaKaynagi.Elle);
        var yuzde = satirlar.Count == 0 ? 0 : Math.Round(gelen * 100.0 / satirlar.Count, 1);

        return Sonuc<OturumYoklamaDto>.Tamam(new OturumYoklamaDto(
            oturum.Dto(), oturum.Ders.Dto(), satirlar, satirlar.Count, gelen, elle, gelen - elle, yuzde));
    }

    // ---------------------------------------------------------------- Yoklama

    /// <summary>
    /// Kameranın gönderdiği yoklama. Sıra: biçim → oturum ve öğrenci var mı → kayıt zaten var mı (varsa olduğu gibi döner)
    /// → derse kayıtlı mı → rıza var mı → zaman oturum aralığında mı.
    /// </summary>
    public async Task<Sonuc<YoklamaKaydiDto>> KameraYoklamasiAsync(YoklamaGonderIstegi istek, CancellationToken ct)
    {
        var no = (istek.OgrenciNo ?? "").Trim();
        if (!OgrenciNoKurali.GecerliMi(no))
            return Hata.Gecersiz(OgrenciNoKurali.Aciklama);
        if (istek.Mesafe is < 0 || (istek.Mesafe is double m && (double.IsNaN(m) || double.IsInfinity(m))))
            return Hata.Gecersiz("Mesafe negatif ya da geçersiz olamaz.");

        var oturum = await db.Oturumlar.AsNoTracking().FirstOrDefaultAsync(o => o.Id == istek.OturumId, ct);
        if (oturum is null)
            return Hata.Bulunamadi(SorunKodlari.OturumBulunamadi, "Oturum bulunamadı.");

        var ogrenci = await db.Ogrenciler.AsNoTracking().FirstOrDefaultAsync(o => o.OgrenciNo == no, ct);
        if (ogrenci is null)
            return Hata.Bulunamadi(SorunKodlari.OgrenciBulunamadi, $"{no} numaralı öğrenci bulunamadı.");

        // Tekrar gönderim (çevrimdışı kuyruk): mevcut kayıt olduğu gibi döner. Öğretmenin "gelmedi"
        // düzeltmesi de korunur; yalnızca düzeltmeden SONRAKİ bir tanıma (yeni geliş) kaydı tekrar "geldi" yapar.
        var mevcut = await MevcutKayitAsync(oturum.Id, ogrenci, ct);
        if (mevcut is not null && !DuzeltmedenSonraGeldiMi(mevcut, istek.Zaman))
            return Sonuc<YoklamaKaydiDto>.Tamam(mevcut);

        if (!await db.DersOgrencileri.AnyAsync(x => x.DersId == oturum.DersId && x.OgrenciId == ogrenci.Id, ct))
            return Hata.Kural(SorunKodlari.DerseKayitliDegil, $"{no} numaralı öğrenci bu derse kayıtlı değil.");

        if (ogrenci.RizaTarihi is null)
            return Hata.Kural(SorunKodlari.RizaYok,
                $"{no} numaralı öğrencinin açık rızası yok; kamerayla yoklama alınamaz. Öğretmen elle işaretleyebilir.");

        var simdi = Simdi;
        var zaman = istek.Zaman?.UtcDateTime ?? simdi;
        if (zaman > simdi + SaatToleransi)
            return Hata.Kural(SorunKodlari.ZamanGecersiz, "Yoklama zamanı ileri bir tarihte. Kamera bilgisayarının saatini kontrol edin.");
        if (zaman < oturum.Baslangic - SaatToleransi)
            return Hata.Kural(SorunKodlari.ZamanGecersiz, "Yoklama zamanı oturum başlangıcından önce.");
        if (oturum.Durum == OturumDurumu.Kapali && (oturum.Bitis is null || zaman > oturum.Bitis.Value + SaatToleransi))
            return Hata.Kural(SorunKodlari.OturumKapali, "Oturum kapalı ve yoklama zamanı oturum aralığının dışında.");

        if (mevcut is not null)
            return await YenidenGeldiAsync(mevcut.Id, ogrenci, zaman, istek.Mesafe, ct);

        var kayit = new YoklamaKaydi
        {
            OturumId = oturum.Id,
            OgrenciId = ogrenci.Id,
            Zaman = zaman,
            Kaynak = YoklamaKaynagi.Kamera,
            Mesafe = istek.Mesafe,
            Geldi = true
        };
        db.Yoklamalar.Add(kayit);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException hata) when (TekilIhlal.Mi(hata))
        {
            // Aynı kayıt eşzamanlı başka bir istekle az önce eklendi: onu döndür.
            logger.LogInformation(hata, "Eşzamanlı yoklama: oturum {OturumId}, öğrenci {OgrenciNo} için tekil indeks devreye girdi.", oturum.Id, no);
            db.ChangeTracker.Clear();
            var diger = await MevcutKayitAsync(oturum.Id, ogrenci, ct);
            if (diger is not null) return Sonuc<YoklamaKaydiDto>.Tamam(diger);
            throw;
        }

        var dto = kayit.Dto(ogrenci);
        await bildirici.BildirAsync(dto);
        return Sonuc<YoklamaKaydiDto>.Tamam(dto, yeni: true);
    }

    /// <summary>
    /// Öğretmenin elle düzeltmesi. Kayıt silinmez: Geldi değişir, Kaynak "elle" olur, düzelten ve zamanı saklanır.
    /// Kayıt yoksa oluşturulur (gelmedi işaretlemesi de kayıt olarak tutulur). Rıza şartı yoktur; kapalı oturumda da yapılabilir.
    /// </summary>
    public async Task<Sonuc<YoklamaKaydiDto>> ElleDuzeltAsync(
        ClaimsPrincipal kullanici, int oturumId, int ogrenciId, bool geldi, CancellationToken ct)
    {
        var ogretmenId = kullanici.OgretmenIdGetir()
                         ?? throw new InvalidOperationException("Elle düzeltme yalnızca öğretmen içindir.");

        var oturum = await db.ErisilebilirOturumlar(kullanici).AsNoTracking().FirstOrDefaultAsync(o => o.Id == oturumId, ct);
        if (oturum is null)
            return Hata.Bulunamadi(SorunKodlari.OturumBulunamadi, "Oturum bulunamadı.");

        var ogrenci = await db.Ogrenciler.AsNoTracking().FirstOrDefaultAsync(o => o.Id == ogrenciId, ct);
        if (ogrenci is null)
            return Hata.Bulunamadi(SorunKodlari.OgrenciBulunamadi, "Öğrenci bulunamadı.");

        if (!await db.DersOgrencileri.AnyAsync(x => x.DersId == oturum.DersId && x.OgrenciId == ogrenciId, ct))
            return Hata.Kural(SorunKodlari.DerseKayitliDegil, $"{ogrenci.OgrenciNo} numaralı öğrenci bu derse kayıtlı değil.");

        for (var deneme = 0; ; deneme++)
        {
            var simdi = Simdi;
            var kayit = await db.Yoklamalar.FirstOrDefaultAsync(y => y.OturumId == oturumId && y.OgrenciId == ogrenciId, ct);
            if (kayit is null)
            {
                kayit = new YoklamaKaydi { OturumId = oturumId, OgrenciId = ogrenciId, Zaman = simdi };
                db.Yoklamalar.Add(kayit);
            }
            // Mevcut kayıtta Zaman ve Mesafe korunur: ilk tanınma anı ve kanıtı kaybolmasın.
            kayit.Geldi = geldi;
            kayit.Kaynak = YoklamaKaynagi.Elle;
            kayit.DuzeltenOgretmenId = ogretmenId;
            kayit.DuzeltmeZamani = simdi;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException hata) when (TekilIhlal.Mi(hata) && deneme == 0)
            {
                // Kamera aynı anda kaydı ekledi: bir kez daha, bu sefer mevcut kaydı güncelleyerek dene.
                db.ChangeTracker.Clear();
                continue;
            }

            var dto = kayit.Dto(ogrenci);
            await bildirici.BildirAsync(dto);
            return Sonuc<YoklamaKaydiDto>.Tamam(dto);
        }
    }

    /// <summary>
    /// Öğretmen kaydı "gelmedi" yaptıktan sonra kamera öğrenciyi yeniden tanıdı mı? Tanıma anı bilinmiyorsa
    /// (zaman boş) ya da düzeltmeden önceyse bu, eski bir tanımanın tekrar gönderimidir ve öğretmenin kararı korunur.
    /// </summary>
    private static bool DuzeltmedenSonraGeldiMi(YoklamaKaydiDto mevcut, DateTimeOffset? tanimaAni) =>
        !mevcut.Geldi && mevcut.DuzeltmeZamani is DateTime duzeltme && tanimaAni is DateTimeOffset z
        && z.UtcDateTime > DateTime.SpecifyKind(duzeltme, DateTimeKind.Utc);

    /// <summary>"Gelmedi" düzeltmesinden sonra kamerayla yeniden gelen öğrenci: kayıt tekrar "geldi" ve kaynağı kamera olur.</summary>
    private async Task<Sonuc<YoklamaKaydiDto>> YenidenGeldiAsync(
        int kayitId, Ogrenci ogrenci, DateTime zaman, double? mesafe, CancellationToken ct)
    {
        var kayit = await db.Yoklamalar.FirstAsync(y => y.Id == kayitId, ct);
        if (kayit.Geldi) // bu arada öğretmen ya da başka bir istek "geldi" yaptı
            return Sonuc<YoklamaKaydiDto>.Tamam(kayit.Dto(ogrenci));

        // Düzelten öğretmen ve zamanı iz olarak kalır
        kayit.Geldi = true;
        kayit.Kaynak = YoklamaKaynagi.Kamera;
        kayit.Zaman = zaman;
        kayit.Mesafe = mesafe;
        await db.SaveChangesAsync(ct);

        var dto = kayit.Dto(ogrenci);
        await bildirici.BildirAsync(dto);
        return Sonuc<YoklamaKaydiDto>.Tamam(dto, yeni: true);
    }

    private async Task<YoklamaKaydiDto?> MevcutKayitAsync(int oturumId, Ogrenci ogrenci, CancellationToken ct)
    {
        var y = await db.Yoklamalar.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OturumId == oturumId && x.OgrenciId == ogrenci.Id, ct);
        return y?.Dto(ogrenci);
    }
}
