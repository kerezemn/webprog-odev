using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Controllers;

[Authorize(Roles = Roller.Admin)]
public class HizmetlerController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(int? klinikId)
    {
        var sorgu = db.Hizmetler.Include(h => h.Klinik).AsQueryable();
        if (klinikId.HasValue)
            sorgu = sorgu.Where(h => h.KlinikId == klinikId);

        ViewBag.Klinikler = new SelectList(await db.Klinikler.OrderBy(k => k.Ad).ToListAsync(), "Id", "Ad", klinikId);
        return View(await sorgu.OrderBy(h => h.Klinik!.Ad).ThenBy(h => h.Ad).ToListAsync());
    }

    public async Task<IActionResult> Detay(int id)
    {
        var hizmet = await db.Hizmetler
            .Include(h => h.Klinik)
            .Include(h => h.Veterinerler)
            .FirstOrDefaultAsync(h => h.Id == id);
        return hizmet is null ? NotFound() : View(hizmet);
    }

    public async Task<IActionResult> Ekle()
    {
        await KlinikListesiAsync();
        return View(new Hizmet());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle([Bind("KlinikId,Ad,Aciklama,SureDakika,Ucret")] Hizmet hizmet)
    {
        if (!await db.Klinikler.AnyAsync(k => k.Id == hizmet.KlinikId))
            ModelState.AddModelError(nameof(Hizmet.KlinikId), "Geçerli bir klinik seçiniz.");
        if (!ModelState.IsValid)
        {
            await KlinikListesiAsync(hizmet.KlinikId);
            return View(hizmet);
        }

        db.Hizmetler.Add(hizmet);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hizmet.Ad} hizmeti eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Duzenle(int id)
    {
        var hizmet = await db.Hizmetler.FindAsync(id);
        if (hizmet is null)
            return NotFound();
        await KlinikListesiAsync(hizmet.KlinikId);
        return View(hizmet);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, [Bind("Id,KlinikId,Ad,Aciklama,SureDakika,Ucret")] Hizmet hizmet)
    {
        if (id != hizmet.Id)
            return BadRequest();
        if (!await db.Klinikler.AnyAsync(k => k.Id == hizmet.KlinikId))
            ModelState.AddModelError(nameof(Hizmet.KlinikId), "Geçerli bir klinik seçiniz.");
        if (!ModelState.IsValid)
        {
            await KlinikListesiAsync(hizmet.KlinikId);
            return View(hizmet);
        }

        if (!await db.Hizmetler.AnyAsync(h => h.Id == id))
            return NotFound();
        db.Update(hizmet);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = "Hizmet güncellendi. (Mevcut randevuların süre/ücreti değişmez.)";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Sil(int id)
    {
        var hizmet = await db.Hizmetler.Include(h => h.Klinik).FirstOrDefaultAsync(h => h.Id == id);
        return hizmet is null ? NotFound() : View(hizmet);
    }

    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var hizmet = await db.Hizmetler.Include(h => h.Veterinerler).FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null)
            return NotFound();

        if (await db.Randevular.AnyAsync(r => r.HizmetId == id))
        {
            TempData["Hata"] = "Bu hizmete ait randevu kayıtları olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        hizmet.Veterinerler.Clear(); // hekim-hizmet bağlantılarını kaldır
        db.Hizmetler.Remove(hizmet);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hizmet.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task KlinikListesiAsync(int? secili = null) =>
        ViewBag.Klinikler = new SelectList(await db.Klinikler.OrderBy(k => k.Ad).ToListAsync(), "Id", "Ad", secili);
}
