using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

public class AdminOrdersTests : CommerceTest
{
    [Fact]
    public async Task AdministrationRequiresAdminAndUsesExistingOnceOnlyCancellation()
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommerceContext>();
        var customer = new Account { Id = 1, Email = "customer@example.test", NormalizedEmail = "CUSTOMER", PasswordHash = "" };
        db.Accounts.Add(customer);
        db.Categories.Add(new Category { Id = 1, Name = "Stationery" });
        db.Products.Add(new Product { Id = 1, CategoryId = 1, Name = "Pad", Price = 2 });
        var order = new Order { AccountId = 1, DeliveryAddress = "Demo address", Total = 2, Payment = new() { Amount = 2 } };
        order.Items.Add(new OrderItem { ProductId = 1, Quantity = 1, UnitPrice = 2, Name = "Pad" });
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        void Login(string role)
        {
            customer.Role = role;
            var session = JsonSerializer.SerializeToElement(app.Services.GetRequiredService<AccessTokens>().Issue(customer));
            client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        }
        const string list = "/api/admin/orders";
        var detail = list + "/" + order.Id;
        foreach (var status in new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden })
        {
            Assert.Equal(status, (await client.GetAsync(list)).StatusCode);
            Assert.Equal(status, (await client.GetAsync(detail)).StatusCode);
            Assert.Equal(status, (await client.PostAsync(detail + "/cancel", null)).StatusCode);
            Login("Customer");
        }
        Login("Admin");
        Assert.Single((await client.GetFromJsonAsync<JsonElement>(list)).EnumerateArray());
        Assert.Equal("Placed", (await client.GetFromJsonAsync<JsonElement>(detail)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(detail + "/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(detail + "/cancel", null)).StatusCode);
        Assert.Equal(1, db.Inventory.Single().Available);
        Assert.Equal("Reversed", db.Payments.Single().Status);
    }
}
