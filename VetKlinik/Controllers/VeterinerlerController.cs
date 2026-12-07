using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

[Authorize(Roles = Roller.Admin)]
public class VeterinerlerController(AppDbContext db, UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index(int? uzmanlikId)
    {
        var sorgu = db.Veterinerler
            .Include(v => v.Klinik)
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .AsQueryable();
        if (uzmanlikId.HasValue)
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => u.Id == uzmanlikId));

        ViewBag.Uzmanliklar = new SelectList(await db.Uzmanliklar.OrderBy(u => u.Ad).ToListAsync(), "Id", "Ad", uzmanlikId);
        return View(await sorgu.OrderBy(v => v.AdSoyad).ToListAsync());
    }

    public async Task<IActionResult> Detay(int id)
    {
        var vet = await db.Veterinerler
            .Include(v => v.Klinik)
            .Include(v => v.Kullanici)
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null)
            return NotFound();

        ViewBag.MusaitlikFormu = new MusaitlikFormViewModel { VeterinerId = id };
        return View(vet);
    }

    public async Task<IActionResult> Ekle()
    {
        var model = new VeterinerFormViewModel();
        await SecenekleriDoldurAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(VeterinerFormViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.HesapEmail))
        {
            if (string.IsNullOrWhiteSpace(model.HesapSifre))
                ModelState.AddModelError(nameof(model.HesapSifre), "Hesap açılacaksa şifre zorunludur.");
            else if (await userManager.FindByEmailAsync(model.HesapEmail) is not null)
                ModelState.AddModelError(nameof(model.HesapEmail), "Bu e-posta ile kayıtlı bir kullanıcı zaten var.");
        }
        if (!await db.Klinikler.AnyAsync(k => k.Id == model.KlinikId))
            ModelState.AddModelError(nameof(model.KlinikId), "Geçerli bir klinik seçiniz.");
        if (!ModelState.IsValid)
        {
            await SecenekleriDoldurAsync(model);
            return View(model);
        }

        var vet = new Veteriner();
        await AlanlariAktarAsync(model, vet);

        if (!string.IsNullOrWhiteSpace(model.HesapEmail))
        {
            var hesap = new ApplicationUser { UserName = model.HesapEmail, Email = model.HesapEmail, AdSoyad = model.AdSoyad, EmailConfirmed = true };
            var sonuc = await userManager.CreateAsync(hesap, model.HesapSifre!);
            if (!sonuc.Succeeded)
            {
                foreach (var hata in sonuc.Errors)
                    ModelState.AddModelError(string.Empty, hata.Description);
                await SecenekleriDoldurAsync(model);
                return View(model);
            }
            await userManager.AddToRoleAsync(hesap, Roller.Veteriner);
            vet.KullaniciId = hesap.Id;
        }

        db.Veterinerler.Add(vet);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = $"{vet.AdSoyad} eklendi. Müsaitlik saatlerini bu sayfadan tanımlayabilirsiniz.";
        return RedirectToAction(nameof(Detay), new { id = vet.Id });
    }

    public async Task<IActionResult> Duzenle(int id)
    {
        var vet = await db.Veterinerler
            .Include(v => v.Uzmanliklar).Include(v => v.Hizmetler).Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null)
            return NotFound();

        var model = new VeterinerFormViewModel
        {
            Id = vet.Id,
            KlinikId = vet.KlinikId,
            AdSoyad = vet.AdSoyad,
            Unvan = vet.Unvan,
            Telefon = vet.Telefon,
            SeciliUzmanliklar = vet.Uzmanliklar.Select(u => u.Id).ToList(),
            SeciliHizmetler = vet.Hizmetler.Select(h => h.Id).ToList(),
            MevcutHesapEmail = vet.Kullanici?.Email
        };
        await SecenekleriDoldurAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, VeterinerFormViewModel model)
    {
        if (id != model.Id)
            return BadRequest();
        var vet = await db.Veterinerler
            .Include(v => v.Uzmanliklar).Include(v => v.Hizmetler).Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null)
            return NotFound();

        if (!await db.Klinikler.AnyAsync(k => k.Id == model.KlinikId))
            ModelState.AddModelError(nameof(model.KlinikId), "Geçerli bir klinik seçiniz.");
        if (!ModelState.IsValid)
        {
            model.MevcutHesapEmail = vet.Kullanici?.Email;
            await SecenekleriDoldurAsync(model);
            return View(model);
        }

        await AlanlariAktarAsync(model, vet);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = "Hekim bilgileri güncellendi.";
        return RedirectToAction(nameof(Detay), new { id });
    }

    public async Task<IActionResult> Sil(int id)
    {
        var vet = await db.Veterinerler.Include(v => v.Klinik).FirstOrDefaultAsync(v => v.Id == id);
        return vet is null ? NotFound() : View(vet);
    }

    [HttpPost, ActionName("Sil"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var vet = await db.Veterinerler
            .Include(v => v.Uzmanliklar).Include(v => v.Hizmetler).Include(v => v.Musaitlikler)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null)
            return NotFound();

        if (await db.Randevular.AnyAsync(r => r.VeterinerId == id))
        {
            TempData["Hata"] = "Bu hekime ait randevu kayıtları olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        var kullaniciId = vet.KullaniciId;
        db.Veterinerler.Remove(vet); // müsaitlikler ve çoka-çok bağlantılar da silinir
        await db.SaveChangesAsync();

        if (kullaniciId is not null && await userManager.FindByIdAsync(kullaniciId) is { } hesap)
            await userManager.DeleteAsync(hesap);

        TempData["Mesaj"] = $"{vet.AdSoyad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikEkle(MusaitlikFormViewModel model)
    {
        var vet = await db.Veterinerler.Include(v => v.Klinik).Include(v => v.Musaitlikler)
            .FirstOrDefaultAsync(v => v.Id == model.VeterinerId);
        if (vet is null)
            return NotFound();

        string? hata = null;
        if (!ModelState.IsValid)
            hata = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
        else if (model.Bitis <= model.Baslangic)
            hata = "Bitiş saati başlangıçtan sonra olmalıdır.";
        else if (model.Baslangic < vet.Klinik!.AcilisSaati || model.Bitis > vet.Klinik.KapanisSaati)
            hata = $"Müsaitlik, klinik çalışma saatleri ({vet.Klinik.AcilisSaati:HH\\:mm}-{vet.Klinik.KapanisSaati:HH\\:mm}) içinde olmalıdır.";
        else if (vet.Musaitlikler.Any(m => m.Gun == model.Gun && m.Baslangic < model.Bitis && model.Baslangic < m.Bitis))
            hata = "Bu gün için girilen aralık mevcut bir müsaitlik aralığı ile çakışıyor.";

        if (hata is not null)
            TempData["Hata"] = hata;
        else
        {
            db.Musaitlikler.Add(new Musaitlik
            {
                VeterinerId = vet.Id,
                Gun = model.Gun!.Value,
                Baslangic = model.Baslangic!.Value,
                Bitis = model.Bitis!.Value
            });
            await db.SaveChangesAsync();
            TempData["Mesaj"] = "Müsaitlik aralığı eklendi.";
        }
        return RedirectToAction(nameof(Detay), new { id = vet.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikSil(int id)
    {
        var musaitlik = await db.Musaitlikler.FindAsync(id);
        if (musaitlik is null)
            return NotFound();
        db.Musaitlikler.Remove(musaitlik);
        await db.SaveChangesAsync();
        TempData["Mesaj"] = "Müsaitlik aralığı silindi.";
        return RedirectToAction(nameof(Detay), new { id = musaitlik.VeterinerId });
    }

    private async Task AlanlariAktarAsync(VeterinerFormViewModel model, Veteriner vet)
    {
        vet.KlinikId = model.KlinikId;
        vet.AdSoyad = model.AdSoyad;
        vet.Unvan = model.Unvan;
        vet.Telefon = model.Telefon;

        var uzmanliklar = await db.Uzmanliklar.Where(u => model.SeciliUzmanliklar.Contains(u.Id)).ToListAsync();
        // sadece kendi klinigindeki hizmetler
        var hizmetler = await db.Hizmetler
            .Where(h => model.SeciliHizmetler.Contains(h.Id) && h.KlinikId == model.KlinikId)
            .ToListAsync();

        vet.Uzmanliklar.Clear();
        foreach (var u in uzmanliklar) vet.Uzmanliklar.Add(u);
        vet.Hizmetler.Clear();
        foreach (var h in hizmetler) vet.Hizmetler.Add(h);
    }

    private async Task SecenekleriDoldurAsync(VeterinerFormViewModel model)
    {
        model.Klinikler = await db.Klinikler.OrderBy(k => k.Ad)
            .Select(k => new SelectListItem(k.Ad, k.Id.ToString())).ToListAsync();
        model.Uzmanliklar = await db.Uzmanliklar.OrderBy(u => u.Ad)
            .Select(u => new SelectListItem(u.Ad, u.Id.ToString())).ToListAsync();
        model.Hizmetler = await db.Hizmetler.OrderBy(h => h.Ad)
            .Select(h => new VeterinerFormViewModel.HizmetSecenek(h.Id, h.Ad, h.KlinikId, h.Klinik!.Ad)).ToListAsync();
    }
}
