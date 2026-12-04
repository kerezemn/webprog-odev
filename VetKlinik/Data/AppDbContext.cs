using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;

namespace VetKlinik.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Klinik> Klinikler => Set<Klinik>();
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<Uzmanlik> Uzmanliklar => Set<Uzmanlik>();
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>();
    public DbSet<Musaitlik> Musaitlikler => Set<Musaitlik>();
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Randevu> Randevular => Set<Randevu>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // coka-cok iliskiler
        builder.Entity<Veteriner>()
            .HasMany(v => v.Uzmanliklar).WithMany(u => u.Veterinerler)
            .UsingEntity(j => j.ToTable("VeterinerUzmanliklari"));
        builder.Entity<Veteriner>()
            .HasMany(v => v.Hizmetler).WithMany(h => h.Veterinerler)
            .UsingEntity(j => j.ToTable("VeterinerHizmetleri"));

        builder.Entity<Veteriner>()
            .HasOne(v => v.Kullanici).WithMany()
            .HasForeignKey(v => v.KullaniciId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.Entity<Veteriner>().HasIndex(v => v.KullaniciId).IsUnique();

        builder.Entity<EvcilHayvan>()
            .HasOne(e => e.Sahip).WithMany(u => u.EvcilHayvanlar)
            .HasForeignKey(e => e.SahipId)
            .OnDelete(DeleteBehavior.Cascade);

        // randevusu olan kayitlar silinemesin
        builder.Entity<Randevu>().HasOne(r => r.Veteriner).WithMany(v => v.Randevular).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Randevu>().HasOne(r => r.Hizmet).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Randevu>().HasOne(r => r.EvcilHayvan).WithMany(e => e.Randevular).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Randevu>().HasIndex(r => new { r.VeterinerId, r.Baslangic });
        builder.Entity<Randevu>().Property(r => r.Durum).HasConversion<string>().HasMaxLength(20);

        builder.Entity<Klinik>().HasMany(k => k.Hizmetler).WithOne(h => h.Klinik).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Klinik>().HasMany(k => k.Veterinerler).WithOne(v => v.Klinik).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<AsiKaydi>().HasIndex(a => a.SonrakiDozTarihi);
    }
}
