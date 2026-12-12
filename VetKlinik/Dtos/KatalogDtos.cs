namespace VetKlinik.Dtos;

public record HizmetDto(int Id, string Ad, string? Aciklama, int SureDakika, decimal Ucret, int KlinikId, string KlinikAdi);

public record MusaitlikDto(string Gun, string Baslangic, string Bitis);

public record VeterinerDto(int Id, string AdSoyad, string? Unvan, int KlinikId, string KlinikAdi,
    IReadOnlyList<string> Uzmanliklar, IReadOnlyList<string> Hizmetler);

public record VeterinerDetayDto(int Id, string AdSoyad, string? Unvan, string? Telefon, int KlinikId, string KlinikAdi,
    IReadOnlyList<string> Uzmanliklar, IReadOnlyList<HizmetDto> Hizmetler, IReadOnlyList<MusaitlikDto> Musaitlikler);

public record EvcilHayvanDto(int Id, string Ad, string Tur, string? Irk, DateOnly DogumTarihi, double Kilo, string SahipAdi);

public record HizmetRaporDto(int HizmetId, string HizmetAdi, int ToplamRandevu, int Tamamlanan, int Bekleyen,
    int Onaylanan, int ReddedilenVeyaIptal, decimal Ciro);

public record HizmetRaporuDto(DateOnly Baslangic, DateOnly Bitis, int ToplamRandevu, decimal ToplamCiro, IReadOnlyList<HizmetRaporDto> Hizmetler);
