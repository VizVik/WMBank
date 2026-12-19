using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Models;
using static System.Net.HttpStatusCode;

namespace WMBank.Tests;

public class BankingTests(AuthDatabase fixture) : IClassFixture<AuthDatabase>
{
    private const string Apps = "/api/applications";
    private const string Inbox = "/api/notifications";
    private static readonly byte[] Proof = "%PDF-1.4 synthetic proof"u8.ToArray();
    private static readonly object Fields = new { purpose = "Study", occupation = "Student" };

    private static async Task Token(HttpClient client)
    {
        var csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/auth/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf!.Token);
    }

    private async Task<HttpClient> SignIn(string? staff = null)
    {
        var client = fixture.Factory.CreateClient();
        await Token(client);
        var email = (staff ?? Guid.NewGuid().ToString("N")) + "@example.test";
        if (staff == null)
            (await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Synthetic", email, fixture.Password))).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, fixture.Password))).EnsureSuccessStatusCode();
        await Token(client);
        return client;
    }

    private static async Task<string> Draft(HttpClient customer)
    {
        var response = await customer.PostAsJsonAsync(Apps, new NewDraft(1));
        Assert.Equal(Created, response.StatusCode);
        return response.Headers.Location!.AbsolutePath;
    }

    private static Task<JsonElement> Get(HttpClient client, string path) => client.GetFromJsonAsync<JsonElement>(path);

    private static async Task<Guid> Version(HttpClient client, string path) =>
        (await Get(client, path)).GetProperty("version").GetGuid();

    private static async Task<HttpStatusCode> Act(HttpClient actor, string path, string action,
        string? reason = null, Guid? version = null)
    {
        var payload = new { version = version ?? await Version(actor, path), reason };
        return (await actor.PostAsJsonAsync(path + "/" + action, payload)).StatusCode;
    }

    private static async Task<HttpStatusCode> Upload(HttpClient client, string path, string type = "IdentityProof",
        string name = "demo.pdf", byte[]? content = null, Guid? version = null)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent((version ?? await Version(client, path)).ToString()), "version");
        var file = new ByteArrayContent(content ?? Proof);
        file.Headers.ContentType = new("application/pdf");
        form.Add(file, "file", name);
        return (await client.PostAsync(path + "/documents/" + type, form)).StatusCode;
    }

    private static async Task CompleteProfile(HttpClient client)
    {
        var profile = new ProfileUpdate("Demo", "5550101000", "Demo Road", "Sample", "12345");
        (await client.PutAsJsonAsync("/api/profile", profile)).EnsureSuccessStatusCode();
    }

    private static async Task<HttpStatusCode> Edit(HttpClient customer, string path, object fields)
    {
        var version = await Version(customer, path);
        return (await customer.PutAsJsonAsync(path, new { version, fields })).StatusCode;
    }

    private static async Task<string> Submit(HttpClient customer)
    {
        await CompleteProfile(customer);
        var path = await Draft(customer);
        Assert.Equal(NoContent, await Edit(customer, path, Fields));
        Assert.Equal(NoContent, await Upload(customer, path));
        Assert.Equal(NoContent, await Upload(customer, path, "AddressProof"));
        Assert.Equal(NoContent, await Act(customer, path, "submit"));
        return path;
    }

    private static string OfficerPath(string path) => path.Replace("/api/", "/api/officer/");

    [Fact]
    public async Task CatalogExcludesInactiveProducts()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var retired = new BankingProduct { Name = "Inactive", Description = "Test", IsActive = false };
        db.Products.Add(retired);
        await db.SaveChangesAsync();
        using var customer = await SignIn();
        Assert.Equal(3, (await Get(customer, "/api/products")).GetArrayLength());
        Assert.Equal(NotFound, (await customer.PostAsJsonAsync(Apps, new NewDraft(retired.Id))).StatusCode);
    }

    [Fact]
    public async Task CardAndLoanEnforceProductSpecificFieldsAndMultipartCsrf()
    {
        using var customer = await SignIn();
        await CompleteProfile(customer);
        foreach (var productId in new[] { 2, 3 })
        {
            var response = await customer.PostAsJsonAsync(Apps, new NewDraft(productId));
            Assert.Equal(Created, response.StatusCode);
            var path = response.Headers.Location!.AbsolutePath;
            customer.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            Assert.Equal(BadRequest, await Upload(customer, path));
            await Token(customer);
            Assert.Equal(NoContent, await Upload(customer, path));
            Assert.Equal(NoContent, await Upload(customer, path, "AddressProof"));
            Assert.Equal(BadRequest, await Edit(customer, path, new { amount = 12.345m }));
            Assert.Equal(BadRequest, await Edit(customer, path, new { tenureMonths = 61 }));
            Assert.Equal(NoContent, await Edit(customer, path, new { amount = 5000m }));
            Assert.Equal(BadRequest, await Act(customer, path, "submit"));
            object fields = productId == 2
                ? new { amount = 2000.50m, employmentType = "Student" }
                : new { amount = 5000m, purpose = "Study", tenureMonths = 12 };
            Assert.Equal(NoContent, await Edit(customer, path, fields));
            Assert.Equal(NoContent, await Act(customer, path, "submit"));
        }
    }

    [Fact]
    public async Task IncompleteOrInvalidDraftCannotSubmit()
    {
        using var customer = await SignIn();
        var path = await Draft(customer);
        Assert.Equal(BadRequest, await Act(customer, path, "submit"));
        await CompleteProfile(customer);
        Assert.Equal(BadRequest, await Edit(customer, path, new { amount = -5 }));
        Assert.Equal(BadRequest, await Act(customer, path, "submit"));
        Assert.Equal(NoContent, await Edit(customer, path, Fields));
        Assert.Equal(BadRequest, await Act(customer, path, "submit"));
        Assert.Equal(Forbidden, (await customer.PostAsJsonAsync(OfficerPath(path) + "/review", new { })).StatusCode);
    }

    [Fact]
    public async Task UploadValidationAndStaleReplacementPreserveOriginal()
    {
        using var customer = await SignIn();
        var path = await Draft(customer);
        var oldVersion = await Version(customer, path);
        Assert.Equal(BadRequest, await Upload(customer, path, name: "bad.exe"));
        Assert.Equal(BadRequest, await Upload(customer, path, content: "invalid file"u8.ToArray()));
        Assert.Equal(RequestEntityTooLarge, await Upload(customer, path, content: new byte[5242881]));
        Assert.Equal(NoContent, await Upload(customer, path, name: "../demo.pdf"));
        var files = Directory.GetFiles(fixture.Storage).Length;
        Assert.Equal(Conflict, await Upload(customer, path, version: oldVersion));
        Assert.Equal(files, Directory.GetFiles(fixture.Storage).Length);
        var doc = (await Get(customer, path)).GetProperty("documents")[0];
        Assert.Equal("IdentityProof.pdf", doc.GetProperty("fileName").GetString());
        Assert.Equal(Proof, await customer.GetByteArrayAsync(path + "/documents/" + doc.GetProperty("id")));
    }

    [Fact]
    public async Task CrossCustomerAndSupportRestrictions()
    {
        using var customer = await SignIn();
        using var stranger = await SignIn();
        using var agent = await SignIn(Roles.SupportAgent);
        var path = await Submit(customer);
        var download = path + "/documents/" + (await Get(customer, path)).GetProperty("documents")[0].GetProperty("id");
        Assert.Equal(NotFound, (await stranger.GetAsync(path)).StatusCode);
        Assert.Equal(NotFound, (await stranger.GetAsync(download)).StatusCode);
        Assert.Equal(Forbidden, (await agent.GetAsync(download)).StatusCode);
        Assert.Equal(Forbidden, (await agent.PostAsJsonAsync(OfficerPath(path) + "/approve", new { })).StatusCode);
        var notice = (await Get(customer, Inbox))[0].GetProperty("id");
        Assert.Equal(0, (await Get(stranger, Inbox)).GetArrayLength());
        Assert.Equal(NotFound, (await stranger.PostAsync($"{Inbox}/{notice}/read", null)).StatusCode);
        Assert.Equal(NoContent, (await customer.PostAsync($"{Inbox}/{notice}/read", null)).StatusCode);
        Assert.Equal(0, (await Get(customer, Inbox + "/unread-count")).GetInt32());
    }

    [Fact]
    public async Task CorrectionsRequireReplacementAndApprovalRequiresVerification()
    {
        using var customer = await SignIn();
        using var officer = await SignIn(Roles.BankingOfficer);
        var path = await Submit(customer);
        var queue = OfficerPath(path);
        Assert.Equal(Conflict, await Upload(customer, path));
        Assert.Equal(Conflict, await Act(customer, path, "submit"));
        Assert.Equal(Conflict, await Act(officer, queue, "approve"));
        Assert.Equal(NoContent, await Act(officer, queue, "review"));
        Assert.Equal(BadRequest, await Act(officer, queue, "approve"));
        var documents = (await Get(officer, queue)).GetProperty("documents");
        foreach (var doc in documents.EnumerateArray())
        {
            var action = doc.GetProperty("documentType").GetString() == "IdentityProof" ? "reject" : "verify";
            Assert.Equal(NoContent, await Act(officer, queue, $"documents/{doc.GetProperty("id")}/{action}", "Unreadable"));
        }
        Assert.Equal(BadRequest, await Act(officer, queue, "approve"));
        Assert.Equal(BadRequest, await Act(officer, queue, "correction"));
        Assert.Equal(NoContent, await Act(officer, queue, "correction", "Replace identity proof"));
        Assert.Equal(BadRequest, await Act(customer, path, "submit"));
        Assert.Equal(NoContent, await Upload(customer, path));
        Assert.Equal(NoContent, await Upload(customer, path, "AddressProof"));
        Assert.Equal(NoContent, await Act(customer, path, "submit"));
        Assert.Equal(NoContent, await Act(officer, queue, "review"));
        var stale = await Version(officer, queue);
        foreach (var doc in (await Get(officer, queue)).GetProperty("documents").EnumerateArray())
        {
            Assert.Equal("Pending", doc.GetProperty("verificationStatus").GetString());
            Assert.Equal(NoContent, await Act(officer, queue, $"documents/{doc.GetProperty("id")}/verify"));
        }
        Assert.Equal(Conflict, await Act(officer, queue, "approve", version: stale));
        Assert.Equal(NoContent, await Act(officer, queue, "approve"));
        Assert.Equal(Conflict, await Act(officer, queue, "approve"));
        Assert.Equal(Conflict, await Edit(customer, path, Fields));
        Assert.Equal(7, (await Get(customer, path)).GetProperty("history").GetArrayLength());
        var notices = await Get(customer, Inbox);
        Assert.Equal(4, notices.GetArrayLength());
        Assert.Equal("Approved", notices[0].GetProperty("notificationType").GetString());
    }

    [Fact]
    public async Task ConcurrentRejectionsCommitOnce()
    {
        using var customer = await SignIn();
        using var officer = await SignIn(Roles.BankingOfficer);
        var path = await Submit(customer);
        var queue = OfficerPath(path);
        Assert.Equal(NoContent, await Act(officer, queue, "review"));
        Assert.Equal(BadRequest, await Act(officer, queue, "reject"));
        var version = await Version(officer, queue);
        var results = await Task.WhenAll(Act(officer, queue, "reject", "Reason A", version),
            Act(officer, queue, "reject", "Reason B", version));
        Assert.Contains(NoContent, results);
        Assert.Contains(Conflict, results);
        Assert.Equal(4, (await Get(customer, path)).GetProperty("history").GetArrayLength());
        Assert.Equal(2, (await Get(customer, Inbox)).GetArrayLength());
        Assert.Equal("Rejected", (await Get(customer, Inbox))[0].GetProperty("notificationType").GetString());
    }
}
