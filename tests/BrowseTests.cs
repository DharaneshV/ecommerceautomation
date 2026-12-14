using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;

public class BrowseTests : CommerceTest
{
    private record Page(int Total, Product[] Items);

    [Theory]
    [InlineData("name", 1, 2)]
    [InlineData("name-desc", 3, 1)]
    [InlineData("price", 3, 1)]
    [InlineData("price-desc", 1, 2)]
    public async Task SortsAndPagesWithStableTies(string sort, int first, int second)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommerceContext>();
        db.Categories.AddRange(new Category { Id = 1, Name = "Office" }, new Category { Id = 2, Name = "Art" });
        db.Products.AddRange(new Product { Id = 1, CategoryId = 1, Name = "Pen", Price = 5 },
            new Product { Id = 2, CategoryId = 2, Name = "Pen", Price = 5 },
            new Product { Id = 3, CategoryId = 2, Name = "Ruler", Price = 1 });
        await db.SaveChangesAsync();
        var path = $"/api/browse?sort={sort}&pageSize=1&page=";
        Assert.Equal(first, Assert.Single((await client.GetFromJsonAsync<Page>(path + 1))!.Items).Id);
        Assert.Equal(second, Assert.Single((await client.GetFromJsonAsync<Page>(path + 2))!.Items).Id);
        var filtered = await client.GetFromJsonAsync<Page>("/api/browse?keyword=en&categoryId=2&minPrice=5&maxPrice=5");
        Assert.Equal(1, filtered!.Total);
        Assert.Equal(2, Assert.Single(filtered.Items).Id);
    }
}
