using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.WebEncoders;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Auth;
using VetKlinik.Data;
using VetKlinik.Mcp;
using VetKlinik.Models;
using VetKlinik.Services;

var builder = WebApplication.CreateBuilder(args);

// SQLite
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlite => sqlite.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

// identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // admin sifresi "sau" olmak zorunda, o yuzden kurallari gevsettim
        options.Password.RequiredLength = 3;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Hesap/Giris";
    options.LogoutPath = "/Hesap/Cikis";
    options.AccessDeniedPath = "/Hesap/ErisimEngellendi";
    // api isteklerinde login sayfasina redirect etmesin, 401/403 donsun
    options.Events.OnRedirectToLogin = ctx => ApiYaniti(ctx, StatusCodes.Status401Unauthorized);
    options.Events.OnRedirectToAccessDenied = ctx => ApiYaniti(ctx, StatusCodes.Status403Forbidden);

    static Task ApiYaniti(Microsoft.AspNetCore.Authentication.RedirectContext<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions> ctx, int kod)
    {
        if (ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/mcp"))
            ctx.Response.StatusCode = kod;
        else
            ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    }
});

// Bearer header varsa api key ile, yoksa cookie ile giris
const string AuthSema = "CookieVeyaToken";
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = AuthSema;
        options.DefaultAuthenticateScheme = AuthSema;
        options.DefaultChallengeScheme = AuthSema;
        options.DefaultForbidScheme = AuthSema;
    })
    .AddPolicyScheme(AuthSema, "Çerez veya API anahtarı", options =>
    {
        options.ForwardDefaultSelector = ctx =>
            ctx.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? ApiTokenHandler.SemaAdi
                : IdentityConstants.ApplicationScheme;
    })
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, ApiTokenHandler>(ApiTokenHandler.SemaAdi, null);

// servisler (mvc, api ve mcp ayni servisleri kullaniyor)
builder.Services.AddScoped<EvcilHayvanServisi>();
builder.Services.AddScoped<AsiServisi>();
builder.Services.AddScoped<RandevuServisi>();
builder.Services.AddScoped<KatalogServisi>();
builder.Services.AddHttpContextAccessor();

// MCP server
builder.Services.AddMcpServer(options =>
    {
        options.ServerInfo = new() { Name = "VetKlinik", Version = "1.0.0" };
        options.ServerInstructions = "Veteriner kliniği asistanı. Kullanıcının evcil hayvanları, aşı takvimi, " +
            "hizmetler, uygun randevu saatleri ve randevu oluşturma araçları. Tarihler yyyy-MM-dd, saatler HH:mm.";
    })
    .WithHttpTransport(options => options.Stateless = true)
    .WithTools<VetKlinikAraclari>();

builder.Services.AddControllersWithViews(options =>
{
    // model binding hata mesajlari turkce olsun
    var m = options.ModelBindingMessageProvider;
    m.SetValueMustNotBeNullAccessor(_ => "Bu alan zorunludur.");
    m.SetAttemptedValueIsInvalidAccessor((deger, alan) => $"'{deger}' değeri {alan} için geçerli değil.");
    m.SetValueIsInvalidAccessor(deger => $"'{deger}' değeri geçerli değil.");
    m.SetValueMustBeANumberAccessor(alan => $"{alan} bir sayı olmalıdır.");
    m.SetMissingKeyOrValueAccessor(() => "Bu alan zorunludur.");
})
.AddJsonOptions(o =>
{
    // json'da turkce karakterler escape edilmesin
    o.JsonSerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
});

// html'de turkce karakterler &#x131; seklinde cikiyordu
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

var app = builder.Build();

// migration + seed
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    await DbSeeder.SeedAsync(scope.ServiceProvider, app.Configuration);
}

// tr-TR ama ondalik ayirici nokta olsun, yoksa input type=number ile sorun cikiyor
var kultur = (CultureInfo)CultureInfo.GetCultureInfo("tr-TR").Clone();
kultur.NumberFormat.NumberDecimalSeparator = ".";
kultur.NumberFormat.CurrencyDecimalSeparator = ".";
kultur.NumberFormat.NumberGroupSeparator = ",";
kultur.NumberFormat.CurrencyGroupSeparator = ",";
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(kultur),
    SupportedCultures = [kultur],
    SupportedUICultures = [kultur],
    RequestCultureProviders = []
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles(); // çalışma anında yüklenen fotoğraflar (wwwroot/uploads) için
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// mcp'ye sadece api key ile girilebilsin
app.MapMcp("/mcp")
    .RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute
    {
        AuthenticationSchemes = ApiTokenHandler.SemaAdi
    });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
