using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Controllers;

[Authorize(Roles = Roller.Admin)]
public class UzmanliklarController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Uzmanliklar.Include(u => u.Veterinerler).OrderBy(u => u.Ad).ToListAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle([Bind("Ad")] Uzmanlik uzmanlik)
    {
        uzmanlik.Ad = uzmanlik.Ad?.Trim() ?? string.Empty;
        if (!ModelState.IsValid || uzmanlik.Ad.Length == 0)
            TempData["Hata"] = "Uzmanlık adı zorunludur (en fazla 60 karakter).";
        else if (await db.Uzmanliklar.AnyAsync(u => u.Ad == uzmanlik.Ad))
            TempData["Hata"] = "Bu uzmanlık zaten tanımlı.";
        else
        {
            db.Uzmanliklar.Add(uzmanlik);
            await db.SaveChangesAsync();
            TempData["Mesaj"] = $"{uzmanlik.Ad} eklendi.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Sil(int id)
    {
        var uzmanlik = await db.Uzmanliklar.Include(u => u.Veterinerler).FirstOrDefaultAsync(u => u.Id == id);
        if (uzmanlik is null)
            return NotFound();
        uzmanlik.Veterinerler.Clear();
        db.Uzmanliklar.Remove(uzmanlik);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = $"{uzmanlik.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }
}
