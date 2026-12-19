using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WMBank.Api.Configuration;
using WMBank.Api.Data;
using WMBank.Api.Models;
using WMBank.Api.Services;
using WMBank.Api.Interfaces;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<WorkflowErrorFilter>();
    options.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None });
}).AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddScoped<ApplicationWorkflow>();
services.AddScoped<TicketService>();
AiSettings.Register(services, builder.Configuration);
services.AddScoped<DocumentService>();
services.AddSingleton<IFileStorage, LocalFileStorage>();
services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
    options.MultipartBodyLengthLimit = builder.Configuration.GetValue<long>("Storage:MaxBytes", 5242880) + 65536);
services.AddScoped<CustomerRegistration>();
services.AddScoped<IdentitySetup>();
var cookiePolicy = builder.Environment.IsDevelopment()
    ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.SecurePolicy = cookiePolicy;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.HttpOnly = true;
});
services.AddOpenApi();
services.AddProblemDetails();
services.AddDbContext<ApplicationDbContext>((provider, options) =>
    options.UseNpgsql(Database.ConnectionString(provider.GetRequiredService<IConfiguration>())));
services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 12;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = cookiePolicy;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.Cookie.SameSite = SameSiteMode.Lax;
});
services.AddAuthorization();
services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>();
services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("analysis", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("credentials", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    options.AddFixedWindowLimiter("probes", limit =>
    {
        limit.PermitLimit = 120;
        limit.Window = TimeSpan.FromMinutes(1);
    });
});

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<IdentitySetup>().InitializeAsync();
}
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    // Development cookies may use HTTP only on loopback.
    app.Use(async (context, next) =>
    {
        var ip = context.Connection.RemoteIpAddress;
        if (!context.Request.IsHttps && ip != null && !System.Net.IPAddress.IsLoopback(ip))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        await next();
    });
    app.MapOpenApi();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
var health = app.MapGroup("/api/health").RequireRateLimiting("probes");
health.MapHealthChecks("/live", new HealthCheckOptions { Predicate = _ => false });
health.MapHealthChecks("/ready");

app.Run();

public partial class Program { }
