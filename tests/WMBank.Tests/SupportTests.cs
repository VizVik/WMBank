using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using WMBank.Api.DTOs;
using WMBank.Api.Interfaces;
using WMBank.Api.Models;
using static System.Net.HttpStatusCode;

namespace WMBank.Tests;

public partial class SupportTests(AuthDatabase fixture) : IClassFixture<AuthDatabase>
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private static async Task Token(HttpClient client)
    {
        var csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/auth/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf!.Token);
    }

    private async Task<HttpClient> Login(string? staff = null, HttpClient? custom = null)
    {
        var client = custom ?? fixture.Factory.CreateClient();
        var email = (staff ?? Guid.NewGuid().ToString("N")) + "@example.test";
        await Token(client);
        if (staff == null)
            (await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Test", email, fixture.Password))).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, fixture.Password))).EnsureSuccessStatusCode();
        await Token(client);
        return client;
    }

    private static async Task<Guid> Create(HttpClient customer, string url, object body)
    {
        var response = await customer.PostAsJsonAsync(url, body);
        Assert.Equal(Created, response.StatusCode);
        return Guid.Parse(response.Headers.Location!.Segments.Last());
    }

    private static async Task<Guid> Version(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<TicketDetail>(path, Json))!.Version;

    [Fact]
    public async Task TicketOwnershipAssignmentMessagingAndReopening()
    {
        using var customer = await Login();
        using var other = await Login();
        using var officer = await Login(Roles.BankingOfficer);
        using var agent = await Login(Roles.SupportAgent);
        var app = await Create(customer, "/api/applications", new NewDraft(1));
        var input = new CreateTicket("Status question", TicketCategory.ApplicationStatus, "Please advise", app);
        Assert.Equal(NotFound, (await other.PostAsJsonAsync("/api/tickets", input)).StatusCode);
        Assert.Equal(BadRequest, (await customer.PostAsJsonAsync("/api/tickets", input with { Body = " " })).StatusCode);
        var id = await Create(customer, "/api/tickets", input);
        var own = "/api/tickets/" + id;
        var queue = "/api/support/tickets/" + id;
        Assert.Equal(NotFound, (await other.GetAsync(own)).StatusCode);
        var detail = await agent.GetFromJsonAsync<TicketDetail>(queue, Json);
        Assert.Equal("Savings Account", detail!.Application!.Product);
        var version = detail.Version;
        foreach (var denied in new[] { customer, officer, agent })
            Assert.Equal(Forbidden, (await denied.PostAsJsonAsync(queue + "/analyze", new { version })).StatusCode);
        (await agent.PostAsJsonAsync(queue + "/assign", new { version })).EnsureSuccessStatusCode();
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var second = new ApplicationUser { Email = "second@example.test", UserName = "second@example.test" };
        Assert.True((await users.CreateAsync(second, fixture.Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(second, Roles.SupportAgent)).Succeeded);
        using var secondAgent = await Login("second");
        Assert.Equal(NotFound, (await secondAgent.GetAsync(queue)).StatusCode);
        Assert.Equal(NotFound, (await secondAgent.PostAsJsonAsync(queue + "/analyze", new { version })).StatusCode);

        version = await Version(agent, queue);
        (await agent.PostAsJsonAsync(queue + "/priority", new SetPriority(version, TicketPriority.High))).EnsureSuccessStatusCode();
        version = await Version(agent, queue);
        var analysis = await (await agent.PostAsJsonAsync(queue + "/analyze", new { version }))
            .Content.ReadFromJsonAsync<AnalysisResult>();
        Assert.Equal("Complete", analysis!.Outcome);
        Assert.StartsWith("Mock", analysis.GenerativeProvider);
        Assert.NotEmpty(analysis.Generation!.NextBestActions);
        Assert.NotNull(analysis.Sentiment);
        var before = await customer.GetFromJsonAsync<TicketDetail>(own, Json);
        Assert.Single(before!.Messages);
        Assert.Equal(ApplicationStatus.Draft, before.Application!.Status);
        (await customer.PutAsJsonAsync("/api/applications/" + app,
            new { version = before.Application.Version, fields = new { purpose = "Study" } })).EnsureSuccessStatusCode();
        Assert.Equal(Conflict, (await agent.PostAsJsonAsync(queue + "/messages", new Reply(version, "Stale", analysis.Id))).StatusCode);
        (await agent.PostAsJsonAsync(queue + "/messages", new Reply(version, "Manual answer"))).EnsureSuccessStatusCode();
        var answered = await customer.GetFromJsonAsync<TicketDetail>(own, Json);
        Assert.Equal(TicketStatus.AwaitingCustomer, answered!.Ticket.Status);
        Assert.Equal("Manual answer", answered.Messages.Last().Body);
        (await customer.PostAsJsonAsync(own + "/messages", new Reply(answered.Version, "Thank you"))).EnsureSuccessStatusCode();
        version = await Version(agent, queue);
        (await agent.PostAsJsonAsync(queue + "/status", new SetStatus(version, TicketStatus.Resolved))).EnsureSuccessStatusCode();
        version = await Version(customer, own);
        Assert.Equal(Conflict, (await customer.PostAsJsonAsync(own + "/messages", new Reply(version, "Blocked"))).StatusCode);
        (await customer.PostAsJsonAsync(own + "/reopen", new { version })).EnsureSuccessStatusCode();
        Assert.Equal(TicketStatus.Open, (await customer.GetFromJsonAsync<TicketDetail>(own, Json))!.Ticket.Status);
    }

    private sealed class FailedProvider : ISentimentAnalyzer, IGenerativeAssistant
    {
        public string Provider => "Unavailable test provider";
        public string Model => "stub";
        public Task<Sentiment> AnalyzeAsync(string text, CancellationToken cancellation) => throw new TimeoutException();
        public Task<GeneratedText> GenerateAsync(SupportContext context, string? sentiment, CancellationToken cancellation)
            => throw new InvalidDataException("private provider payload");
    }

    [Theory]
    [InlineData(true, false, "GenerationOnly")]
    [InlineData(false, true, "SentimentOnly")]
    [InlineData(true, true, "Unavailable")]
    public async Task ManualReplySurvivesProviderFailures(bool noTone, bool noDraft, string expected)
    {
        using var factory = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            if (noTone) services.AddSingleton<ISentimentAnalyzer>(new FailedProvider());
            if (noDraft) services.AddSingleton<IGenerativeAssistant>(new FailedProvider());
        }));
        using var customer = await Login();
        using var agent = await Login(Roles.SupportAgent, factory.CreateClient());
        var id = await Create(customer, "/api/tickets", new CreateTicket("Need help", TicketCategory.Other, "Help", null));
        var path = "/api/support/tickets/" + id;
        var version = await Version(agent, path);
        (await agent.PostAsJsonAsync(path + "/assign", new { version })).EnsureSuccessStatusCode();
        version = await Version(agent, path);
        var response = await agent.PostAsJsonAsync(path + "/analyze", new { version });
        Assert.DoesNotContain("private provider payload", await response.Content.ReadAsStringAsync());
        var analysis = await response.Content.ReadFromJsonAsync<AnalysisResult>();
        Assert.Equal(expected, analysis!.Outcome);
        Assert.Equal(noTone, analysis.Sentiment == null);
        Assert.Equal(noDraft, analysis.Generation == null);
        (await agent.PostAsJsonAsync(path + "/messages", new Reply(version, "Reviewed manually"))).EnsureSuccessStatusCode();
    }
}
