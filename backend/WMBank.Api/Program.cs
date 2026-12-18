using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WMBank.Api.Configuration;
using WMBank.Api.Data;
using WMBank.Api.Models;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
services.AddControllers(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
services.AddOpenApi();
services.AddProblemDetails();
services.AddDbContext<ApplicationDbContext>((provider, options) =>
    options.UseNpgsql(Database.ConnectionString(provider.GetRequiredService<IConfiguration>())));
services.AddIdentity<ApplicationUser, IdentityRole>(options => options.User.RequireUniqueEmail = true)
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
services.AddAuthorization();
services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>();
services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("probes", limit =>
    {
        limit.PermitLimit = 120;
        limit.Window = TimeSpan.FromMinutes(1);
    });
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
    app.MapOpenApi();
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
var health = app.MapGroup("/api/health").RequireRateLimiting("probes");
health.MapHealthChecks("/live", new HealthCheckOptions { Predicate = _ => false });
health.MapHealthChecks("/ready");

app.Run();

public partial class Program { }
