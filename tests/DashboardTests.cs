using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

public class DashboardTests : CommerceTest
{
    [Fact]
    public async Task ReportsExactPaidSalesAndAllOrderStatuses()
    {
        const string url = "/api/admin/dashboard";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommerceContext>();
        var customer = new Account { Id = 1, Email = "one@example.test", NormalizedEmail = "ONE", PasswordHash = "" };
        var admin = new Account { Id = 2, Email = "two@example.test", NormalizedEmail = "TWO", PasswordHash = "", Role = "Admin" };
        void Login(Account a) => client.DefaultRequestHeaders.Authorization = new("Bearer",
            JsonSerializer.SerializeToElement(app.Services.GetRequiredService<AccessTokens>().Issue(a)).GetProperty("accessToken").GetString());
        Login(customer);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
        db.Accounts.AddRange(customer, admin);
        db.Categories.Add(new Category { Id = 1, Name = "Test" });
        db.Products.AddRange(new Product { Id = 1, CategoryId = 1, Price = 25, Name = "Widget",
            Inventory = new() { Available = 2, ReorderLevel = 2 } }, new Product { Id = 2, CategoryId = 1, Price = 3, Name = "Empty" });
        foreach (var cancelled in new[] { false, true })
        {
            var order = new Order { AccountId = 1, DeliveryAddress = "Test Street", Total = 7.5m,
                Status = cancelled ? "Cancelled" : "Placed", Payment = new() { Amount = 7.5m, Status = cancelled ? "Reversed" : "Approved" } };
            order.Items.Add(new OrderItem { ProductId = 1, Name = "Widget", Quantity = 3, UnitPrice = 2.5m });
            db.Orders.Add(order);
        }
        await db.SaveChangesAsync();
        Login(admin);
        var report = await client.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(7.5m, report.GetProperty("sales").GetDecimal());
        Assert.Equal(2, report.GetProperty("orders").GetInt32());
        Assert.Equal(2, report.GetProperty("products").GetInt32());
        Assert.Equal(1, report.GetProperty("customers").GetInt32());
        Assert.Equal(new[] { "Cancelled", "Placed" }, report.GetProperty("statuses").EnumerateArray().Select(x => x.GetProperty("status").GetString()));
        Assert.All(report.GetProperty("statuses").EnumerateArray(), x => Assert.Equal(1, x.GetProperty("count").GetInt32()));
        var product = Assert.Single(report.GetProperty("productsSold").EnumerateArray());
        Assert.Equal(3, product.GetProperty("units").GetInt32());
        Assert.Equal(7.5m, product.GetProperty("sales").GetDecimal());
        Assert.Equal(new[] { "Out", "Low" }, report.GetProperty("alerts").EnumerateArray().Select(x => x.GetProperty("state").GetString()));
    }
}
