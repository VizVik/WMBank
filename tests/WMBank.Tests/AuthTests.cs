using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Models;

namespace WMBank.Tests;

public sealed class AuthDatabase : IAsyncLifetime
{
    private readonly string database = "wmbank_test_" + Guid.NewGuid().ToString("N");
    private readonly DbContextOptions<ApplicationDbContext> options;
    public WebApplicationFactory<Program> Factory { get; }
    public string Storage { get; } = Path.Combine(Path.GetTempPath(), "wm-test-" + Guid.NewGuid().ToString("N"));
    public string Password { get; } = Guid.NewGuid().ToString("N") + "Aa1!";

    public AuthDatabase()
    {
        // Never accept a database name or connection string from the development app.
        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = int.Parse(Environment.GetEnvironmentVariable("POSTGRES_PORT") ?? "5432"),
            Username = Environment.GetEnvironmentVariable("POSTGRES_USER") ?? "wmbank",
            Password = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD")
                ?? throw new InvalidOperationException("Run . .\\dev.ps1 before dotnet test."),
            Database = database,
            IncludeErrorDetail = false
        };
        options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connection.ConnectionString).Options;

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Development");
            host.UseSetting("Storage:Root", Storage);
            host.UseSetting("AI:Provider", "Mock");
            host.UseSetting("Storage:Provider", "Local");
            host.UseSetting("SNS:Enabled", "false");
            host.UseSetting("ConnectionStrings:Default", connection.ConnectionString);
            foreach (var role in new[] { Roles.SupportAgent, Roles.BankingOfficer })
            {
                host.UseSetting($"Demo:{role}:Email", role + "@example.test");
                host.UseSetting($"Demo:{role}:Password", Password);
            }
        });
    }

    public async Task InitializeAsync()
    {
        await using var db = new ApplicationDbContext(options);
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        if (Directory.Exists(Storage)) Directory.Delete(Storage, recursive: true);
        await using var db = new ApplicationDbContext(options);
        if (db.Database.GetDbConnection().Database == database)
            await db.Database.EnsureDeletedAsync();
    }
}

public class AuthTests(AuthDatabase fixture) : IClassFixture<AuthDatabase>
{
    private readonly HttpClient client = fixture.Factory.CreateClient(
        new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    private readonly string email = Guid.NewGuid().ToString("N") + "@example.test";

    private async Task RefreshToken()
    {
        var csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/auth/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf!.Token);
    }

    private async Task Register()
    {
        await RefreshToken();
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Test Customer", email, fixture.Password));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task Login(string address)
    {
        await RefreshToken();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(address, fixture.Password));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.Contains("httponly", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CustomerSessionAndProfileRoundTrip()
    {
        await Register();
        await Login(email);
        var me = await client.GetFromJsonAsync<SessionResponse>("/api/auth/me");
        Assert.Equal(Roles.Customer, me!.Role);
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/api/profile");
        Assert.Equal("Test Customer", profile!.FullName);
        Assert.Equal(email, profile.Email);

        var update = new ProfileUpdate("Updated", null, null, "Test City", "12345");
        // The anonymous login token must no longer authorize a signed-in write.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/profile", update)).StatusCode);
        await RefreshToken();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/profile",
            new { userId = "someone-else", fullName = "Other" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/profile",
            update with { FullName = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/profile", update)).StatusCode);
        Assert.Equal("Test City", (await client.GetFromJsonAsync<ProfileResponse>("/api/profile"))!.City);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task DuplicateEmailIsCaseInsensitive()
    {
        await Register();
        var duplicate = new RegisterRequest("Different", email.ToUpperInvariant(), fixture.Password);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/auth/register", duplicate)).StatusCode);
    }

    [Fact]
    public async Task RegistrationRejectsInvalidInputAndPrivilegeInjection()
    {
        await RefreshToken();
        var invalid = new RegisterRequest(" ", "bad", "short");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/register", invalid)).StatusCode);
        var forged = new { fullName = "Test", email, password = fixture.Password, role = Roles.BankingOfficer };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/register", forged)).StatusCode);
        await Register();
    }

    [Fact]
    public async Task MissingAndInvalidTokensAreRejected()
    {
        var payload = new LoginRequest(email, fixture.Password);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/login", payload)).StatusCode);
        await RefreshToken();
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", "invalid");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/login", payload)).StatusCode);
    }

    [Fact]
    public async Task AnonymousRequestsReturn401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Theory]
    [InlineData(Roles.BankingOfficer)]
    [InlineData(Roles.SupportAgent)]
    public async Task StaffCannotReadOrWriteCustomerProfile(string role)
    {
        await Login(role + "@example.test");
        Assert.Equal(role, (await client.GetFromJsonAsync<SessionResponse>("/api/auth/me"))!.Role);
        await RefreshToken();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/profile", new { fullName = "Test" })).StatusCode);
    }

    [Fact]
    public async Task FailedAttemptsLockAccountWithoutRevealingReason()
    {
        await Register();
        for (var i = 0; i < 6; i++)
        {
            var password = i == 5 ? fixture.Password : "wrong";
            var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains("Invalid email or password.", await response.Content.ReadAsStringAsync());
        }
    }
}
