using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;

namespace VetKlinik.Services;

public class RandevuServisi(AppDbContext db, EvcilHayvanServisi hayvanServisi)
{
    public const int SlotAraligiDakika = 15;
    public const int EnFazlaGunIleri = 90;

    // ayni anda gelen iki istek ayni saati alamasin diye
    private static readonly SemaphoreSlim OlusturmaKilidi = new(1, 1);

    private static readonly RandevuDurumu[] AktifDurumlar = [RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi];

    public IQueryable<Randevu> Erisilebilir(ClaimsPrincipal user)
    {
        if (user.AdminMi())
            return db.Randevular;
        var kullaniciId = user.Id();
        if (user.VeterinerMi())
            return db.Randevular.Where(r => r.Veteriner!.KullaniciId == kullaniciId || r.EvcilHayvan!.SahipId == kullaniciId);
        return db.Randevular.Where(r => r.EvcilHayvan!.SahipId == kullaniciId);
    }

    public Task<RandevuDto?> GetirAsync(ClaimsPrincipal user, int id) =>
        Erisilebilir(user).Where(r => r.Id == id).Select(DtoyaDonustur).FirstOrDefaultAsync();

    public Task<List<RandevuDto>> ListeleAsync(ClaimsPrincipal user, RandevuDurumu? durum = null, bool sadeceGelecek = false)
    {
        var sorgu = Erisilebilir(user);
        if (durum.HasValue)
            sorgu = sorgu.Where(r => r.Durum == durum);
        if (sadeceGelecek)
            sorgu = sorgu.Where(r => r.Baslangic >= DateTime.Now);
        return sorgu.OrderByDescending(r => r.Baslangic).Select(DtoyaDonustur).ToListAsync();
    }

    public static readonly Expression<Func<Randevu, RandevuDto>> DtoyaDonustur = r => new RandevuDto(
        r.Id,
        r.EvcilHayvanId, r.EvcilHayvan!.Ad,
        r.HizmetId, r.Hizmet!.Ad,
        r.VeterinerId, r.Veteriner!.AdSoyad,
        r.Baslangic, r.Bitis, r.SureDakika, r.Ucret,
        r.Durum.ToString(),
        r.SahipNotu, r.RedNedeni, r.MuayeneNotu);

    public async Task<UygunSaatlerDto?> UygunSaatlerAsync(int hizmetId, DateOnly tarih, int? veterinerId = null)
    {
        var hizmet = await db.Hizmetler.Include(h => h.Klinik).FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null)
            return null;

        var hekimler = await db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Musaitlikler)
            .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
            .Where(v => veterinerId == null || v.Id == veterinerId)
            .OrderBy(v => v.AdSoyad)
            .ToListAsync();

        var gunBasi = tarih.ToDateTime(TimeOnly.MinValue);
        var gunSonu = gunBasi.AddDays(1);
        var hekimIdleri = hekimler.Select(v => v.Id).ToList();
        var doluAraliklar = await db.Randevular
            .Where(r => hekimIdleri.Contains(r.VeterinerId) && AktifDurumlar.Contains(r.Durum)
                        && r.Baslangic < gunSonu && r.Bitis > gunBasi)
            .Select(r => new { r.VeterinerId, r.Baslangic, r.Bitis })
            .ToListAsync();

        var sonuc = new List<UygunHekimDto>();
        foreach (var vet in hekimler)
        {
            var saatler = new List<string>();
            foreach (var m in vet.Musaitlikler.Where(m => m.Gun == tarih.DayOfWeek).OrderBy(m => m.Baslangic))
            {
                // musaitlik ile klinik saatlerinin kesisimi
                var bas = Max(m.Baslangic, hizmet.Klinik!.AcilisSaati).ToTimeSpan();
                var son = Min(m.Bitis, hizmet.Klinik.KapanisSaati).ToTimeSpan();

                for (var t = bas; t + TimeSpan.FromMinutes(hizmet.SureDakika) <= son; t += TimeSpan.FromMinutes(SlotAraligiDakika))
                {
                    var baslangic = gunBasi + t;
                    var bitis = baslangic.AddMinutes(hizmet.SureDakika);
                    if (baslangic <= DateTime.Now)
                        continue;
                    if (doluAraliklar.Any(d => d.VeterinerId == vet.Id && d.Baslangic < bitis && baslangic < d.Bitis))
                        continue;
                    saatler.Add(baslangic.ToString("HH:mm"));
                }
            }
            sonuc.Add(new UygunHekimDto(vet.Id, vet.AdSoyad, vet.Unvan,
                vet.Uzmanliklar.Select(u => u.Ad).OrderBy(a => a).ToList(), saatler));
        }

        return new UygunSaatlerDto(hizmet.Id, hizmet.Ad, hizmet.SureDakika, hizmet.Ucret, tarih, sonuc);
    }

    public async Task<List<string>> UygunlukKontrolAsync(int hizmetId, int veterinerId, DateTime baslangic, int? evcilHayvanId = null)
    {
        var hatalar = new List<string>();

        var hizmet = await db.Hizmetler.Include(h => h.Klinik).FirstOrDefaultAsync(h => h.Id == hizmetId);
        var vet = await db.Veterinerler
            .Include(v => v.Hizmetler).Include(v => v.Musaitlikler)
            .FirstOrDefaultAsync(v => v.Id == veterinerId);
        if (hizmet is null) hatalar.Add("Seçilen hizmet bulunamadı.");
        if (vet is null) hatalar.Add("Seçilen veteriner bulunamadı.");
        if (hizmet is null || vet is null)
            return hatalar;

        if (vet.Hizmetler.All(h => h.Id != hizmetId))
            hatalar.Add($"{vet.AdSoyad} \"{hizmet.Ad}\" hizmetini vermiyor.");

        var bitis = baslangic.AddMinutes(hizmet.SureDakika);
        var saat = TimeOnly.FromDateTime(baslangic);
        var bitisSaati = TimeOnly.FromDateTime(bitis);

        if (baslangic <= DateTime.Now)
            hatalar.Add("Geçmiş bir tarihe randevu alınamaz.");
        else if (baslangic > DateTime.Today.AddDays(EnFazlaGunIleri + 1))
            hatalar.Add($"En fazla {EnFazlaGunIleri} gün sonrasına randevu alınabilir.");

        if (bitis.Date != baslangic.Date)
            hatalar.Add("Randevu gün içinde bitmelidir.");
        else if (saat < hizmet.Klinik!.AcilisSaati || bitisSaati > hizmet.Klinik.KapanisSaati)
            hatalar.Add($"Klinik çalışma saatleri {hizmet.Klinik.AcilisSaati:HH\\:mm}-{hizmet.Klinik.KapanisSaati:HH\\:mm}. " +
                        $"{hizmet.SureDakika} dakikalık hizmet bu saatlere sığmıyor.");

        var musaitMi = vet.Musaitlikler.Any(m =>
            m.Gun == baslangic.DayOfWeek && m.Baslangic <= saat && bitisSaati <= m.Bitis && bitis.Date == baslangic.Date);
        if (!musaitMi)
        {
            var gunluk = vet.Musaitlikler.Where(m => m.Gun == baslangic.DayOfWeek).OrderBy(m => m.Baslangic)
                .Select(m => $"{m.Baslangic:HH\\:mm}-{m.Bitis:HH\\:mm}").ToList();
            hatalar.Add(gunluk.Count == 0
                ? $"{vet.AdSoyad} bu gün çalışmıyor."
                : $"{vet.AdSoyad} bu gün yalnızca {string.Join(", ", gunluk)} saatlerinde müsait " +
                  $"(hizmet süresi {hizmet.SureDakika} dk dahil).");
        }

        // cakisma kontrolu (hizmet suresi dahil)
        var cakisan = await db.Randevular
            .Where(r => r.VeterinerId == veterinerId && AktifDurumlar.Contains(r.Durum)
                        && r.Baslangic < bitis && baslangic < r.Bitis)
            .OrderBy(r => r.Baslangic)
            .Select(r => new { r.Baslangic, r.Bitis })
            .FirstOrDefaultAsync();
        if (cakisan is not null)
            hatalar.Add($"{vet.AdSoyad} {cakisan.Baslangic:dd.MM.yyyy HH:mm}-{cakisan.Bitis:HH:mm} arasında başka bir randevuda.");

        if (evcilHayvanId.HasValue)
        {
            var hayvanCakisma = await db.Randevular.AnyAsync(r =>
                r.EvcilHayvanId == evcilHayvanId && AktifDurumlar.Contains(r.Durum)
                && r.Baslangic < bitis && baslangic < r.Bitis);
            if (hayvanCakisma)
                hatalar.Add("Evcil hayvanınızın bu saatle çakışan başka bir randevusu var.");
        }

        return hatalar;
    }

    public async Task<RandevuSonucu> OlusturAsync(ClaimsPrincipal user, RandevuOlusturDto istek)
    {
        if (istek.Baslangic is null)
            return RandevuSonucu.Hata("Randevu tarihi ve saati zorunludur.");
        var b = istek.Baslangic.Value;
        var baslangic = new DateTime(b.Year, b.Month, b.Day, b.Hour, b.Minute, 0);

        // uye sadece kendi hayvanina randevu alabilir
        var hayvan = await hayvanServisi.Erisilebilir(user).FirstOrDefaultAsync(e => e.Id == istek.EvcilHayvanId);
        if (hayvan is null || !EvcilHayvanServisi.DuzenleyebilirMi(user, hayvan))
            return RandevuSonucu.Hata("Evcil hayvan bulunamadı.");

        await OlusturmaKilidi.WaitAsync();
        try
        {
            var hatalar = await UygunlukKontrolAsync(istek.HizmetId, istek.VeterinerId, baslangic, hayvan.Id);
            if (hatalar.Count > 0)
                return new RandevuSonucu(false, null, hatalar);

            var hizmet = await db.Hizmetler.FirstAsync(h => h.Id == istek.HizmetId);
            var randevu = new Randevu
            {
                EvcilHayvanId = hayvan.Id,
                HizmetId = hizmet.Id,
                VeterinerId = istek.VeterinerId,
                Baslangic = baslangic,
                Bitis = baslangic.AddMinutes(hizmet.SureDakika),
                SureDakika = hizmet.SureDakika, // o anki süre ve ücret randevuya kopyalanır
                Ucret = hizmet.Ucret,
                Durum = RandevuDurumu.Bekliyor,
                SahipNotu = istek.SahipNotu?.Trim(),
                OlusturmaTarihi = DateTime.Now
            };
            db.Randevular.Add(randevu);
            await db.SaveChangesAsync();

            var dto = await db.Randevular.Where(r => r.Id == randevu.Id).Select(DtoyaDonustur).FirstAsync();
            return new RandevuSonucu(true, dto, []);
        }
        finally
        {
            OlusturmaKilidi.Release();
        }
    }

    public async Task<string?> IptalEtAsync(ClaimsPrincipal user, int randevuId)
    {
        var randevu = await Erisilebilir(user).Include(r => r.EvcilHayvan).FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu is null || !EvcilHayvanServisi.DuzenleyebilirMi(user, randevu.EvcilHayvan!))
            return "Randevu bulunamadı.";
        if (!AktifDurumlar.Contains(randevu.Durum))
            return "Yalnızca bekleyen veya onaylanmış randevular iptal edilebilir.";
        if (randevu.Baslangic <= DateTime.Now)
            return "Geçmiş randevular iptal edilemez.";

        randevu.Durum = RandevuDurumu.IptalEdildi;
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<bool> YonetebilirMiAsync(ClaimsPrincipal user, int randevuId)
    {
        if (user.AdminMi())
            return await db.Randevular.AnyAsync(r => r.Id == randevuId);
        if (!user.VeterinerMi())
            return false;
        var kullaniciId = user.Id();
        return await db.Randevular.AnyAsync(r => r.Id == randevuId && r.Veteriner!.KullaniciId == kullaniciId);
    }

    public Task<string?> OnaylaAsync(ClaimsPrincipal user, int randevuId) =>
        DurumDegistirAsync(user, randevuId, r =>
        {
            if (r.Durum != RandevuDurumu.Bekliyor)
                return "Yalnızca \"Bekliyor\" durumundaki randevular onaylanabilir.";
            if (r.Baslangic <= DateTime.Now)
                return "Saati geçmiş bir randevu onaylanamaz.";
            r.Durum = RandevuDurumu.Onaylandi;
            r.RedNedeni = null;
            return null;
        });

    public Task<string?> ReddetAsync(ClaimsPrincipal user, int randevuId, string? neden) =>
        DurumDegistirAsync(user, randevuId, r =>
        {
            if (r.Durum != RandevuDurumu.Bekliyor)
                return "Yalnızca \"Bekliyor\" durumundaki randevular reddedilebilir.";
            if (string.IsNullOrWhiteSpace(neden))
                return "Red nedeni yazılmalıdır.";
            r.Durum = RandevuDurumu.Reddedildi;
            if (neden.Length > 300)
                return "Red nedeni en fazla 300 karakter olabilir.";
            r.RedNedeni = neden.Trim();
            return null;
        });

    public Task<string?> TamamlaAsync(ClaimsPrincipal user, int randevuId, string? muayeneNotu) =>
        DurumDegistirAsync(user, randevuId, r =>
        {
            if (r.Durum is not (RandevuDurumu.Onaylandi or RandevuDurumu.Tamamlandi))
                return "Yalnızca onaylanmış randevular tamamlanabilir.";
            if (r.Baslangic.Date > DateTime.Today)
                return "İleri tarihli bir randevu henüz tamamlanamaz.";
            if (string.IsNullOrWhiteSpace(muayeneNotu))
                return "Muayene notu boş olamaz.";
            r.Durum = RandevuDurumu.Tamamlandi;
            if (muayeneNotu.Length > 2000)
                return "Muayene notu en fazla 2000 karakter olabilir.";
            r.MuayeneNotu = muayeneNotu.Trim();
            return null;
        });

    private async Task<string?> DurumDegistirAsync(ClaimsPrincipal user, int randevuId, Func<Randevu, string?> islem)
    {
        if (!await YonetebilirMiAsync(user, randevuId))
            return "Bu randevu üzerinde işlem yetkiniz yok.";
        var randevu = await db.Randevular.FirstAsync(r => r.Id == randevuId);
        var hata = islem(randevu);
        if (hata is null)
            await db.SaveChangesAsync();
        return hata;
    }

    private static TimeOnly Max(TimeOnly a, TimeOnly b) => a > b ? a : b;
    private static TimeOnly Min(TimeOnly a, TimeOnly b) => a < b ? a : b;
}
