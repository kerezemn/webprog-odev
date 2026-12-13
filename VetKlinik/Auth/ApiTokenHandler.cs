using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Auth;

public class ApiTokenHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AppDbContext db,
    IUserClaimsPrincipalFactory<ApplicationUser> principalFactory)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SemaAdi = "ApiToken";
    public const string Onek = "vk_";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var baslik = Request.Headers.Authorization.ToString();
        if (!baslik.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var anahtar = baslik["Bearer ".Length..].Trim();
        if (!anahtar.StartsWith(Onek))
            return AuthenticateResult.Fail("Geçersiz API anahtarı.");

        var ozet = OzetAl(anahtar);
        var kullanici = await db.Users.FirstOrDefaultAsync(u => u.ApiTokenHash == ozet);
        if (kullanici is null)
            return AuthenticateResult.Fail("Geçersiz API anahtarı.");

        var principal = await principalFactory.CreateAsync(kullanici);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SemaAdi));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }

    public static (string Anahtar, string Ozet) YeniAnahtar()
    {
        var anahtar = Onek + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        return (anahtar, OzetAl(anahtar));
    }

    public static string OzetAl(string anahtar) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(anahtar)));
}
