using Microsoft.EntityFrameworkCore;

public static class AdminDashboard
{
    public static void MapAdminDashboard(this WebApplication app) =>
        app.MapGet("/api/admin/dashboard", Report).RequireAuthorization(p => p.RequireRole("Admin"));

    private static async Task<IResult> Report(CommerceContext db)
    {
        var approved = db.Orders.Where(o => o.Status != "Cancelled" && o.Payment.Status == "Approved");
        var sales = await approved.SumAsync(o => o.Payment.Amount);
        var statuses = await db.Orders.GroupBy(o => o.Status).OrderBy(g => g.Key)
            .Select(g => new { status = g.Key, count = g.Count() }).ToListAsync();
        var lines = from item in db.OrderItems
                    join order in approved on item.OrderId equals order.Id
                    join product in db.Products on item.ProductId equals product.Id
                    select new { item, product.Name };
        var productsSold = await lines.GroupBy(x => new { x.item.ProductId, x.Name })
            .OrderBy(g => g.Key.ProductId).Select(g => new { g.Key.ProductId, g.Key.Name,
                units = g.Sum(x => (long)x.item.Quantity), sales = g.Sum(x => x.item.UnitPrice * x.item.Quantity) }).ToListAsync();
        var alerts = await db.Products.Where(x => x.Inventory.Available <= x.Inventory.ReorderLevel)
            .OrderBy(x => x.Inventory.Available).ThenBy(x => x.Id)
            .Select(x => new { productId = x.Id, x.Name, x.Inventory.Available, x.Inventory.ReorderLevel,
                state = x.Inventory.Available == 0 ? "Out" : "Low" }).ToListAsync();
        return Results.Ok(new { sales, orders = statuses.Sum(x => x.count), products = await db.Products.CountAsync(),
            customers = await db.Accounts.CountAsync(a => a.Role == "Customer"), statuses, productsSold, alerts });
    }
}
