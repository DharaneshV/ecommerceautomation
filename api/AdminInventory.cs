using Microsoft.EntityFrameworkCore;

public static class AdminInventory
{
    public record Adjustment(int Delta);
    public record Threshold(int ReorderLevel);
    public record Row(int ProductId, string Name, int Available, int ReorderLevel, DateTime UpdatedUtc, string State);

    public static IQueryable<Row> Rows(CommerceContext db) =>
        db.Products.Select(p => new Row(p.Id, p.Name, p.Inventory.Available, p.Inventory.ReorderLevel,
            p.Inventory.UpdatedUtc, p.Inventory.Available == 0 ? "Out" :
            p.Inventory.Available <= p.Inventory.ReorderLevel ? "Low" : "Available"));

    public static void MapAdminInventory(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/inventory").RequireAuthorization(p => p.RequireRole("Admin"));
        group.MapGet("/", (CommerceContext db) => Rows(db).ToListAsync());
        group.MapPost("/{id:int}/adjust", async (int id, Adjustment input, CommerceContext db) =>
        {
            if (input.Delta == 0) return Results.Problem(statusCode: 400, detail: "Enter a nonzero adjustment.");
            var item = db.Inventory.Where(x => x.ProductId == id);
            var count = await item.Where(x => (long)x.Available + input.Delta >= 0 &&
                (long)x.Available + input.Delta <= int.MaxValue)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Available, x => x.Available + input.Delta)
                    .SetProperty(x => x.UpdatedUtc, DateTime.UtcNow));
            if (count == 1) return Results.NoContent();
            return await item.AnyAsync() ? Results.Problem(statusCode: 409, detail: "Adjustment exceeds available stock or capacity.") : Results.NotFound();
        });
        group.MapPut("/{id:int}/threshold", async (int id, Threshold input, CommerceContext db) =>
        {
            if (input.ReorderLevel < 0) return Results.Problem(statusCode: 400, detail: "Reorder level must be nonnegative.");
            var count = await db.Inventory.Where(x => x.ProductId == id)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.ReorderLevel, input.ReorderLevel)
                    .SetProperty(x => x.UpdatedUtc, DateTime.UtcNow));
            return count == 1 ? Results.NoContent() : Results.NotFound();
        });
    }
}
