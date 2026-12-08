using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

public class EvcilHayvanServisi(AppDbContext db)
{
    public IQueryable<EvcilHayvan> Erisilebilir(ClaimsPrincipal user)
    {
        if (user.AdminMi())
            return db.EvcilHayvanlar;

        var kullaniciId = user.Id();
        if (user.VeterinerMi())
            return db.EvcilHayvanlar.Where(e =>
                e.SahipId == kullaniciId ||
                e.Randevular.Any(r => r.Veteriner!.KullaniciId == kullaniciId));

        return db.EvcilHayvanlar.Where(e => e.SahipId == kullaniciId);
    }

    public Task<EvcilHayvan?> GetirAsync(ClaimsPrincipal user, int id) =>
        Erisilebilir(user).Include(e => e.Sahip).FirstOrDefaultAsync(e => e.Id == id);

    public async Task<List<EvcilHayvan>> AdaGoreBulAsync(ClaimsPrincipal user, string ad)
    {
        var aranan = ad.Trim().ToLower(new System.Globalization.CultureInfo("tr-TR"));
        var liste = await Erisilebilir(user).ToListAsync();
        return liste.Where(e => e.Ad.ToLower(new System.Globalization.CultureInfo("tr-TR")) == aranan).ToList();
    }

    public static bool DuzenleyebilirMi(ClaimsPrincipal user, EvcilHayvan hayvan) =>
        user.AdminMi() || hayvan.SahipId == user.Id();
}
