using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

public static class ShoppingCart
{
    public record QuantityInput(int Quantity);
    private record Line(int ProductId, string Name, int Quantity, decimal Price, int Stock)
    {
        public decimal Subtotal => Price * Quantity;
    }

    public static void MapShoppingCart(this WebApplication app)
    {
        var cart = app.MapGroup("/api/cart").RequireAuthorization(p => p.RequireRole("Customer"));
        cart.MapGet("/", (CommerceContext db, ClaimsPrincipal user) => View(db, Owner(user)));
        cart.MapPost("/items/{id:int}", (int id, QuantityInput input, CommerceContext db, ClaimsPrincipal user) =>
            Change(db, Owner(user), id, input.Quantity, true));
        cart.MapPut("/items/{id:int}", (int id, QuantityInput input, CommerceContext db, ClaimsPrincipal user) =>
            Change(db, Owner(user), id, input.Quantity, false));
        cart.MapDelete("/items/{id:int}", (int id, CommerceContext db, ClaimsPrincipal user) =>
            Change(db, Owner(user), id, null, false));
    }

    internal static int Owner(ClaimsPrincipal user) => int.Parse(user.FindFirstValue("sub")!);

    private static async Task<IResult> View(CommerceContext db, int owner)
    {
        var items = await db.CartItems.Where(x => x.AccountId == owner).OrderBy(x => x.ProductId)
            .Select(x => new Line(x.ProductId, x.Product.Name, x.Quantity, x.Product.Price, x.Product.Inventory.Available)).ToListAsync();
        return Results.Ok(new { items, total = items.Sum(x => x.Subtotal) });
    }

    internal static async Task LockOwner(CommerceContext db, int owner)
    {
        // Serialize writes for the same customer, including creation of their first cart.
        if (db.Database.IsSqlServer())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM Accounts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {owner}");
    }

    private static async Task<IResult> Change(CommerceContext db, int owner, int id, int? quantity, bool add)
    {
        if (quantity <= 0) return Results.Problem(statusCode: 400, detail: "Quantity must be positive.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await LockOwner(db, owner);
        var line = await db.CartItems.FindAsync(owner, id);
        if (line is null && !add) return Results.NotFound();
        if (quantity is null) db.Remove(line!);
        else
        {
            var product = await db.Products.FindAsync(id);
            if (product is null) return Results.NotFound();
            var next = (long)quantity.Value + (add ? line?.Quantity ?? 0 : 0);
            if (next > product.Stock) return Results.Problem(statusCode: 409, detail: "Quantity exceeds available stock.");
            if (line is null)
            {
                if (!await db.Carts.AnyAsync(x => x.AccountId == owner)) db.Carts.Add(new Cart { AccountId = owner });
                line = new CartItem { AccountId = owner, ProductId = id };
                db.CartItems.Add(line);
            }
            line.Quantity = (int)next;
        }
        await db.SaveChangesAsync();
        var result = await View(db, owner);
        await transaction.CommitAsync();
        return result;
    }
}
