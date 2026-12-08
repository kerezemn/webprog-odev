namespace VetKlinik.Dtos;

public record AsiKaydiDto(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi, string? Notlar, string Durum);

public record AsiTakvimiDto(
    int EvcilHayvanId,
    string EvcilHayvanAdi,
    string Tur,
    IReadOnlyList<AsiKaydiDto> Gecmis,
    IReadOnlyList<AsiKaydiDto> Yaklasan,
    IReadOnlyList<AsiKaydiDto> Geciken);
