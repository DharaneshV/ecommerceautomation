using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

public record CategoryInput(string? Name);
public record ProductInput(string? Name, decimal Price, int CategoryId);

public static class Catalog
{
    public static void MapCatalog(this WebApplication app)
    {
        var categories = app.MapGroup("/api/categories");
        categories.MapGet("/", (CommerceContext db) => db.Categories.AsNoTracking().OrderBy(x => x.Name).ToListAsync());
        categories.MapGet("/{id:int}", async (int id, CommerceContext db) =>
            await db.Categories.FindAsync(id) is Category item ? Results.Ok(item) : Results.NotFound());
        categories.MapPost("/", (CategoryInput input, CommerceContext db) => SaveCategory(null, input, db)).RequireAuthorization(policy => policy.RequireRole("Admin"));
        categories.MapPut("/{id:int}", (int id, CategoryInput input, CommerceContext db) => SaveCategory(id, input, db)).RequireAuthorization(policy => policy.RequireRole("Admin"));
        categories.MapDelete("/{id:int}", async (int id, CommerceContext db) =>
        {
            if (await db.Categories.FindAsync(id) is not Category item) return Results.NotFound();
            if (await db.Products.AnyAsync(x => x.CategoryId == id)) return InUse();
            db.Remove(item);
            return await Commit(db, Results.NoContent());
        }).RequireAuthorization(policy => policy.RequireRole("Admin"));

        var products = app.MapGroup("/api/products");
        products.MapGet("/", (CommerceContext db) => db.Products.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync());
        products.MapGet("/{id:int}", async (int id, CommerceContext db) =>
            await db.Products.FindAsync(id) is Product item ? Results.Ok(item) : Results.NotFound());
        products.MapPost("/", (ProductInput input, CommerceContext db) => SaveProduct(null, input, db)).RequireAuthorization(policy => policy.RequireRole("Admin"));
        products.MapPut("/{id:int}", (int id, ProductInput input, CommerceContext db) => SaveProduct(id, input, db)).RequireAuthorization(policy => policy.RequireRole("Admin"));
        products.MapDelete("/{id:int}", async (int id, CommerceContext db) =>
        {
            if (await db.Products.FindAsync(id) is not Product item) return Results.NotFound();
            db.Remove(item);
            return await Commit(db, Results.NoContent());
        }).RequireAuthorization(policy => policy.RequireRole("Admin"));
    }

    private static async Task<IResult> SaveCategory(int? id, CategoryInput input, CommerceContext db)
    {
        var name = input.Name?.Trim();
        if (name is not { Length: > 0 and <= 100 }) return InvalidName();
        var item = id.HasValue ? await db.Categories.FindAsync(id.Value) : new Category { Name = name };
        if (item is null) return Results.NotFound();
        if (await db.Categories.AnyAsync(x => x.Name == name && x.Id != item.Id)) return Duplicate();
        item.Name = name;
        if (!id.HasValue) db.Add(item);
        var error = await Persist(db);
        return error ?? (id.HasValue ? Results.Ok(item) : Results.Created($"/api/categories/{item.Id}", item));
    }

    private static async Task<IResult> SaveProduct(int? id, ProductInput input, CommerceContext db)
    {
        var name = input.Name?.Trim();
        if (name is not { Length: > 0 and <= 100 }) return InvalidName();
        if (input.Price <= 0 || input.Price > 9999999999.99m || decimal.Round(input.Price, 2) != input.Price)
            return Results.Problem(statusCode: 400, detail: "Enter a positive price with at most two decimal places, up to 9999999999.99.");
        var item = id.HasValue ? await db.Products.FindAsync(id.Value) : new Product { Name = name };
        if (item is null) return Results.NotFound();
        if (!await db.Categories.AnyAsync(x => x.Id == input.CategoryId)) return Results.Problem(statusCode: 400, detail: "Select an existing category.");
        if (await db.Products.AnyAsync(x => x.Name == name && x.CategoryId == input.CategoryId && x.Id != item.Id))
            return Duplicate();
        item.Name = name;
        item.CategoryId = input.CategoryId;
        item.Price = input.Price;
        if (!id.HasValue) db.Add(item);
        var error = await Persist(db);
        return error ?? (id.HasValue ? Results.Ok(item) : Results.Created($"/api/products/{item.Id}", item));
    }

    private static IResult InvalidName() => Results.Problem(statusCode: 400, detail: "Enter a name of 1 to 100 characters.");
    private static IResult Duplicate() => Results.Problem(statusCode: 409, detail: "That name is already in use.");
    private static IResult InUse() => Results.Problem(statusCode: 409, detail: "This category still has products.");

    private static async Task<IResult> Commit(CommerceContext db, IResult success) => await Persist(db) ?? success;

    private static async Task<IResult?> Persist(CommerceContext db)
    {
        try { await db.SaveChangesAsync(); return null; }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 }) { return Duplicate(); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            return Results.Problem(statusCode: 409, detail: "The category relationship changed. Reload the catalog and try again.");
        }
        catch (DbUpdateConcurrencyException) { return Results.NotFound(); }
    }
}
