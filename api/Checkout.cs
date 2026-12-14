using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

public static class Checkout
{
    public record Input(string? DeliveryAddress, string? Simulation);

    public static void MapOrders(this WebApplication app)
    {
        var orders = app.MapGroup("/api/orders").RequireAuthorization(p => p.RequireRole("Customer"));
        orders.MapPost("/", Place);
        orders.MapGet("/", (CommerceContext db, ClaimsPrincipal user) =>
            List(db.Orders.Where(x => x.AccountId == ShoppingCart.Owner(user))));
        orders.MapGet("/{id:int}", (CommerceContext db, ClaimsPrincipal user, int id) =>
            Detail(db.Orders.Where(x => x.AccountId == ShoppingCart.Owner(user)), id));
        orders.MapPost("/{id:int}/cancel", (CommerceContext db, ClaimsPrincipal user, int id) =>
            Cancel(db, ShoppingCart.Owner(user), id));

        var admin = app.MapGroup("/api/admin/orders").RequireAuthorization(p => p.RequireRole("Admin"));
        admin.MapGet("/", (CommerceContext db) => List(db.Orders));
        admin.MapGet("/{id:int}", (CommerceContext db, int id) => Detail(db.Orders, id));
        admin.MapPost("/{id:int}/cancel", async (CommerceContext db, int id) =>
        {
            var owner = await db.Orders.Where(o => o.Id == id).Select(o => (int?)o.AccountId).SingleOrDefaultAsync();
            return owner.HasValue ? await Cancel(db, owner.Value, id) : Results.NotFound();
        });
    }

    private static async Task<IResult> List(IQueryable<Order> orders) => Results.Ok(await orders
        .OrderByDescending(x => x.Id)
        .Select(x => new { x.Id, x.Status, x.Total, x.CreatedUtc, PaymentStatus = x.Payment.Status }).ToListAsync());

    private static async Task<IResult> Detail(IQueryable<Order> orders, int id)
    {
        var order = await orders.AsNoTracking().Include(x => x.Items).Include(x => x.Payment)
            .SingleOrDefaultAsync(x => x.Id == id);
        return order is null ? Results.NotFound() : Results.Ok(order);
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

    private static async Task<IResult> Cancel(CommerceContext db, int owner, int id)
    {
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
