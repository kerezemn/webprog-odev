using Microsoft.AspNetCore.Mvc;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

[ApiController]
[Route("api/hizmetler")]
[Produces("application/json")]
public class HizmetlerApiController(KatalogServisi katalog) : ControllerBase
{
    // GET api/hizmetler?klinikId=1&arama=aşı
    [HttpGet]
    public async Task<ActionResult<List<HizmetDto>>> Listele(int? klinikId, string? arama) =>
        Ok(await katalog.HizmetleriListeleAsync(klinikId, arama));

    // GET api/hizmetler/3
    [HttpGet("{id:int}")]
    public async Task<ActionResult<HizmetDto>> Getir(int id) =>
        await katalog.HizmetGetirAsync(id) is { } hizmet ? Ok(hizmet) : NotFound();
}
