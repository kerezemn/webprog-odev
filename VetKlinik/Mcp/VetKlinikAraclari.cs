using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Mcp;

[McpServerToolType]
public class VetKlinikAraclari(
    IHttpContextAccessor httpContextAccessor,
    KatalogServisi katalog,
    RandevuServisi randevuServisi,
    EvcilHayvanServisi hayvanServisi,
    AsiServisi asiServisi)
{
    private ClaimsPrincipal Kullanici =>
        httpContextAccessor.HttpContext?.User ?? throw new InvalidOperationException("İstek bağlamı yok.");

    [McpServerTool(Name = "hizmetleri_listele", ReadOnly = true)]
    [Description("Kliniğin sunduğu hizmetleri (id, ad, süre, ücret) listeler. Randevu almadan önce hizmetId bulmak için kullanılır.")]
    public Task<List<HizmetDto>> HizmetleriListele(
        [Description("İsteğe bağlı arama metni, örn. 'aşı'")] string? arama = null) =>
        katalog.HizmetleriListeleAsync(arama: arama);

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Belirli bir tarihte, seçilen hizmet için boş saati olan veteriner hekimleri ve boş başlangıç saatlerini listeler.")]
    public async Task<object> UygunSaatler(
        [Description("Hizmet numarası (hizmetleri_listele ile bulunur)")] int hizmetId,
        [Description("Tarih, yyyy-MM-dd biçiminde (örn. 2026-12-21)")] string tarih)
    {
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            return Hata("Tarih yyyy-MM-dd biçiminde olmalıdır.");
        if (gun < DateOnly.FromDateTime(DateTime.Today))
            return Hata("Geçmiş bir tarih için uygun saat sorgulanamaz.");

        var sonuc = await randevuServisi.UygunSaatlerAsync(hizmetId, gun);
        if (sonuc is null)
            return Hata($"{hizmetId} numaralı hizmet bulunamadı.");
        return sonuc with { Hekimler = sonuc.Hekimler.Where(h => h.BosSaatler.Count > 0).ToList() };
    }

    [McpServerTool(Name = "hayvanlarim", ReadOnly = true)]
    [Description("Oturum sahibinin kayıtlı evcil hayvanlarını listeler.")]
    public async Task<List<EvcilHayvanDto>> Hayvanlarim()
    {
        var kullaniciId = Kullanici.Id();
        return await hayvanServisi.Erisilebilir(Kullanici)
            .Where(e => e.SahipId == kullaniciId)
            .OrderBy(e => e.Ad)
            .Select(e => new EvcilHayvanDto(e.Id, e.Ad, e.Tur, e.Irk, e.DogumTarihi, e.Kilo, e.Sahip!.AdSoyad))
            .ToListAsync();
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Evcil hayvanın geçmiş aşılarını, yaklaşan ve geciken aşılarını döndürür. Örn: 'Pamuk'un bir sonraki aşısı ne zaman?'")]
    public async Task<object> AsiTakvimi(
        [Description("Evcil hayvanın adı, örn. 'Pamuk'")] string hayvanAdi)
    {
        var hayvanlar = await hayvanServisi.AdaGoreBulAsync(Kullanici, hayvanAdi);
        if (hayvanlar.Count == 0)
            return Hata($"'{hayvanAdi}' adında size ait bir evcil hayvan bulunamadı.");

        var takvimler = new List<AsiTakvimiDto>();
        foreach (var h in hayvanlar)
            takvimler.Add((await asiServisi.TakvimAsync(Kullanici, h.Id))!);
        return new
        {
            bugun = DateOnly.FromDateTime(DateTime.Today),
            takvimler = takvimler.Select(t => new
            {
                t.EvcilHayvanAdi,
                t.Tur,
                birSonrakiAsi = t.Yaklasan.FirstOrDefault(),
                yaklasanAsilar = t.Yaklasan,
                gecikenAsilar = t.Geciken,
                asiGecmisi = t.Gecmis
            })
        };
    }

    [McpServerTool(Name = "randevularim", ReadOnly = true)]
    [Description("Oturum sahibinin randevularını listeler (durum: Bekliyor, Onaylandi, Reddedildi, Tamamlandi, IptalEdildi).")]
    public Task<List<RandevuDto>> Randevularim(
        [Description("true ise yalnızca ileri tarihli randevular")] bool sadeceGelecek = true) =>
        randevuServisi.ListeleAsync(Kullanici, sadeceGelecek: sadeceGelecek);

    [McpServerTool(Name = "randevu_olustur", Destructive = false, Idempotent = false)]
    [Description("Evcil hayvan için 'Bekliyor' durumunda randevu talebi oluşturur. Saat uygun değilse (çakışma, müsaitlik dışı vb.) " +
                 "nedenini ve o gün için hekimin boş saatlerini döndürür. Önce uygun_saatler aracıyla boş saatleri kontrol edin.")]
    public async Task<object> RandevuOlustur(
        [Description("Evcil hayvanın adı, örn. 'Pamuk'")] string hayvanAdi,
        [Description("Hizmet numarası")] int hizmetId,
        [Description("Veteriner hekim numarası (uygun_saatler sonucundaki veterinerId)")] int veterinerId,
        [Description("Tarih, yyyy-MM-dd")] string tarih,
        [Description("Saat, HH:mm (örn. 10:30)")] string saat,
        [Description("Hekime iletilecek isteğe bağlı not")] string? not = null)
    {
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            return Hata("Tarih yyyy-MM-dd biçiminde olmalıdır.");
        if (!TimeOnly.TryParseExact(saat, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var zaman))
            return Hata("Saat HH:mm biçiminde olmalıdır.");

        var kullaniciId = Kullanici.Id();
        var hayvanlar = (await hayvanServisi.AdaGoreBulAsync(Kullanici, hayvanAdi)).Where(h => h.SahipId == kullaniciId).ToList();
        if (hayvanlar.Count == 0)
            return Hata($"'{hayvanAdi}' adında size ait bir evcil hayvan bulunamadı.");
        if (hayvanlar.Count > 1)
            return Hata($"'{hayvanAdi}' adında birden fazla hayvanınız var; lütfen kayıtlardaki adları farklılaştırın.");

        var sonuc = await randevuServisi.OlusturAsync(Kullanici, new RandevuOlusturDto
        {
            EvcilHayvanId = hayvanlar[0].Id,
            HizmetId = hizmetId,
            VeterinerId = veterinerId,
            Baslangic = gun.ToDateTime(zaman),
            SahipNotu = not
        });

        if (sonuc.Basarili)
            return new
            {
                basarili = true,
                mesaj = "Randevu talebi oluşturuldu. Durumu 'Bekliyor'; hekim onayladığında 'Onaylandi' olacak.",
                randevu = sonuc.Randevu
            };

        // olmadiysa ayni gunun bos saatlerini de gonder
        var alternatif = gun >= DateOnly.FromDateTime(DateTime.Today)
            ? await randevuServisi.UygunSaatlerAsync(hizmetId, gun, veterinerId)
            : null;
        return new
        {
            basarili = false,
            nedenler = sonuc.Hatalar,
            ayniGunBosSaatler = alternatif?.Hekimler.FirstOrDefault()?.BosSaatler ?? []
        };
    }

    [McpServerTool(Name = "randevu_iptal", Destructive = true)]
    [Description("Oturum sahibinin bekleyen veya onaylanmış ileri tarihli randevusunu iptal eder.")]
    public async Task<object> RandevuIptal([Description("Randevu numarası (randevularim aracından)")] int randevuId)
    {
        var hata = await randevuServisi.IptalEtAsync(Kullanici, randevuId);
        return hata is null ? new { basarili = true, mesaj = $"{randevuId} numaralı randevu iptal edildi." } : Hata(hata);
    }

    private static object Hata(string mesaj) => new { basarili = false, hata = mesaj };
}
