using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

[Authorize]
public class AsiKayitlariController(AppDbContext db, EvcilHayvanServisi hayvanServisi) : Controller
{
    public async Task<IActionResult> Ekle(int hayvanId)
    {
        var hayvan = await hayvanServisi.GetirAsync(User, hayvanId);
        if (hayvan is null)
            return NotFound();
        ViewBag.Hayvan = hayvan;
        return View(new AsiKaydi { EvcilHayvanId = hayvanId, YapildigiTarih = DateOnly.FromDateTime(DateTime.Today) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle([Bind("EvcilHayvanId,AsiAdi,YapildigiTarih,SonrakiDozTarihi,Notlar")] AsiKaydi kayit)
    {
        var hayvan = await hayvanServisi.GetirAsync(User, kayit.EvcilHayvanId);
        if (hayvan is null)
            return NotFound();

        TarihleriDogrula(kayit);
        if (!ModelState.IsValid)
        {
            ViewBag.Hayvan = hayvan;
            return View(kayit);
        }

        db.AsiKayitlari.Add(kayit);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = $"{kayit.AsiAdi} kaydı eklendi.";
        return RedirectToAction("Detay", "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    public async Task<IActionResult> Duzenle(int id)
    {
        var kayit = await ErisilebilirKayitAsync(id);
        if (kayit is null)
            return NotFound();
        ViewBag.Hayvan = kayit.EvcilHayvan;
        return View(kayit);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, [Bind("Id,AsiAdi,YapildigiTarih,SonrakiDozTarihi,Notlar")] AsiKaydi girdi)
    {
        if (id != girdi.Id)
            return BadRequest();
        var kayit = await ErisilebilirKayitAsync(id);
        if (kayit is null)
            return NotFound();

        TarihleriDogrula(girdi);
        if (!ModelState.IsValid)
        {
            girdi.EvcilHayvanId = kayit.EvcilHayvanId;
            ViewBag.Hayvan = kayit.EvcilHayvan;
            return View(girdi);
        }

        kayit.AsiAdi = girdi.AsiAdi;
        kayit.YapildigiTarih = girdi.YapildigiTarih;
        kayit.SonrakiDozTarihi = girdi.SonrakiDozTarihi;
        kayit.Notlar = girdi.Notlar;
        await db.SaveChangesAsync();
        TempData["Mesaj"] = "Aşı kaydı güncellendi.";
        return RedirectToAction("Detay", "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    public async Task<IActionResult> Sil(int id)
    {
        var kayit = await ErisilebilirKayitAsync(id);
        return kayit is null ? NotFound() : View(kayit);
    }

    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var kayit = await ErisilebilirKayitAsync(id);
        if (kayit is null)
            return NotFound();
        db.AsiKayitlari.Remove(kayit);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = "Aşı kaydı silindi.";
        return RedirectToAction("Detay", "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    private Task<AsiKaydi?> ErisilebilirKayitAsync(int id)
    {
        var hayvanlar = hayvanServisi.Erisilebilir(User);
        return db.AsiKayitlari
            .Include(a => a.EvcilHayvan)
            .Where(a => hayvanlar.Any(h => h.Id == a.EvcilHayvanId))
            .FirstOrDefaultAsync(a => a.Id == id);
    }

    private void TarihleriDogrula(AsiKaydi kayit)
    {
        if (kayit.YapildigiTarih > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(AsiKaydi.YapildigiTarih), "Yapıldığı tarih gelecekte olamaz.");
        if (kayit.SonrakiDozTarihi.HasValue && kayit.SonrakiDozTarihi <= kayit.YapildigiTarih)
            ModelState.AddModelError(nameof(AsiKaydi.SonrakiDozTarihi), "Sonraki doz tarihi, yapıldığı tarihten sonra olmalıdır.");
    }
}
