using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<CommerceContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Commerce")));
var app = builder.Build();
app.MapGet("/api/health", () => new { status = "online" });
app.MapGet("/api/ready", async (CommerceContext database, CancellationToken token) =>
    await database.Database.CanConnectAsync(token)
        ? Results.Ok(new { status = "ready" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
app.MapCatalog();
app.Run();

public partial class Program { }
