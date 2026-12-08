using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Dtos;
using VetKlinik.Models;

namespace VetKlinik.Services;

public class AsiServisi(EvcilHayvanServisi hayvanServisi)
{
    public const int YaklasanGunSayisi = 60;

    public async Task<AsiTakvimiDto?> TakvimAsync(ClaimsPrincipal user, int hayvanId)
    {
        var hayvan = await hayvanServisi.Erisilebilir(user)
            .Include(e => e.AsiKayitlari)
            .FirstOrDefaultAsync(e => e.Id == hayvanId);
        return hayvan is null ? null : TakvimOlustur(hayvan);
    }

    public static AsiTakvimiDto TakvimOlustur(EvcilHayvan hayvan)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var sinir = bugun.AddDays(YaklasanGunSayisi);

        AsiKaydiDto Donustur(AsiKaydi a) => new(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi, a.Notlar,
            a.SonrakiDozTarihi switch
            {
                null => "Tek doz",
                var t when t < bugun => "Gecikti",
                var t when t <= sinir => "Yaklaşıyor",
                _ => "Planlandı"
            });

        var kayitlar = hayvan.AsiKayitlari.ToList();

        // ayni asi birkac kez yapildiysa sonuncusuna bak
        var sonKayitlar = kayitlar
            .GroupBy(a => a.AsiAdi.Trim().ToLowerInvariant())
            .Select(g => g.OrderByDescending(a => a.YapildigiTarih).First())
            .Where(a => a.SonrakiDozTarihi.HasValue)
            .ToList();

        return new AsiTakvimiDto(
            hayvan.Id, hayvan.Ad, hayvan.Tur,
            Gecmis: kayitlar.OrderByDescending(a => a.YapildigiTarih).Select(Donustur).ToList(),
            Yaklasan: sonKayitlar.Where(a => a.SonrakiDozTarihi >= bugun)
                .OrderBy(a => a.SonrakiDozTarihi).Select(Donustur).ToList(),
            Geciken: sonKayitlar.Where(a => a.SonrakiDozTarihi < bugun)
                .OrderBy(a => a.SonrakiDozTarihi).Select(Donustur).ToList());
    }
}
