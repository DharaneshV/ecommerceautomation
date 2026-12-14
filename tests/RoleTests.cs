using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

public sealed class RoleTests : CommerceTest
{
    [Theory]
    [InlineData("categories")]
    [InlineData("products")]
    public async Task OnlyAdminsCanMutateCatalog(string resource)
    {
        async Task Check(HttpStatusCode expected)
        {
            var body = new { name = "Item", price = 1, categoryId = 1 };
            var path = "/api/" + resource;
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
            await ProblemTests.ReadProblem(await client.PostAsJsonAsync(path, body), expected);
            Assert.Equal(expected, (await client.PutAsJsonAsync(path + "/1", body)).StatusCode);
            Assert.Equal(expected, (await client.DeleteAsync(path + "/1")).StatusCode);
        }

        await Check(HttpStatusCode.Unauthorized);
        var input = new { email = "shopper@example.test", password = Guid.NewGuid().ToString() };
        (await client.PostAsJsonAsync("/api/auth/register", input)).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", input);
        var session = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        await Check(HttpStatusCode.Forbidden);
    }
}
