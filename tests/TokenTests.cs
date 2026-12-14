using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

public sealed class TokenTests : CommerceTest
{
    [Fact]
    public async Task LoginIssuesUsableTokenAndRejectsWrongPassword()
    {
        var input = new { email = "user@example.test", password = Guid.NewGuid().ToString() };
        (await client.PostAsJsonAsync("/api/auth/register", input)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login",
            new { input.email, password = Guid.NewGuid().ToString() })).StatusCode);
        var login = await client.PostAsJsonAsync("/api/auth/login", input);
        var result = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", result.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.InRange(result.GetProperty("expiresAt").GetDateTimeOffset(), DateTimeOffset.UtcNow.AddMinutes(29), DateTimeOffset.UtcNow.AddMinutes(31));
    }

    [Fact]
    public async Task ExpiredTokenFromSameIssuerAndKeyIsRejected()
    {
        var issuer = new AccessTokens(app.Services.GetRequiredService<SymmetricSecurityKey>(), new PastClock());
        var result = JsonSerializer.SerializeToElement(issuer.Issue(new Account { Id = 1, Email = "", NormalizedEmail = "", PasswordHash = "" }));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", result.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    private sealed class PastClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow.AddHours(-1);
    }
}
