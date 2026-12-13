using Microsoft.EntityFrameworkCore;

public static class Browse
{
    public static async Task<IResult> Search(CommerceContext db, string? keyword, int? categoryId,
        decimal? minPrice, decimal? maxPrice, string? sort, int page = 1, int pageSize = 12)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue
            || minPrice < 0 || maxPrice < 0 || minPrice > maxPrice)
            return Results.Problem(statusCode: 400, detail: "Invalid page or price range.");
        var query = db.Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword)) query = query.Where(p => p.Name.Contains(keyword.Trim()));
        if (categoryId.HasValue) query = query.Where(p => p.CategoryId == categoryId);
        if (minPrice.HasValue) query = query.Where(p => p.Price >= minPrice);
        if (maxPrice.HasValue) query = query.Where(p => p.Price <= maxPrice);
        var ordered = sort switch
        {
            null or "name" => query.OrderBy(p => p.Name),
            "name-desc" => query.OrderByDescending(p => p.Name),
            "price" => query.OrderBy(p => (double)p.Price),
            "price-desc" => query.OrderByDescending(p => (double)p.Price),
            _ => null
        };
        if (ordered is null) return Results.Problem(statusCode: 400, detail: "Unknown sort order.");
        var total = await query.CountAsync();
        var items = await ordered.ThenBy(p => p.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Results.Ok(new { total, items });
    }
}
