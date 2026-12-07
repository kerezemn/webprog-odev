using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.ViewModels;

public class VeterinerFormViewModel
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Klinik seçiniz.")]
    [Display(Name = "Klinik")]
    public int KlinikId { get; set; }

    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Ad Soyad")]
    public string AdSoyad { get; set; } = string.Empty;

    [StringLength(50)]
    [Display(Name = "Unvan")]
    public string? Unvan { get; set; }

    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(20)]
    public string? Telefon { get; set; }

    [Display(Name = "Uzmanlık alanları")]
    public List<int> SeciliUzmanliklar { get; set; } = new();

    [Display(Name = "Verebildiği hizmetler")]
    public List<int> SeciliHizmetler { get; set; } = new();

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta giriniz.")]
    [Display(Name = "Hesap e-postası")]
    public string? HesapEmail { get; set; }

    [StringLength(100, MinimumLength = 6, ErrorMessage = "Şifre en az 6 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Hesap şifresi")]
    public string? HesapSifre { get; set; }

    public string? MevcutHesapEmail { get; set; }

    public List<SelectListItem> Klinikler { get; set; } = new();
    public List<SelectListItem> Uzmanliklar { get; set; } = new();
    public List<HizmetSecenek> Hizmetler { get; set; } = new();

    public record HizmetSecenek(int Id, string Ad, int KlinikId, string KlinikAd);
}

public class MusaitlikFormViewModel
{
    public int VeterinerId { get; set; }

    [Required(ErrorMessage = "Gün zorunludur.")]
    [Display(Name = "Gün")]
    public DayOfWeek? Gun { get; set; }

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [Display(Name = "Başlangıç")]
    public TimeOnly? Baslangic { get; set; }

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [Display(Name = "Bitiş")]
    public TimeOnly? Bitis { get; set; }
}
