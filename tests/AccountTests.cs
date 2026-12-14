using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

public sealed class AccountTests : CommerceTest
{
    [Fact]
    public async Task RegistrationHashesPasswordAndAlwaysCreatesCustomer()
    {
        var password = Guid.NewGuid().ToString();
        var input = new { email = "Person@example.test", password, role = "Admin" };
        var response = await client.PostAsJsonAsync("/api/auth/register", input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var scope = app.Services.CreateScope();
        var account = scope.ServiceProvider.GetRequiredService<CommerceContext>().Accounts.Single();
        Assert.Equal("Customer", account.Role);
        Assert.NotEqual(password, account.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<Account>()
            .VerifyHashedPassword(account, account.PasswordHash, password));
        Assert.DoesNotContain(account.PasswordHash, await response.Content.ReadAsStringAsync());
        response = await client.PostAsJsonAsync("/api/auth/register", new { email = "person@example.test", password });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
