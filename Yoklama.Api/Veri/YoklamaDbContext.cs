using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Yoklama.Ortak;

namespace Yoklama.Api.Veri;

public sealed class YoklamaDbContext(DbContextOptions<YoklamaDbContext> options) : DbContext(options)
{
    public DbSet<Ogretmen> Ogretmenler => Set<Ogretmen>();
    public DbSet<Ders> Dersler => Set<Ders>();
    public DbSet<Ogrenci> Ogrenciler => Set<Ogrenci>();
    public DbSet<DersOgrenci> DersOgrencileri => Set<DersOgrenci>();
    public DbSet<Oturum> Oturumlar => Set<Oturum>();
    public DbSet<YoklamaKaydi> Yoklamalar => Set<YoklamaKaydi>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // SQLite DateTime'ın türünü (Kind) saklamaz; okunan değer UTC işaretlenmezse JSON'da "Z" eki kaybolur.
        b.Properties<DateTime>().HaveConversion<UtcDonusturucu>();
        b.Properties<DateTime?>().HaveConversion<UtcDonusturucu>();
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Ogretmen>(e =>
        {
            e.ToTable("Ogretmen");
            e.Property(x => x.AdSoyad).HasMaxLength(100).IsRequired();
            e.Property(x => x.Eposta).HasMaxLength(200).IsRequired();
            e.Property(x => x.SifreHash).IsRequired();
            e.Property(x => x.Rol).HasMaxLength(10).IsRequired().HasDefaultValue(Roller.Ogretmen);
            e.HasIndex(x => x.Eposta).IsUnique();
        });

        m.Entity<Ders>(e =>
        {
            e.ToTable("Ders");
            e.Property(x => x.Kod).HasMaxLength(20).IsRequired();
            e.Property(x => x.Ad).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.Kod).IsUnique();
            e.HasOne(x => x.Ogretmen).WithMany(x => x.Dersler)
                .HasForeignKey(x => x.OgretmenId).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<Ogrenci>(e =>
        {
            e.ToTable("Ogrenci");
            // Uzunluk kuralı uygulamada (OgrenciNoKurali); sütun kuralı değişince migration gerekmesin diye geniş.
            e.Property(x => x.OgrenciNo).HasMaxLength(20).IsRequired();
            e.Property(x => x.AdSoyad).HasMaxLength(100).IsRequired();
            e.Property(x => x.RizaSurumu).HasMaxLength(20);
            e.HasIndex(x => x.OgrenciNo).IsUnique();
        });

        m.Entity<DersOgrenci>(e =>
        {
            e.ToTable("DersOgrenci");
            e.HasKey(x => new { x.DersId, x.OgrenciId });
            e.HasIndex(x => x.OgrenciId);
            e.HasOne(x => x.Ders).WithMany(x => x.Ogrenciler)
                .HasForeignKey(x => x.DersId).OnDelete(DeleteBehavior.Cascade);
            // KVKK: öğrenci silinince ders kayıtları da silinir.
            e.HasOne(x => x.Ogrenci).WithMany(x => x.Dersler)
                .HasForeignKey(x => x.OgrenciId).OnDelete(DeleteBehavior.Cascade);
        });

        m.Entity<Oturum>(e =>
        {
            e.ToTable("Oturum");
            e.Property(x => x.Durum).HasMaxLength(10).HasConversion(
                v => v == OturumDurumu.Acik ? "acik" : "kapali",
                v => v == "acik" ? OturumDurumu.Acik : OturumDurumu.Kapali);
            e.HasOne(x => x.Ders).WithMany(x => x.Oturumlar)
                .HasForeignKey(x => x.DersId).OnDelete(DeleteBehavior.Restrict);
            // Bir derste aynı anda tek açık oturum: yarış durumunda da veritabanı korur.
            e.HasIndex(x => x.DersId).IsUnique().HasFilter("\"Durum\" = 'acik'")
                .HasDatabaseName("IX_Oturum_DersId_TekAcik");
            e.HasIndex(x => new { x.DersId, x.Baslangic });
        });

        m.Entity<YoklamaKaydi>(e =>
        {
            e.ToTable("Yoklama");
            e.Property(x => x.Kaynak).HasMaxLength(10).HasConversion(
                v => v == YoklamaKaynagi.Elle ? "elle" : "kamera",
                v => v == "elle" ? YoklamaKaynagi.Elle : YoklamaKaynagi.Kamera);
            e.Property(x => x.Geldi).HasDefaultValue(true);
            e.HasIndex(x => new { x.OturumId, x.OgrenciId }).IsUnique();
            e.HasIndex(x => x.OgrenciId);
            e.HasOne(x => x.Oturum).WithMany(x => x.Yoklamalar)
                .HasForeignKey(x => x.OturumId).OnDelete(DeleteBehavior.Cascade);
            // KVKK: öğrenci silinince yoklama kayıtları da silinir.
            e.HasOne(x => x.Ogrenci).WithMany(x => x.Yoklamalar)
                .HasForeignKey(x => x.OgrenciId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.DuzeltenOgretmen).WithMany()
                .HasForeignKey(x => x.DuzeltenOgretmenId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}

/// <summary>Yazarken UTC'ye çevirir (Unspecified UTC kabul edilir), okurken UTC olarak işaretler.</summary>
internal sealed class UtcDonusturucu() : ValueConverter<DateTime, DateTime>(
    v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
