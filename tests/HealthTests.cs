using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

public class HealthTests(WebApplicationFactory<Program> app) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task LivenessReportsOnline()
    {
        using var client = app.CreateClient();
        var response = await client.GetFromJsonAsync<Dictionary<string, string>>("/api/health");
        Assert.Equal("online", response?["status"]);
    }

    [Fact]
    public async Task MissingDatabaseReportsUnavailable()
    {
        using var isolated = app.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Commerce", ""));
        using var client = isolated.CreateClient();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/ready")).StatusCode);
    }
}
