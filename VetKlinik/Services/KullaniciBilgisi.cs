using System.Security.Claims;
using VetKlinik.Data;

namespace VetKlinik.Services;

public static class KullaniciBilgisi
{
    public static string Id(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Oturum açmış kullanıcı bulunamadı.");

    public static bool AdminMi(this ClaimsPrincipal user) => user.IsInRole(Roller.Admin);
    public static bool VeterinerMi(this ClaimsPrincipal user) => user.IsInRole(Roller.Veteriner);
}
