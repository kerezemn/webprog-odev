using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

public class Uzmanlik
{
    public int Id { get; set; }

    [Required, StringLength(60)]
    [Display(Name = "Uzmanlık")]
    public string Ad { get; set; } = string.Empty;

    public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>();
}
