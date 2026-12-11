using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

[Authorize]
public class RandevularController(
    AppDbContext db,
    RandevuServisi randevuServisi,
    EvcilHayvanServisi hayvanServisi) : Controller
{
    public async Task<IActionResult> Index(RandevuDurumu? durum, bool gelecek = false)
    {
        ViewBag.Durum = durum;
        ViewBag.Gelecek = gelecek;
        return View(await randevuServisi.ListeleAsync(User, durum, gelecek));
    }

    public async Task<IActionResult> Detay(int id)
    {
        var randevu = await randevuServisi.GetirAsync(User, id);
        if (randevu is null)
            return NotFound();
        ViewBag.Yonetebilir = await randevuServisi.YonetebilirMiAsync(User, id);
        return View(randevu);
    }

    [Authorize(Roles = Roller.Veteriner)]
    public async Task<IActionResult> HekimPaneli()
    {
        var tumu = await randevuServisi.Erisilebilir(User)
            .Where(r => r.Veteriner!.KullaniciId == User.Id())
            .OrderBy(r => r.Baslangic)
            .Select(RandevuServisi.DtoyaDonustur)
            .ToListAsync();

        ViewBag.Bekleyenler = tumu.Where(r => r.Durum == nameof(RandevuDurumu.Bekliyor) && r.Baslangic > DateTime.Now).ToList();
        ViewBag.Bugun = tumu.Where(r => r.Baslangic.Date == DateTime.Today &&
            r.Durum is nameof(RandevuDurumu.Onaylandi) or nameof(RandevuDurumu.Tamamlandi)).ToList();
        ViewBag.Yaklasan = tumu.Where(r => r.Baslangic.Date > DateTime.Today && r.Durum == nameof(RandevuDurumu.Onaylandi)).Take(10).ToList();
        ViewBag.NotBekleyen = tumu.Where(r => r.Durum == nameof(RandevuDurumu.Onaylandi) && r.Baslangic.Date < DateTime.Today).ToList();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = $"{Roller.Admin},{Roller.Veteriner}")]
    public async Task<IActionResult> Onayla(int id, string? donus)
    {
        if (!await randevuServisi.YonetebilirMiAsync(User, id))
            return NotFound();
        return SonucaYonlendir(await randevuServisi.OnaylaAsync(User, id), "Randevu onaylandı.", id, donus);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = $"{Roller.Admin},{Roller.Veteriner}")]
    public async Task<IActionResult> Reddet(int id, string? redNedeni, string? donus)
    {
        if (!await randevuServisi.YonetebilirMiAsync(User, id))
            return NotFound();
        return SonucaYonlendir(await randevuServisi.ReddetAsync(User, id, redNedeni), "Randevu reddedildi.", id, donus);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = $"{Roller.Admin},{Roller.Veteriner}")]
    public async Task<IActionResult> Tamamla(int id, string? muayeneNotu)
    {
        if (!await randevuServisi.YonetebilirMiAsync(User, id))
            return NotFound();
        return SonucaYonlendir(await randevuServisi.TamamlaAsync(User, id, muayeneNotu), "Muayene notu kaydedildi, randevu tamamlandı.", id, null);
    }

    private IActionResult SonucaYonlendir(string? hata, string basariMesaji, int id, string? donus)
    {
        if (hata is null)
            TempData["Mesaj"] = basariMesaji;
        else
            TempData["Hata"] = hata;
        return !string.IsNullOrEmpty(donus) && Url.IsLocalUrl(donus)
            ? LocalRedirect(donus)
            : RedirectToAction(nameof(Detay), new { id });
    }

    [Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    public async Task<IActionResult> Al(int? hayvanId, int? hizmetId)
    {
        var model = new RandevuAlViewModel
        {
            EvcilHayvanId = hayvanId ?? 0,
            HizmetId = hizmetId ?? 0,
            Tarih = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        };
        await SecenekleriDoldurAsync(model);
        if (model.Hayvanlar.Count == 0)
        {
            TempData["Hata"] = "Randevu alabilmek için önce bir evcil hayvan kaydetmelisiniz.";
            return RedirectToAction("Ekle", "EvcilHayvanlar");
        }
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    public async Task<IActionResult> Al(RandevuAlViewModel model)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await randevuServisi.OlusturAsync(User, new RandevuOlusturDto
            {
                EvcilHayvanId = model.EvcilHayvanId,
                HizmetId = model.HizmetId,
                VeterinerId = model.VeterinerId,
                Baslangic = model.Tarih!.Value.ToDateTime(model.Saat!.Value),
                SahipNotu = model.SahipNotu
            });
            if (sonuc.Basarili)
            {
                TempData["Mesaj"] = "Randevu talebiniz alındı. Hekim onayladığında durumu \"Onaylandı\" olarak görünecek.";
                return RedirectToAction(nameof(Detay), new { id = sonuc.Randevu!.Id });
            }
            foreach (var hata in sonuc.Hatalar)
                ModelState.AddModelError(string.Empty, hata);
        }
        await SecenekleriDoldurAsync(model);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> UygunSaatler(int hizmetId, DateOnly tarih)
    {
        var sonuc = await randevuServisi.UygunSaatlerAsync(hizmetId, tarih);
        return sonuc is null ? NotFound() : Json(sonuc);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Iptal(int id)
    {
        var hata = await randevuServisi.IptalEtAsync(User, id);
        if (hata is null)
            TempData["Mesaj"] = "Randevu iptal edildi.";
        else
            TempData["Hata"] = hata;
        return RedirectToAction(nameof(Detay), new { id });
    }

    private async Task SecenekleriDoldurAsync(RandevuAlViewModel model)
    {
        var hayvanlar = hayvanServisi.Erisilebilir(User);
        if (!User.AdminMi())
            hayvanlar = hayvanlar.Where(e => e.SahipId == User.Id()); // hekim hesabı vb. için yalnızca kendi hayvanları

        model.Hayvanlar = await hayvanlar.OrderBy(e => e.Ad)
            .Select(e => new SelectListItem(User.AdminMi() ? $"{e.Ad} ({e.Sahip!.AdSoyad})" : $"{e.Ad} ({e.Tur})", e.Id.ToString()))
            .ToListAsync();

        var hizmetler = await db.Hizmetler.OrderBy(h => h.Ad).ToListAsync();
        model.Hizmetler = hizmetler
            .Select(h => new SelectListItem($"{h.Ad} ({h.SureDakika} dk, {h.Ucret:N2} TL)", h.Id.ToString()))
            .ToList();

        model.Veterinerler = await db.Veterinerler
            .Where(v => model.HizmetId == 0 || v.Hizmetler.Any(h => h.Id == model.HizmetId))
            .OrderBy(v => v.AdSoyad)
            .Select(v => new SelectListItem(v.AdSoyad, v.Id.ToString()))
            .ToListAsync();
    }
}
