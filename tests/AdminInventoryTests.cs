using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

public class AdminInventoryTests : CommerceTest
{
    protected void Authorize(string role)
    {
        var account = new Account { Id = 1, Email = "test@example.test", NormalizedEmail = "TEST@EXAMPLE.TEST", PasswordHash = "", Role = role };
        var session = JsonSerializer.SerializeToElement(app.Services.GetRequiredService<AccessTokens>().Issue(account));
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
    }

    [Fact]
    public async Task ChecksRolesAndMaintainsBounds()
    {
        const string url = "/api/admin/inventory";
        foreach (var expected in new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden })
        {
            Assert.Equal(expected, (await client.GetAsync(url)).StatusCode);
            Assert.Equal(expected, (await client.PostAsJsonAsync(url + "/1/adjust", new { delta = 1 })).StatusCode);
            Assert.Equal(expected, (await client.PutAsJsonAsync(url + "/1/threshold", new { reorderLevel = 1 })).StatusCode);
            Authorize("Customer");
        }
        Authorize("Admin");
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommerceContext>();
        db.Categories.Add(new Category { Id = 1, Name = "Office" });
        db.Products.Add(new Product { CategoryId = 1, Id = 1, Name = "Pad", Price = 1 });
        await db.SaveChangesAsync();
        async Task State(int available, string state)
        {
            var row = Assert.Single((await client.GetFromJsonAsync<AdminInventory.Row[]>(url))!);
            Assert.Equal((available, state), (row.Available, row.State));
        }
        Task<HttpResponseMessage> Adjust(int delta) => client.PostAsJsonAsync(url + "/1/adjust", new { delta });
        (await client.PutAsJsonAsync(url + "/1/threshold", new { reorderLevel = 2 })).EnsureSuccessStatusCode();
        await State(0, "Out");
        Assert.Equal(HttpStatusCode.Conflict, (await Adjust(int.MinValue)).StatusCode);
        (await Adjust(2)).EnsureSuccessStatusCode();
        await State(2, "Low");
        Assert.Equal(HttpStatusCode.Conflict, (await Adjust(int.MaxValue)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Adjust(0)).StatusCode);
        await State(2, "Low");
        (await Adjust(1)).EnsureSuccessStatusCode();
        await State(3, "Available");
        (await Adjust(-2)).EnsureSuccessStatusCode();
        await State(1, "Low");
    }
}
