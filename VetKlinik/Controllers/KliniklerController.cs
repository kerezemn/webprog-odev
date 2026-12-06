using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Controllers;

[Authorize(Roles = Roller.Admin)]
public class KliniklerController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var klinikler = await db.Klinikler
            .Include(k => k.Hizmetler)
            .Include(k => k.Veterinerler)
            .OrderBy(k => k.Ad)
            .ToListAsync();
        return View(klinikler);
    }

    public async Task<IActionResult> Detay(int id)
    {
        var klinik = await db.Klinikler
            .Include(k => k.Hizmetler)
            .Include(k => k.Veterinerler)
            .FirstOrDefaultAsync(k => k.Id == id);
        return klinik is null ? NotFound() : View(klinik);
    }

    public IActionResult Ekle() => View(new Klinik());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle([Bind("Ad,Adres,Telefon,AcilisSaati,KapanisSaati")] Klinik klinik)
    {
        SaatleriDogrula(klinik);
        if (!ModelState.IsValid)
            return View(klinik);

        db.Klinikler.Add(klinik);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = $"{klinik.Ad} eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Duzenle(int id)
    {
        var klinik = await db.Klinikler.FindAsync(id);
        return klinik is null ? NotFound() : View(klinik);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, [Bind("Id,Ad,Adres,Telefon,AcilisSaati,KapanisSaati")] Klinik klinik)
    {
        if (id != klinik.Id)
            return BadRequest();
        SaatleriDogrula(klinik);
        if (!ModelState.IsValid)
            return View(klinik);

        if (!await db.Klinikler.AnyAsync(k => k.Id == id))
            return NotFound();
        db.Update(klinik);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = "Klinik bilgileri güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Sil(int id)
    {
        var klinik = await db.Klinikler.FindAsync(id);
        return klinik is null ? NotFound() : View(klinik);
    }

    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var klinik = await db.Klinikler.FindAsync(id);
        if (klinik is null)
            return NotFound();

        if (await db.Hizmetler.AnyAsync(h => h.KlinikId == id) || await db.Veterinerler.AnyAsync(v => v.KlinikId == id))
        {
            TempData["Hata"] = "Bu kliniğe bağlı hizmet veya veteriner bulunduğu için silinemez. Önce onları silin ya da taşıyın.";
            return RedirectToAction(nameof(Index));
        }

        db.Klinikler.Remove(klinik);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = $"{klinik.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    private void SaatleriDogrula(Klinik klinik)
    {
        if (klinik.KapanisSaati <= klinik.AcilisSaati)
            ModelState.AddModelError(nameof(Klinik.KapanisSaati), "Kapanış saati açılış saatinden sonra olmalıdır.");
    }
}
