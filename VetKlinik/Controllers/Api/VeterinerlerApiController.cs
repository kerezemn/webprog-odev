using Microsoft.AspNetCore.Mvc;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

[ApiController]
[Route("api/veterinerler")]
[Produces("application/json")]
public class VeterinerlerApiController(KatalogServisi katalog, RandevuServisi randevuServisi) : ControllerBase
{
    // GET api/veterinerler?uzmanlik=cerrahi&klinikId=1&hizmetId=4
    [HttpGet]
    public async Task<ActionResult<List<VeterinerDto>>> Listele(string? uzmanlik, int? klinikId, int? hizmetId) =>
        Ok(await katalog.VeterinerleriListeleAsync(uzmanlik, klinikId, hizmetId));

    // GET api/veterinerler/2
    [HttpGet("{id:int}")]
    public async Task<ActionResult<VeterinerDetayDto>> Getir(int id) =>
        await katalog.VeterinerGetirAsync(id) is { } vet ? Ok(vet) : NotFound();

    [HttpGet("uygun")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UygunSaatlerDto>> Uygun(int hizmetId, DateOnly? tarih, bool sadeceBosOlanlar = true)
    {
        if (tarih is null)
            return BadRequest(new ProblemDetails { Title = "tarih parametresi zorunludur (yyyy-MM-dd)." });
        if (tarih < DateOnly.FromDateTime(DateTime.Today))
            return BadRequest(new ProblemDetails { Title = "Geçmiş bir tarih için uygun saat sorgulanamaz." });

        var sonuc = await randevuServisi.UygunSaatlerAsync(hizmetId, tarih.Value);
        if (sonuc is null)
            return NotFound(new ProblemDetails { Title = $"{hizmetId} numaralı hizmet bulunamadı." });

        return Ok(sadeceBosOlanlar
            ? sonuc with { Hekimler = sonuc.Hekimler.Where(h => h.BosSaatler.Count > 0).ToList() }
            : sonuc);
    }
}
