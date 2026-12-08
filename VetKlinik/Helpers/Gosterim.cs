using VetKlinik.Models;

namespace VetKlinik.Helpers;

public static class Gosterim
{
    public static string Yas(DateOnly dogum)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var ay = (bugun.Year - dogum.Year) * 12 + bugun.Month - dogum.Month - (bugun.Day < dogum.Day ? 1 : 0);
        return ay < 12 ? $"{Math.Max(ay, 0)} aylık" : $"{ay / 12} yaşında";
    }

    public static string DurumAdi(RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Bekliyor => "Bekliyor",
        RandevuDurumu.Onaylandi => "Onaylandı",
        RandevuDurumu.Reddedildi => "Reddedildi",
        RandevuDurumu.Tamamlandi => "Tamamlandı",
        _ => "İptal Edildi"
    };

    public static string DurumRengi(RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Bekliyor => "warning",
        RandevuDurumu.Onaylandi => "primary",
        RandevuDurumu.Reddedildi => "danger",
        RandevuDurumu.Tamamlandi => "success",
        _ => "secondary"
    };

    public static string AsiDurumRengi(string durum) => durum switch
    {
        "Gecikti" => "danger",
        "Yaklaşıyor" => "warning",
        "Planlandı" => "info",
        _ => "secondary"
    };
}
