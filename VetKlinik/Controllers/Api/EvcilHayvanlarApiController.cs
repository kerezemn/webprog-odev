using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

[ApiController]
[Authorize]
[Route("api/evcilhayvanlar")]
[Produces("application/json")]
public class EvcilHayvanlarApiController(EvcilHayvanServisi hayvanServisi, AsiServisi asiServisi) : ControllerBase
{
    // GET api/evcilhayvanlar
    [HttpGet]
    public async Task<ActionResult<List<EvcilHayvanDto>>> Listele() =>
        Ok(await hayvanServisi.Erisilebilir(User)
            .OrderBy(e => e.Ad)
            .Select(e => new EvcilHayvanDto(e.Id, e.Ad, e.Tur, e.Irk, e.DogumTarihi, e.Kilo, e.Sahip!.AdSoyad))
            .ToListAsync());

    // GET api/evcilhayvanlar/1/asilar
    [HttpGet("{id:int}/asilar")]
    public async Task<ActionResult<AsiTakvimiDto>> Asilar(int id) =>
        await asiServisi.TakvimAsync(User, id) is { } takvim ? Ok(takvim) : NotFound();
}
