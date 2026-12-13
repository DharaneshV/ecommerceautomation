using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

public static class Checkout
{
    public record Input(string? DeliveryAddress, string? Simulation);

    public static void MapOrders(this WebApplication app)
    {
        var orders = app.MapGroup("/api/orders").RequireAuthorization(p => p.RequireRole("Customer"));
        orders.MapPost("/", Place);
        orders.MapGet("/", (CommerceContext db, ClaimsPrincipal user) => db.Orders.AsNoTracking()
            .Where(x => x.AccountId == ShoppingCart.Owner(user)).OrderByDescending(x => x.Id)
            .Select(x => new { x.Id, x.Status, x.Total, x.CreatedUtc, PaymentStatus = x.Payment.Status }).ToListAsync());
        orders.MapGet("/{id:int}", async (CommerceContext db, ClaimsPrincipal user, int id) =>
        {
            var order = await db.Orders.AsNoTracking().Include(x => x.Items).Include(x => x.Payment)
                .SingleOrDefaultAsync(x => x.AccountId == ShoppingCart.Owner(user) && x.Id == id);
            return order is null ? Results.NotFound() : Results.Ok(order);
        });
        orders.MapPost("/{id:int}/cancel", Cancel);
    }

    private static async Task<IResult> Place(CommerceContext db, ClaimsPrincipal user, Input input)
    {
        var address = input.DeliveryAddress?.Trim();
        if (address is not { Length: >= 8 and <= 300 } || input.Simulation is not ("approve" or "decline"))
            return Results.Problem(statusCode: 400, detail: "Enter an address of 8 to 300 characters and choose a simulation outcome.");
        var owner = ShoppingCart.Owner(user);
        await using var tx = await db.Database.BeginTransactionAsync();
        await ShoppingCart.LockOwner(db, owner);
        var cart = await db.CartItems.Where(x => x.AccountId == owner).OrderBy(x => x.ProductId).ToListAsync();
        if (cart.Count == 0) return Results.Problem(statusCode: 400, detail: "Your cart is empty.");
        var order = new Order { AccountId = owner, DeliveryAddress = address, CreatedUtc = DateTime.UtcNow };
        foreach (var line in cart)
        {
            if (line.Quantity <= 0) return Results.Problem(statusCode: 400, detail: "Invalid cart quantity.");
            var product = db.Products.Where(x => x.Id == line.ProductId);
            var changed = await db.Inventory.Where(x => x.ProductId == line.ProductId && x.Available >= line.Quantity)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Available, x => x.Available - line.Quantity).SetProperty(x => x.UpdatedUtc, DateTime.UtcNow));
            if (changed != 1) return Results.Problem(statusCode: 409, detail: "Insufficient stock. Review your cart.");
            var snapshot = await product.Select(x => new { x.Name, x.Price }).SingleAsync();
            order.Items.Add(new OrderItem { ProductId = line.ProductId, Name = snapshot.Name,
                Quantity = line.Quantity, UnitPrice = snapshot.Price });
            order.Total += snapshot.Price * line.Quantity;
        }
        if (input.Simulation == "decline") return Results.Problem(statusCode: 422, detail: "Simulated payment declined.");
        order.Payment.Amount = order.Total;
        db.Orders.Add(order);
        db.CartItems.RemoveRange(cart);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Results.Created($"/api/orders/{order.Id}", new { order.Id, order.Total, order.Status });
    }

    private static async Task<IResult> Cancel(CommerceContext db, ClaimsPrincipal user, int id)
    {
        var owner = ShoppingCart.Owner(user);
        await using var tx = await db.Database.BeginTransactionAsync();
        await ShoppingCart.LockOwner(db, owner);
        var owned = db.Orders.Where(x => x.Id == id && x.AccountId == owner);
        if (!await owned.AnyAsync()) return Results.NotFound();
        var changed = await owned.Where(x => x.Status == "Placed" && x.Payment.Status == "Approved")
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, "Cancelled"));
        if (changed == 0) return Results.Problem(statusCode: 409, detail: "Only placed orders with an approved payment can be cancelled.");
        var items = await db.OrderItems.Where(x => x.OrderId == id).OrderBy(x => x.ProductId).ToListAsync();
        foreach (var item in items)
            if (await db.Inventory.Where(x => x.ProductId == item.ProductId && x.Available <= int.MaxValue - item.Quantity)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Available, x => x.Available + item.Quantity).SetProperty(x => x.UpdatedUtc, DateTime.UtcNow)) != 1)
                return Results.Problem(statusCode: 409, detail: "Restocking exceeds inventory capacity.");
        await db.Payments.Where(x => x.OrderId == id).ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, "Reversed"));
        await tx.CommitAsync();
        return Results.NoContent();
    }
}
