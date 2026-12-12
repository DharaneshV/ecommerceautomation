using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

public abstract class CommerceTest : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    protected readonly WebApplicationFactory<Program> app;
    protected readonly HttpClient client;

    protected CommerceTest()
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

    public void Dispose() { client.Dispose(); app.Dispose(); connection.Dispose(); }
}
