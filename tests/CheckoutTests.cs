using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public class CheckoutTests : CommerceTest
{
    private async Task Login()
    {
        var input = new { email = $"{Guid.NewGuid()}@example.test", password = Guid.NewGuid().ToString() };
        (await client.PostAsJsonAsync("/api/auth/register", input)).EnsureSuccessStatusCode();
        var result = await client.PostAsJsonAsync("/api/auth/login", input);
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString());
    }

    private Task<HttpResponseMessage> Place(string simulation = "approve", string address = "10 Market Street") =>
        client.PostAsJsonAsync("/api/orders", new { deliveryAddress = address, simulation, total = 0, accountId = -1, items = Array.Empty<int>() });

    [Fact]
    public async Task CheckoutAndCancellationAreAtomicAndCustomerOwned()
    {
        await Login();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommerceContext>();
        db.Categories.Add(new Category { Id = 1, Name = "Tools" });
        db.Products.AddRange(new Product { Id = 1, CategoryId = 1, Name = "Pen", Price = 2.75m, Inventory = new() { Available = 3 } },
            new Product { Id = 2, CategoryId = 1, Name = "Pad", Price = 1, Inventory = new() { Available = 1 } });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Task<int> Stock() => db.Inventory.Where(x => x.ProductId == 1).Select(x => x.Available).SingleAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Place()).StatusCode);
        foreach (var id in new[] { 1, 2 })
            (await client.PostAsJsonAsync($"/api/cart/items/{id}", new { quantity = id == 1 ? 2 : 1 })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await Place(address: " ")).StatusCode);
        await db.Inventory.Where(x => x.ProductId == 2).ExecuteUpdateAsync(u => u.SetProperty(x => x.Available, 0));
        Assert.Equal(HttpStatusCode.Conflict, (await Place()).StatusCode);
        Assert.Equal(3, await Stock());
        await db.Inventory.Where(x => x.ProductId == 2).ExecuteUpdateAsync(u => u.SetProperty(x => x.Available, 1));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Place("decline")).StatusCode);
        Assert.Equal(3, await Stock());
        Assert.Equal(2, await db.CartItems.CountAsync());
        Assert.False(await db.Orders.AnyAsync());
        Assert.False(await db.Payments.AnyAsync());
        // Force the payment insert to fail after checkout has already updated stock.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectPayment BEFORE INSERT ON Payments
            BEGIN SELECT RAISE(ABORT, 'test payment persistence failure'); END;
            """);
        var failure = await ProblemTests.ReadProblem(await Place(), HttpStatusCode.InternalServerError);
        Assert.Equal("Internal Server Error", failure.GetProperty("title").GetString());
        Assert.DoesNotContain("payment persistence failure", failure.ToString());
        Assert.DoesNotContain("Market Street", failure.ToString());
        Assert.DoesNotContain("DbUpdateException", failure.ToString());
        Assert.Equal(3, await Stock());
        Assert.Equal(2, await db.CartItems.CountAsync());
        Assert.False(await db.Orders.AnyAsync());
        Assert.False(await db.Payments.AnyAsync());
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectPayment");
        var receipt = await Place();
        Assert.Equal(HttpStatusCode.Created, receipt.StatusCode);
        var path = receipt.Headers.Location!.ToString();
        Assert.Equal(6.50m, await db.Payments.Select(x => x.Amount).SingleAsync());
        Assert.False(await db.CartItems.AnyAsync());
        Assert.Equal(1, await Stock());
        await db.Products.Where(x => x.Id == 1).ExecuteUpdateAsync(u => u.SetProperty(x => x.Price, 9));
        var detail = await client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal(6.50m, detail.GetProperty("total").GetDecimal());
        Assert.Contains(detail.GetProperty("items").EnumerateArray(), x => x.GetProperty("unitPrice").GetDecimal() == 2.75m);
        var owner = client.DefaultRequestHeaders.Authorization;
        await Login();
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/api/orders")).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(path + "/cancel", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = owner;
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(path + "/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(path + "/cancel", null)).StatusCode);
        Assert.Equal(3, await Stock());
        Assert.Equal("Reversed", await db.Payments.Select(x => x.Status).SingleAsync());
    }
}
