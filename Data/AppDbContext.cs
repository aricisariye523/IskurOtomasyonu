using IskurOtomasyon.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<Bolum> Bolumler => Set<Bolum>();
    public DbSet<Birim> Birimler => Set<Birim>();
    public DbSet<Ogrenci> Ogrenciler => Set<Ogrenci>();
    public DbSet<ProgramDonemi> ProgramDonemleri => Set<ProgramDonemi>();
    public DbSet<Katilim> Katilimlar => Set<Katilim>();
    public DbSet<BirimAtama> BirimAtamalari => Set<BirimAtama>();
    public DbSet<DanismanAtama> DanismanAtamalari => Set<DanismanAtama>();
    public DbSet<ResmiTatil> ResmiTatiller => Set<ResmiTatil>();
    public DbSet<SinavDonemi> SinavDonemleri => Set<SinavDonemi>();
    public DbSet<DersBeyani> DersBeyanlari => Set<DersBeyani>();
    public DbSet<AylikPlan> AylikPlanlar => Set<AylikPlan>();
    public DbSet<PlanGunu> PlanGunleri => Set<PlanGunu>();
    public DbSet<PlanGecmisi> PlanGecmisleri => Set<PlanGecmisi>();
    public DbSet<IzinTalebi> IzinTalepleri => Set<IzinTalebi>();
    public DbSet<IzinHareketi> IzinHareketleri => Set<IzinHareketi>();
    public DbSet<KarekodOturumu> KarekodOturumlari => Set<KarekodOturumu>();
    public DbSet<DevamKaydi> DevamKayitlari => Set<DevamKaydi>();
    public DbSet<DevamDuzeltme> DevamDuzeltmeleri => Set<DevamDuzeltme>();
    public DbSet<Gorev> Gorevler => Set<Gorev>();
    public DbSet<GorevGecmisi> GorevGecmisleri => Set<GorevGecmisi>();
    public DbSet<DanismanNotu> DanismanNotlari => Set<DanismanNotu>();
    public DbSet<DevamsizlikBildirimi> DevamsizlikBildirimleri => Set<DevamsizlikBildirimi>();
    public DbSet<IlisikKesmeKaydi> IlisikKesmeKayitlari => Set<IlisikKesmeKaydi>();
    public DbSet<Bildirim> Bildirimler => Set<Bildirim>();
    public DbSet<SistemAyari> SistemAyarlari => Set<SistemAyari>();
    public DbSet<DenetimKaydi> DenetimKayitlari => Set<DenetimKaydi>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Enum'lar veritabanında okunabilir metin olarak saklanır.
        b.Properties<Rol>().HaveConversion<string>().HaveMaxLength(30);
        b.Properties<KatilimDurumu>().HaveConversion<string>().HaveMaxLength(30);
        b.Properties<PlanDurumu>().HaveConversion<string>().HaveMaxLength(30);
        b.Properties<Dilim>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<IzinTuru>().HaveConversion<string>().HaveMaxLength(30);
        b.Properties<IzinDurumu>().HaveConversion<string>().HaveMaxLength(30);
        b.Properties<IzinHareketTuru>().HaveConversion<string>().HaveMaxLength(30);
        b.Properties<DevamDurumu>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<DevamKaynagi>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<GorevDurumu>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<BildirimDurumu>().HaveConversion<string>().HaveMaxLength(30);
        b.Properties<IlisikDurumu>().HaveConversion<string>().HaveMaxLength(30);
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        base.OnModelCreating(mb);

        // Türkçe sıralama ve büyük/küçük harf duyarsız arama
        mb.UseCollation("Turkish_CI_AS");

        mb.Entity<Kullanici>().HasIndex(x => x.KullaniciAdi).IsUnique();
        mb.Entity<Bolum>().HasIndex(x => x.Kod).IsUnique();
        mb.Entity<Birim>().HasIndex(x => x.Kod).IsUnique();

        mb.Entity<Ogrenci>().HasIndex(x => x.OgrenciNo).IsUnique();
        mb.Entity<Ogrenci>().HasIndex(x => x.TcKimlikNo).IsUnique().HasFilter("[TcKimlikNo] IS NOT NULL");
        mb.Entity<Ogrenci>().HasIndex(x => x.KullaniciId).IsUnique().HasFilter("[KullaniciId] IS NOT NULL");

        mb.Entity<Katilim>().HasIndex(x => new { x.OgrenciId, x.DonemId }).IsUnique();
        mb.Entity<Katilim>().HasIndex(x => x.Durum);

        mb.Entity<BirimAtama>().HasIndex(x => new { x.KatilimId, x.BitisTarihi });
        mb.Entity<DanismanAtama>().HasIndex(x => new { x.KatilimId, x.BitisTarihi });
        mb.Entity<DanismanAtama>().HasIndex(x => new { x.DanismanId, x.BitisTarihi });

        mb.Entity<ResmiTatil>().HasIndex(x => x.Tarih).IsUnique();
        mb.Entity<DersBeyani>().HasIndex(x => new { x.KatilimId, x.HaftaGunu, x.Dilim }).IsUnique();

        mb.Entity<AylikPlan>().HasIndex(x => new { x.KatilimId, x.Yil, x.Ay }).IsUnique();
        mb.Entity<AylikPlan>().HasIndex(x => new { x.Yil, x.Ay, x.Durum });
        mb.Entity<PlanGunu>().HasIndex(x => new { x.PlanId, x.Tarih }).IsUnique();
        mb.Entity<PlanGunu>().HasIndex(x => x.Tarih);

        mb.Entity<IzinTalebi>().HasIndex(x => new { x.KatilimId, x.Durum });
        mb.Entity<IzinHareketi>().HasIndex(x => x.KatilimId);

        mb.Entity<DevamKaydi>().HasIndex(x => new { x.KatilimId, x.Tarih }).IsUnique();
        mb.Entity<DevamKaydi>().HasIndex(x => x.Tarih);

        mb.Entity<Gorev>().HasIndex(x => new { x.KatilimId, x.Durum });
        mb.Entity<Bildirim>().HasIndex(x => new { x.AliciId, x.Okundu });
        mb.Entity<DenetimKaydi>().HasIndex(x => x.Zaman);

        // Danışman atamasında iki ayrı kullanıcı ilişkisi
        mb.Entity<DanismanAtama>().HasOne(x => x.Danisman).WithMany().HasForeignKey(x => x.DanismanId);
        mb.Entity<DanismanAtama>().HasOne(x => x.Atayan).WithMany().HasForeignKey(x => x.AtayanId);

        // Geçmiş kayıtlar silinmez: tüm ilişkilerde zincirleme silme kapalı.
        foreach (var fk in mb.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
