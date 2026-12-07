using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.Helpers;

public static class Gunler
{
    public static string Ad(DayOfWeek gun) => gun switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        _ => "Pazar"
    };

    public static int Sira(DayOfWeek gun) => gun == DayOfWeek.Sunday ? 7 : (int)gun;

    public static List<SelectListItem> SecimListesi() =>
        Enum.GetValues<DayOfWeek>()
            .OrderBy(Sira)
            .Select(g => new SelectListItem(Ad(g), ((int)g).ToString()))
            .ToList();
}
