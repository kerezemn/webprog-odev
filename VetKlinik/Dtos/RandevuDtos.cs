using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Dtos;

public record RandevuDto(
    int Id,
    int EvcilHayvanId, string EvcilHayvanAdi,
    int HizmetId, string HizmetAdi,
    int VeterinerId, string VeterinerAdi,
    DateTime Baslangic, DateTime Bitis,
    int SureDakika, decimal Ucret,
    string Durum,
    string? SahipNotu, string? RedNedeni, string? MuayeneNotu);

public record UygunHekimDto(int VeterinerId, string AdSoyad, string? Unvan, IReadOnlyList<string> Uzmanliklar, IReadOnlyList<string> BosSaatler);

public record UygunSaatlerDto(int HizmetId, string HizmetAdi, int SureDakika, decimal Ucret, DateOnly Tarih, IReadOnlyList<UygunHekimDto> Hekimler);

public class RandevuOlusturDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçiniz.")]
    [Display(Name = "Evcil Hayvan")]
    public int EvcilHayvanId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçiniz.")]
    [Display(Name = "Hizmet")]
    public int HizmetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçiniz.")]
    [Display(Name = "Veteriner")]
    public int VeterinerId { get; set; }

    [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")]
    [Display(Name = "Tarih ve saat")]
    public DateTime? Baslangic { get; set; }

    [StringLength(500)]
    [Display(Name = "Not (isteğe bağlı)")]
    public string? SahipNotu { get; set; }
}

public record RandevuSonucu(bool Basarili, RandevuDto? Randevu, IReadOnlyList<string> Hatalar)
{
    public static RandevuSonucu Hata(params string[] hatalar) => new(false, null, hatalar);
}
