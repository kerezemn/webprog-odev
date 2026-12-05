using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;

namespace VetKlinik.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var rol in new[] { Roller.Admin, Roller.Veteriner, Roller.Uye })
        {
            if (!await roleManager.RoleExistsAsync(rol))
                await roleManager.CreateAsync(new IdentityRole(rol));
        }

        // admin hesabi
        var adminEmail = config["Seed:AdminEmail"] ?? "b241210057@sakarya.edu.tr";
        var adminSifre = config["Seed:AdminSifre"] ?? "sau";
        await KullaniciOlusturAsync(userManager, adminEmail, adminSifre, "Sistem Yöneticisi", Roller.Admin);

        if (await db.Klinikler.AnyAsync())
            return; // örnek veriler zaten var

        var klinik = new Klinik
        {
            Ad = "Pati Veteriner Kliniği",
            Adres = "Serdivan, Sakarya",
            Telefon = "0264 000 00 00",
            AcilisSaati = new TimeOnly(9, 0),
            KapanisSaati = new TimeOnly(18, 0)
        };
        var hizmetler = new List<Hizmet>
        {
            new() { Klinik = klinik, Ad = "Genel Muayene", SureDakika = 30, Ucret = 500, Aciklama = "Genel sağlık kontrolü" },
            new() { Klinik = klinik, Ad = "Karma Aşı", SureDakika = 20, Ucret = 750, Aciklama = "Kedi/köpek karma aşısı" },
            new() { Klinik = klinik, Ad = "Kuduz Aşısı", SureDakika = 15, Ucret = 600 },
            new() { Klinik = klinik, Ad = "Kısırlaştırma", SureDakika = 120, Ucret = 3500, Aciklama = "Genel anestezi altında operasyon" },
            new() { Klinik = klinik, Ad = "Diş Temizliği", SureDakika = 60, Ucret = 1800 },
            new() { Klinik = klinik, Ad = "Tıraş ve Bakım", SureDakika = 45, Ucret = 900 },
        };
        var uzmanliklar = new[] { "Küçük Hayvan", "Egzotik Hayvan", "Cerrahi", "Dermatoloji", "Diş Hekimliği" }
            .Select(ad => new Uzmanlik { Ad = ad }).ToList();
        db.AddRange(hizmetler);
        db.AddRange(uzmanliklar);

        var vetHesap1 = await KullaniciOlusturAsync(userManager, "ayse.vet@vetklinik.com", "vet123", "Dr. Ayşe Yılmaz", Roller.Veteriner);
        var vetHesap2 = await KullaniciOlusturAsync(userManager, "mehmet.vet@vetklinik.com", "vet123", "Dr. Mehmet Demir", Roller.Veteriner);

        var vet1 = new Veteriner
        {
            Klinik = klinik, AdSoyad = "Dr. Ayşe Yılmaz", Unvan = "Uzm. Vet. Hekim", KullaniciId = vetHesap1.Id,
            Uzmanliklar = { uzmanliklar[0], uzmanliklar[3] },
            Hizmetler = { hizmetler[0], hizmetler[1], hizmetler[2], hizmetler[5] }
        };
        var vet2 = new Veteriner
        {
            Klinik = klinik, AdSoyad = "Dr. Mehmet Demir", Unvan = "Vet. Hekim", KullaniciId = vetHesap2.Id,
            Uzmanliklar = { uzmanliklar[1], uzmanliklar[2], uzmanliklar[4] },
            Hizmetler = { hizmetler[0], hizmetler[3], hizmetler[4] }
        };
        foreach (var gun in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            vet1.Musaitlikler.Add(new Musaitlik { Gun = gun, Baslangic = new(9, 0), Bitis = new(12, 30) });
            vet1.Musaitlikler.Add(new Musaitlik { Gun = gun, Baslangic = new(13, 30), Bitis = new(17, 0) });
            vet2.Musaitlikler.Add(new Musaitlik { Gun = gun, Baslangic = new(10, 0), Bitis = new(18, 0) });
        }
        vet1.Musaitlikler.Add(new Musaitlik { Gun = DayOfWeek.Saturday, Baslangic = new(10, 0), Bitis = new(14, 0) });
        db.AddRange(vet1, vet2);

        var uye = await KullaniciOlusturAsync(userManager, "uye@vetklinik.com", "uye123", "Zeynep Kaya", Roller.Uye);
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var pamuk = new EvcilHayvan
        {
            SahipId = uye.Id, Ad = "Pamuk", Tur = "Kedi", Irk = "Van Kedisi", DogumTarihi = bugun.AddYears(-3), Kilo = 4.2,
            AsiKayitlari =
            {
                new AsiKaydi { AsiAdi = "Karma Aşı", YapildigiTarih = bugun.AddMonths(-11), SonrakiDozTarihi = bugun.AddDays(20) },
                new AsiKaydi { AsiAdi = "Kuduz Aşısı", YapildigiTarih = bugun.AddMonths(-6), SonrakiDozTarihi = bugun.AddMonths(6) },
                new AsiKaydi { AsiAdi = "İç Parazit", YapildigiTarih = bugun.AddMonths(-2), SonrakiDozTarihi = bugun.AddMonths(1) }
            }
        };
        var karabas = new EvcilHayvan
        {
            SahipId = uye.Id, Ad = "Karabaş", Tur = "Köpek", Irk = "Kangal", DogumTarihi = bugun.AddYears(-5), Kilo = 48,
            AsiKayitlari = { new AsiKaydi { AsiAdi = "Kuduz Aşısı", YapildigiTarih = bugun.AddMonths(-13), SonrakiDozTarihi = bugun.AddMonths(-1) } }
        };
        db.AddRange(pamuk, karabas);

        // rapor bos gozukmesin diye birkac eski randevu
        DateTime Gecmis(int gunOnce, int saat) => DateTime.Today.AddDays(-gunOnce).AddHours(saat);
        db.AddRange(
            GecmisRandevu(pamuk, vet1, hizmetler[0], Gecmis(30, 10), "Genel durumu iyi, kilo takibi önerildi."),
            GecmisRandevu(pamuk, vet1, hizmetler[1], Gecmis(30, 11), "Karma aşı yapıldı, yan etki gözlenmedi."),
            GecmisRandevu(karabas, vet2, hizmetler[4], Gecmis(15, 14), "Diş taşı temizlendi."),
            GecmisRandevu(karabas, vet2, hizmetler[0], Gecmis(7, 10), "Arka bacakta hafif topallama, istirahat önerildi."));

        await db.SaveChangesAsync();
    }

    private static Randevu GecmisRandevu(EvcilHayvan hayvan, Veteriner vet, Hizmet hizmet, DateTime baslangic, string not) => new()
    {
        EvcilHayvan = hayvan, Veteriner = vet, Hizmet = hizmet,
        Baslangic = baslangic, Bitis = baslangic.AddMinutes(hizmet.SureDakika),
        SureDakika = hizmet.SureDakika, Ucret = hizmet.Ucret,
        Durum = RandevuDurumu.Tamamlandi, MuayeneNotu = not, OlusturmaTarihi = baslangic.AddDays(-3)
    };

    private static async Task<ApplicationUser> KullaniciOlusturAsync(
        UserManager<ApplicationUser> userManager, string email, string sifre, string adSoyad, string rol)
    {
        var kullanici = await userManager.FindByEmailAsync(email);
        if (kullanici is null)
        {
            kullanici = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, AdSoyad = adSoyad };
            var sonuc = await userManager.CreateAsync(kullanici, sifre);
            if (!sonuc.Succeeded)
                throw new InvalidOperationException($"{email} oluşturulamadı: " +
                    string.Join(", ", sonuc.Errors.Select(e => e.Description)));
        }
        if (!await userManager.IsInRoleAsync(kullanici, rol))
            await userManager.AddToRoleAsync(kullanici, rol);
        return kullanici;
    }
}
