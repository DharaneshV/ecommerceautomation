using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

public sealed class CatalogTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly WebApplicationFactory<Program> app;
    private readonly HttpClient client;

    public CatalogTests()
    {
        connection.Open();
        app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<CommerceContext>>();
                services.AddDbContext<CommerceContext>(options => options.UseSqlite(connection));
            }));
        client = app.CreateClient();
        using var scope = app.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<CommerceContext>().Database.EnsureCreated();
    }

    private async Task<int> Create(string resource, object body)
    {
        var response = await client.PostAsJsonAsync("/api/" + resource, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<Category>();
        Assert.Equal($"/api/{resource}/{item!.Id}", response.Headers.Location!.ToString());
        return item.Id;
    }

    [Fact]
    public async Task CatalogLifecyclePreservesRelationships()
    {
        var first = await Create("categories", new { name = "Paper" });
        var second = await Create("categories", new { name = "Tools" });
        var id = await Create("products", new { name = "Pen", categoryId = first, price = 2.25 });
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/categories/{first}")).StatusCode);
        var product = await client.GetFromJsonAsync<Product>($"/api/products/{id}");
        Assert.Equal(first, product!.CategoryId);
        Assert.Equal(2.25m, product.Price);
        var changed = new { name = "Pencil", categoryId = second, price = 1.50 };
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/products/{id}", changed)).StatusCode);
        var listed = Assert.Single((await client.GetFromJsonAsync<Product[]>("/api/products"))!);
        Assert.Equal((second, 1.50m, "Pencil"), (listed.CategoryId, listed.Price, listed.Name));
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/categories/{first}", new { name = "Art" })).StatusCode);
        Assert.Equal("Art", (await client.GetFromJsonAsync<Category>($"/api/categories/{first}"))!.Name);
        Assert.Equal(2, (await client.GetFromJsonAsync<Category[]>("/api/categories"))!.Length);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/categories/{first}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/products/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/categories/{second}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<Product[]>("/api/products"))!);
    }

    [Fact]
    public async Task DuplicateNamesRespectCategoryScope()
    {
        var id = await Create("categories", new { name = "Tools" });
        var other = await Create("categories", new { name = "Office" });
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/categories", new { name = " Tools " })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/categories/{other}", new { name = "Tools" })).StatusCode);
        var input = new { name = "Clip", price = 1, categoryId = id };
        await Create("products", input);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/products", input)).StatusCode);
        var another = await Create("products", new { input.name, input.price, categoryId = other });
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/products/{another}", input)).StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1.005)]
    [InlineData(10000000000)]
    public async Task RejectsInvalidPrices(decimal price)
    {
        var categoryId = await Create("categories", new { name = "Office" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/products", new { name = "Clip", categoryId, price })).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<Product[]>("/api/products"))!);
    }

    [Theory]
    [InlineData("products")]
    [InlineData("categories")]
    public async Task UnknownResourcesReturnNotFound(string resource)
    {
        var path = $"/api/{resource}/1234";
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(path, new { name = "Example", categoryId = 1, price = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(path)).StatusCode);
    }

    [Fact]
    public async Task UnknownCategoryCannotReceiveProduct()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/products",
            new { name = "Clip", price = 1, categoryId = 987 })).StatusCode);
    }

    public void Dispose() { client.Dispose(); app.Dispose(); connection.Dispose(); }
}
