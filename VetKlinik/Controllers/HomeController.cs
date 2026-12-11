using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

public class HomeController(AppDbContext db, RandevuServisi randevuServisi, EvcilHayvanServisi hayvanServisi) : Controller
{
    public async Task<IActionResult> Index()
    {
        var model = new AnaSayfaViewModel
        {
            Klinikler = await db.Klinikler.Include(k => k.Hizmetler).OrderBy(k => k.Ad).ToListAsync(),
            Veterinerler = await db.Veterinerler.Include(v => v.Uzmanliklar).Include(v => v.Klinik).OrderBy(v => v.AdSoyad).ToListAsync()
        };

        if (User.IsInRole(Roller.Uye))
        {
            model.YaklasanRandevular = (await randevuServisi.ListeleAsync(User, sadeceGelecek: true))
                .Where(r => r.Durum is nameof(RandevuDurumu.Bekliyor) or nameof(RandevuDurumu.Onaylandi))
                .OrderBy(r => r.Baslangic).Take(5).ToList();

            var hayvanlar = await hayvanServisi.Erisilebilir(User)
                .Where(e => e.SahipId == User.Id())
                .Include(e => e.AsiKayitlari).ToListAsync();
            model.YaklasanAsilar = hayvanlar
                .SelectMany(h =>
                {
                    var takvim = AsiServisi.TakvimOlustur(h);
                    return takvim.Geciken.Concat(takvim.Yaklasan.Where(a => a.Durum == "Yaklaşıyor"))
                        .Select(a => (h.Ad, a));
                })
                .OrderBy(x => x.a.SonrakiDozTarihi)
                .ToList();
        }
        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
