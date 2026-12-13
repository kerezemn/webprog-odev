using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Auth;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

public class HesapController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Giris(string? returnUrl = null) => View(new GirisViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Giris(GirisViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var sonuc = await signInManager.PasswordSignInAsync(model.Email, model.Sifre, model.BeniHatirla, lockoutOnFailure: true);
        if (sonuc.Succeeded)
        {
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return LocalRedirect(model.ReturnUrl);
            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(string.Empty, sonuc.IsLockedOut
            ? "Çok fazla hatalı deneme. Lütfen birkaç dakika sonra tekrar deneyin."
            : "E-posta veya şifre hatalı.");
        return View(model);
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Kayit() => View(new KayitViewModel());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Kayit(KayitViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var kullanici = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            AdSoyad = model.AdSoyad,
            PhoneNumber = model.Telefon
        };
        var sonuc = await userManager.CreateAsync(kullanici, model.Sifre);
        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
                ModelState.AddModelError(string.Empty, hata.Description);
            return View(model);
        }

        // yeni kayit olan herkes Uye
        await userManager.AddToRoleAsync(kullanici, Roller.Uye);
        await signInManager.SignInAsync(kullanici, isPersistent: false);
        TempData["Mesaj"] = "Kaydınız oluşturuldu. Hoş geldiniz!";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cikis()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult ErisimEngellendi() => View();

    [Authorize]
    public async Task<IActionResult> Profil()
    {
        var kullanici = await userManager.GetUserAsync(User);
        if (kullanici is null)
            return NotFound();
        ViewBag.Roller = await userManager.GetRolesAsync(kullanici);
        return View(kullanici);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> AnahtarOlustur()
    {
        var kullanici = await userManager.GetUserAsync(User);
        if (kullanici is null)
            return NotFound();
        var (anahtar, ozet) = ApiTokenHandler.YeniAnahtar();
        kullanici.ApiTokenHash = ozet;
        await userManager.UpdateAsync(kullanici);
        TempData["YeniAnahtar"] = anahtar;
        return RedirectToAction(nameof(Profil));
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> AnahtarSil()
    {
        var kullanici = await userManager.GetUserAsync(User);
        if (kullanici is null)
            return NotFound();
        kullanici.ApiTokenHash = null;
        await userManager.UpdateAsync(kullanici);
        TempData["Mesaj"] = "API anahtarı iptal edildi.";
        return RedirectToAction(nameof(Profil));
    }
}
