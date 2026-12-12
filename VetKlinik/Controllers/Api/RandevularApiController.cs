using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

[ApiController]
[Authorize]
[Route("api/randevular")]
[Produces("application/json")]
public class RandevularApiController(RandevuServisi randevuServisi) : ControllerBase
{
    // GET api/randevular?durum=Bekliyor&gelecek=true
    [HttpGet]
    public async Task<ActionResult<List<RandevuDto>>> Listele(RandevuDurumu? durum, bool gelecek = false) =>
        Ok(await randevuServisi.ListeleAsync(User, durum, gelecek));

    // GET api/randevular/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RandevuDto>> Getir(int id) =>
        await randevuServisi.GetirAsync(User, id) is { } r ? Ok(r) : NotFound();

    [HttpPost]
    [Authorize(Roles = $"{Roller.Uye},{Roller.Admin}")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RandevuDto>> Olustur([FromBody] RandevuOlusturDto istek)
    {
        var sonuc = await randevuServisi.OlusturAsync(User, istek);
        if (!sonuc.Basarili)
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["randevu"] = sonuc.Hatalar.ToArray()
            }) { Title = "Randevu oluşturulamadı." });

        return CreatedAtAction(nameof(Getir), new { id = sonuc.Randevu!.Id }, sonuc.Randevu);
    }

    // POST api/randevular/5/onayla
    [HttpPost("{id:int}/onayla")]
    [Authorize(Roles = $"{Roller.Admin},{Roller.Veteriner}")]
    public async Task<IActionResult> Onayla(int id)
    {
        if (!await randevuServisi.YonetebilirMiAsync(User, id))
            return NotFound();
        var hata = await randevuServisi.OnaylaAsync(User, id);
        return hata is null ? Ok(await randevuServisi.GetirAsync(User, id)) : BadRequest(new ProblemDetails { Title = hata });
    }

    public record RedIstegi(string? Neden);

    // POST api/randevular/5/reddet
    [HttpPost("{id:int}/reddet")]
    [Authorize(Roles = $"{Roller.Admin},{Roller.Veteriner}")]
    public async Task<IActionResult> Reddet(int id, [FromBody] RedIstegi istek)
    {
        if (!await randevuServisi.YonetebilirMiAsync(User, id))
            return NotFound();
        var hata = await randevuServisi.ReddetAsync(User, id, istek.Neden);
        return hata is null ? Ok(await randevuServisi.GetirAsync(User, id)) : BadRequest(new ProblemDetails { Title = hata });
    }

    // POST api/randevular/5/iptal
    [HttpPost("{id:int}/iptal")]
    public async Task<IActionResult> Iptal(int id)
    {
        if (await randevuServisi.GetirAsync(User, id) is null)
            return NotFound();
        var hata = await randevuServisi.IptalEtAsync(User, id);
        return hata is null ? NoContent() : BadRequest(new ProblemDetails { Title = hata });
    }
}
