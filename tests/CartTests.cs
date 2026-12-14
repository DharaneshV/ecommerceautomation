using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

public class CartTests : CommerceTest
{
    private async Task SignIn(string email)
    {
        var credentials = new { email, password = Guid.NewGuid().ToString() };
        (await client.PostAsJsonAsync("/api/auth/register", credentials)).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        var data = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", data.GetProperty("accessToken").GetString());
    }

    [Fact]
    public async Task ValidatesQuantitiesAndKeepsEachCustomersCartSeparate()
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommerceContext>();
        db.Categories.Add(new Category { Id = 1, Name = "Office" });
        db.Products.AddRange(new Product { Id = 1, Name = "Pen", Price = 2.15m, Inventory = new() { Available = 3 }, CategoryId = 1 },
            new Product { Id = 2, Name = "Paper", Price = 1, Inventory = new() { Available = 0 }, CategoryId = 1 });
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/cart")).StatusCode);
        await SignIn("first@example.test");
        var first = client.DefaultRequestHeaders.Authorization;
        const string path = "/api/cart/items/1";
        foreach (var quantity in new[] { -1, 0 })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, new { quantity })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/cart/items/99", new { quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/cart/items/2", new { quantity = 1 })).StatusCode);
        foreach (var quantity in new[] { 1, 2 }) (await client.PostAsJsonAsync(path, new { quantity })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, new { quantity = int.MaxValue })).StatusCode);
        var conflict = await ProblemTests.ReadProblem(await client.PutAsJsonAsync(path, new { quantity = 4 }), HttpStatusCode.Conflict);
        Assert.Contains("stock", conflict.GetProperty("detail").GetString());
        var cart = await client.GetFromJsonAsync<JsonElement>("/api/cart");
        Assert.Equal(6.45m, cart.GetProperty("total").GetDecimal());
        var line = Assert.Single(cart.GetProperty("items").EnumerateArray());
        Assert.Equal(3, line.GetProperty("quantity").GetInt32());
        Assert.Equal(6.45m, line.GetProperty("subtotal").GetDecimal());
        await SignIn("second@example.test");
        Assert.Equal(0, (await client.GetFromJsonAsync<JsonElement>("/api/cart")).GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(path, new { quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization = first;
        (await client.PutAsJsonAsync(path, new { quantity = 1 })).EnsureSuccessStatusCode();
        Assert.Equal(2.15m, (await client.GetFromJsonAsync<JsonElement>("/api/cart")).GetProperty("total").GetDecimal());
        (await client.DeleteAsync(path)).EnsureSuccessStatusCode();
        Assert.Equal(0, (await client.GetFromJsonAsync<JsonElement>("/api/cart")).GetProperty("total").GetDecimal());
    }
}
