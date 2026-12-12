using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<CommerceContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Commerce")));
builder.Services.AddScoped<IPasswordHasher<Account>, PasswordHasher<Account>>();
AccessTokens.Configure(builder);
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/api/health", () => new { status = "online" });
app.MapGet("/api/ready", async (CommerceContext database, CancellationToken token) =>
    await database.Database.CanConnectAsync(token)
        ? Results.Ok(new { status = "ready" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
app.MapAccounts();
app.MapGet("/api/browse", Browse.Search);
app.MapAdminInventory();
app.MapAdminDashboard();
app.MapOrders();
app.MapShoppingCart();
app.MapCatalog();
app.Run();

public partial class Program { }
