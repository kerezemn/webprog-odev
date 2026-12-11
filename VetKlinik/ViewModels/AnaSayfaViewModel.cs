using VetKlinik.Dtos;
using VetKlinik.Models;

namespace VetKlinik.ViewModels;

public class AnaSayfaViewModel
{
    public List<Klinik> Klinikler { get; set; } = new();
    public List<Veteriner> Veterinerler { get; set; } = new();

    // sadece uye girisi yapinca dolu
    public List<RandevuDto> YaklasanRandevular { get; set; } = new();
    public List<(string Hayvan, AsiKaydiDto Asi)> YaklasanAsilar { get; set; } = new();
}
