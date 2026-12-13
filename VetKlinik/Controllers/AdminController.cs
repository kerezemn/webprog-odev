using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

[Authorize(Roles = Roller.Admin)]
public class AdminController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var model = new AdminPanelViewModel
        {
            KlinikSayisi = await db.Klinikler.CountAsync(),
            HizmetSayisi = await db.Hizmetler.CountAsync(),
            VeterinerSayisi = await db.Veterinerler.CountAsync(),
            EvcilHayvanSayisi = await db.EvcilHayvanlar.CountAsync(),
            BekleyenRandevuSayisi = await db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor),
            BugunkuRandevuSayisi = await db.Randevular.CountAsync(r =>
                r.Baslangic >= DateTime.Today && r.Baslangic < DateTime.Today.AddDays(1) &&
                (r.Durum == RandevuDurumu.Onaylandi || r.Durum == RandevuDurumu.Bekliyor))
        };
        return View(model);
    }

    public IActionResult Rapor() => View();
}
