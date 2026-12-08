using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.ViewModels;

public class EvcilHayvanFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50)]
    [Display(Name = "Adı")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür zorunludur.")]
    [StringLength(50)]
    [Display(Name = "Tür")]
    public string Tur { get; set; } = string.Empty;

    [StringLength(50)]
    [Display(Name = "Irk")]
    public string? Irk { get; set; }

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly? DogumTarihi { get; set; }

    [Required(ErrorMessage = "Kilo zorunludur.")]
    [Range(0.01, 1000, ErrorMessage = "Kilo 0.01 ile 1000 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public double? Kilo { get; set; }

    [Display(Name = "Fotoğraf (isteğe bağlı, en fazla 2 MB)")]
    public IFormFile? Fotograf { get; set; }

    public string? MevcutFotograf { get; set; }

    [Display(Name = "Hayvan sahibi")]
    public string? SahipId { get; set; }

    public List<SelectListItem> Sahipler { get; set; } = new();
}
