using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

[Authorize]
public class EvcilHayvanlarController(
    AppDbContext db,
    EvcilHayvanServisi hayvanServisi,
    AsiServisi asiServisi,
    UserManager<ApplicationUser> userManager,
    IWebHostEnvironment env) : Controller
{
    private static readonly string[] IzinliUzantilar = [".jpg", ".jpeg", ".png", ".webp"];
    private const long MaksFotografBoyutu = 2 * 1024 * 1024;

    public async Task<IActionResult> Index(string? arama)
    {
        var sorgu = hayvanServisi.Erisilebilir(User).Include(e => e.Sahip).AsQueryable();
        if (!string.IsNullOrWhiteSpace(arama))
            sorgu = sorgu.Where(e => e.Ad.Contains(arama) || e.Tur.Contains(arama) || (e.Irk != null && e.Irk.Contains(arama)));

        ViewBag.Arama = arama;
        return View(await sorgu.OrderBy(e => e.Ad).ToListAsync());
    }

    public async Task<IActionResult> Detay(int id)
    {
        // baskasinin hayvaniysa 404
        var hayvan = await hayvanServisi.GetirAsync(User, id);
        if (hayvan is null)
            return NotFound();

        ViewBag.AsiTakvimi = await asiServisi.TakvimAsync(User, id);
        ViewBag.Randevular = await db.Randevular
            .Include(r => r.Hizmet).Include(r => r.Veteriner)
            .Where(r => r.EvcilHayvanId == id)
            .OrderByDescending(r => r.Baslangic)
            .ToListAsync();
        ViewBag.Duzenleyebilir = EvcilHayvanServisi.DuzenleyebilirMi(User, hayvan);
        return View(hayvan);
    }

    [Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    public async Task<IActionResult> Ekle()
    {
        var model = new EvcilHayvanFormViewModel();
        await SahipleriDoldurAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    public async Task<IActionResult> Ekle(EvcilHayvanFormViewModel model)
    {
        // uye baskasi adina hayvan ekleyemesin
        var sahipId = User.AdminMi() ? model.SahipId : User.Id();
        if (User.AdminMi() && (sahipId is null || await userManager.FindByIdAsync(sahipId) is null))
            ModelState.AddModelError(nameof(model.SahipId), "Hayvan sahibini seçiniz.");
        TarihVeFotografDogrula(model);
        if (!ModelState.IsValid)
        {
            await SahipleriDoldurAsync(model);
            return View(model);
        }

        var hayvan = new EvcilHayvan { SahipId = sahipId! };
        AlanlariAktar(model, hayvan);
        if (model.Fotograf is not null)
            hayvan.FotografYolu = await FotografKaydetAsync(model.Fotograf);

        db.EvcilHayvanlar.Add(hayvan);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hayvan.Ad} kaydedildi.";
        return RedirectToAction(nameof(Detay), new { id = hayvan.Id });
    }

    public async Task<IActionResult> Duzenle(int id)
    {
        var hayvan = await hayvanServisi.GetirAsync(User, id);
        if (hayvan is null || !EvcilHayvanServisi.DuzenleyebilirMi(User, hayvan))
            return NotFound();

        return View(new EvcilHayvanFormViewModel
        {
            Id = hayvan.Id,
            Ad = hayvan.Ad,
            Tur = hayvan.Tur,
            Irk = hayvan.Irk,
            DogumTarihi = hayvan.DogumTarihi,
            Kilo = hayvan.Kilo,
            MevcutFotograf = hayvan.FotografYolu
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, EvcilHayvanFormViewModel model)
    {
        if (id != model.Id)
            return BadRequest();
        var hayvan = await hayvanServisi.GetirAsync(User, id);
        if (hayvan is null || !EvcilHayvanServisi.DuzenleyebilirMi(User, hayvan))
            return NotFound();

        TarihVeFotografDogrula(model);
        if (!ModelState.IsValid)
        {
            model.MevcutFotograf = hayvan.FotografYolu;
            return View(model);
        }

        AlanlariAktar(model, hayvan);
        if (model.Fotograf is not null)
        {
            FotografSil(hayvan.FotografYolu);
            hayvan.FotografYolu = await FotografKaydetAsync(model.Fotograf);
        }
        await db.SaveChangesAsync();
        TempData["Mesaj"] = "Bilgiler güncellendi.";
        return RedirectToAction(nameof(Detay), new { id });
    }

    public async Task<IActionResult> Sil(int id)
    {
        var hayvan = await hayvanServisi.GetirAsync(User, id);
        if (hayvan is null || !EvcilHayvanServisi.DuzenleyebilirMi(User, hayvan))
            return NotFound();
        return View(hayvan);
    }

    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var hayvan = await hayvanServisi.GetirAsync(User, id);
        if (hayvan is null || !EvcilHayvanServisi.DuzenleyebilirMi(User, hayvan))
            return NotFound();

        if (await db.Randevular.AnyAsync(r => r.EvcilHayvanId == id))
        {
            TempData["Hata"] = "Randevu geçmişi olan bir hayvan silinemez (muayene kayıtları korunur).";
            return RedirectToAction(nameof(Detay), new { id });
        }

        FotografSil(hayvan.FotografYolu);
        db.EvcilHayvanlar.Remove(hayvan); // aşı kayıtları da silinir (cascade)
        await db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hayvan.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    private static void AlanlariAktar(EvcilHayvanFormViewModel model, EvcilHayvan hayvan)
    {
        hayvan.Ad = model.Ad.Trim();
        hayvan.Tur = model.Tur.Trim();
        hayvan.Irk = model.Irk?.Trim();
        hayvan.DogumTarihi = model.DogumTarihi!.Value;
        hayvan.Kilo = model.Kilo!.Value;
    }

    private void TarihVeFotografDogrula(EvcilHayvanFormViewModel model)
    {
        if (model.DogumTarihi > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(model.DogumTarihi), "Doğum tarihi gelecekte olamaz.");

        if (model.Fotograf is { } f)
        {
            var uzanti = Path.GetExtension(f.FileName).ToLowerInvariant();
            if (!IzinliUzantilar.Contains(uzanti) || !f.ContentType.StartsWith("image/"))
                ModelState.AddModelError(nameof(model.Fotograf), "Yalnızca JPG, PNG veya WEBP yükleyebilirsiniz.");
            else if (f.Length > MaksFotografBoyutu)
                ModelState.AddModelError(nameof(model.Fotograf), "Fotoğraf en fazla 2 MB olabilir.");
        }
    }

    private async Task<string> FotografKaydetAsync(IFormFile dosya)
    {
        var klasor = Path.Combine(env.WebRootPath, "uploads");
        Directory.CreateDirectory(klasor);
        // dosya adi guid
        var ad = $"{Guid.NewGuid():N}{Path.GetExtension(dosya.FileName).ToLowerInvariant()}";
        await using var akis = System.IO.File.Create(Path.Combine(klasor, ad));
        await dosya.CopyToAsync(akis);
        return $"/uploads/{ad}";
    }

    private void FotografSil(string? yol)
    {
        if (string.IsNullOrEmpty(yol) || !yol.StartsWith("/uploads/"))
            return;
        var tamYol = Path.Combine(env.WebRootPath, "uploads", Path.GetFileName(yol));
        if (System.IO.File.Exists(tamYol))
            System.IO.File.Delete(tamYol);
    }

    private async Task SahipleriDoldurAsync(EvcilHayvanFormViewModel model)
    {
        if (!User.AdminMi())
            return;
        var uyeler = await userManager.GetUsersInRoleAsync(Roller.Uye);
        model.Sahipler = uyeler.OrderBy(u => u.AdSoyad)
            .Select(u => new SelectListItem($"{u.AdSoyad} ({u.Email})", u.Id, u.Id == model.SahipId))
            .ToList();
    }
}
