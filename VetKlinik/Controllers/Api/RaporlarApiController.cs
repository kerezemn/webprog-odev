using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

[ApiController]
[Authorize(Roles = Roller.Admin)]
[Route("api/raporlar")]
[Produces("application/json")]
public class RaporlarApiController(KatalogServisi katalog) : ControllerBase
{
    // GET api/raporlar/hizmetler?baslangic=2026-11-01&bitis=2026-12-31
    [HttpGet("hizmetler")]
    public async Task<ActionResult<HizmetRaporuDto>> Hizmetler(DateOnly? baslangic, DateOnly? bitis)
    {
        var son = bitis ?? DateOnly.FromDateTime(DateTime.Today);
        var bas = baslangic ?? son.AddMonths(-3);
        if (bas > son)
            return BadRequest(new ProblemDetails { Title = "baslangic, bitis tarihinden sonra olamaz." });
        return Ok(await katalog.HizmetRaporuAsync(bas, son));
    }
}
