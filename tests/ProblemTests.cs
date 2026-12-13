using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

public class ProblemTests : CommerceTest
{
    internal static async Task<JsonElement> ReadProblem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("requestId").GetString()));
        return problem;
    }

    [Fact]
    public async Task InvalidInputsAndMissingResourcesHaveRequestReferences()
    {
        var invalid = await ReadProblem(await client.GetAsync("/api/browse?page=0"), HttpStatusCode.BadRequest);
        Assert.Contains("page", invalid.GetProperty("detail").GetString());
        await ReadProblem(await client.GetAsync("/api/browse?page=invalid"), HttpStatusCode.BadRequest);
        await ReadProblem(await client.GetAsync("/api/products/99"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task InvalidBearerIsRejectedAndUnconfiguredOriginIsNotGrantedAccess()
    {
        client.DefaultRequestHeaders.Authorization = new("Bearer", "invalid-test-fixture");
        client.DefaultRequestHeaders.Add("Origin", "https://fixture.example");
        var response = await client.GetAsync("/api/admin/dashboard");
        await ReadProblem(response, HttpStatusCode.Unauthorized);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer" && header.Parameter == null);
    }
}
