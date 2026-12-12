using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Helpers;
using VetKlinik.Models;

namespace VetKlinik.Services;

public class KatalogServisi(AppDbContext db)
{
    public Task<List<HizmetDto>> HizmetleriListeleAsync(int? klinikId = null, string? arama = null)
    {
        var sorgu = db.Hizmetler.AsQueryable();
        if (klinikId.HasValue)
            sorgu = sorgu.Where(h => h.KlinikId == klinikId);
        if (!string.IsNullOrWhiteSpace(arama))
            sorgu = sorgu.Where(h => h.Ad.Contains(arama));
        return sorgu.OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret, h.KlinikId, h.Klinik!.Ad))
            .ToListAsync();
    }

    public Task<HizmetDto?> HizmetGetirAsync(int id) =>
        db.Hizmetler.Where(h => h.Id == id)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret, h.KlinikId, h.Klinik!.Ad))
            .FirstOrDefaultAsync();

    public Task<List<VeterinerDto>> VeterinerleriListeleAsync(string? uzmanlik = null, int? klinikId = null, int? hizmetId = null)
    {
        var sorgu = db.Veterinerler.AsQueryable();
        if (!string.IsNullOrWhiteSpace(uzmanlik))
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => u.Ad.Contains(uzmanlik)));
        if (klinikId.HasValue)
            sorgu = sorgu.Where(v => v.KlinikId == klinikId);
        if (hizmetId.HasValue)
            sorgu = sorgu.Where(v => v.Hizmetler.Any(h => h.Id == hizmetId));

        return sorgu.OrderBy(v => v.AdSoyad)
            .Select(v => new VeterinerDto(v.Id, v.AdSoyad, v.Unvan, v.KlinikId, v.Klinik!.Ad,
                v.Uzmanliklar.OrderBy(u => u.Ad).Select(u => u.Ad).ToList(),
                v.Hizmetler.OrderBy(h => h.Ad).Select(h => h.Ad).ToList()))
            .ToListAsync();
    }

    public async Task<VeterinerDetayDto?> VeterinerGetirAsync(int id)
    {
        var v = await db.Veterinerler
            .Include(x => x.Klinik).Include(x => x.Uzmanliklar).Include(x => x.Hizmetler).Include(x => x.Musaitlikler)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v is null)
            return null;
        return new VeterinerDetayDto(v.Id, v.AdSoyad, v.Unvan, v.Telefon, v.KlinikId, v.Klinik!.Ad,
            v.Uzmanliklar.Select(u => u.Ad).OrderBy(a => a).ToList(),
            v.Hizmetler.OrderBy(h => h.Ad).Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret, h.KlinikId, v.Klinik.Ad)).ToList(),
            v.Musaitlikler.OrderBy(m => Gunler.Sira(m.Gun)).ThenBy(m => m.Baslangic)
                .Select(m => new MusaitlikDto(Gunler.Ad(m.Gun), m.Baslangic.ToString("HH:mm"), m.Bitis.ToString("HH:mm"))).ToList());
    }

    public async Task<HizmetRaporuDto> HizmetRaporuAsync(DateOnly baslangic, DateOnly bitis)
    {
        var bas = baslangic.ToDateTime(TimeOnly.MinValue);
        var son = bitis.ToDateTime(TimeOnly.MinValue).AddDays(1);

        // sqlite decimal Sum desteklemiyor, o yuzden once listeyi cekip bellekte grupluyorum
        var kayitlar = await db.Randevular
            .Where(r => r.Baslangic >= bas && r.Baslangic < son)
            .Select(r => new { r.HizmetId, HizmetAdi = r.Hizmet!.Ad, r.Durum, r.Ucret })
            .ToListAsync();

        var satirlar = kayitlar
            .GroupBy(r => new { r.HizmetId, r.HizmetAdi })
            .Select(g => new HizmetRaporDto(
                g.Key.HizmetId,
                g.Key.HizmetAdi,
                ToplamRandevu: g.Count(),
                Tamamlanan: g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                Bekleyen: g.Count(r => r.Durum == RandevuDurumu.Bekliyor),
                Onaylanan: g.Count(r => r.Durum == RandevuDurumu.Onaylandi),
                ReddedilenVeyaIptal: g.Count(r => r.Durum is RandevuDurumu.Reddedildi or RandevuDurumu.IptalEdildi),
                Ciro: g.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => r.Ucret)))
            .OrderByDescending(s => s.Ciro).ThenByDescending(s => s.ToplamRandevu)
            .ToList();

        return new HizmetRaporuDto(baslangic, bitis, satirlar.Sum(s => s.ToplamRandevu), satirlar.Sum(s => s.Ciro), satirlar);
    }
}
