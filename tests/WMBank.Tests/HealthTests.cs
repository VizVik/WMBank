using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WMBank.Tests;

public class HealthTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient client;

    public HealthTests(WebApplicationFactory<Program> factory)
    {
        client = factory.WithWebHostBuilder(host => host.UseEnvironment("Development")
            .UseSetting("ConnectionStrings:Default",
                "Host=127.0.0.1;Port=1;Database=offline;Username=test;Timeout=1"))
            .CreateClient();
    }

    [Fact]
    public async Task LivenessDoesNotRequirePostgres()
    {
        Assert.Equal("Healthy", await client.GetStringAsync("/api/health/live"));
    }

    [Fact]
    public async Task ReadinessFailsSafelyWithoutPostgres()
    {
        var response = await client.GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task UnknownRouteReturnsProblemDetails()
    {
        var response = await client.GetAsync("/api/missing");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
