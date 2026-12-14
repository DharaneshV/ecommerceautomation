using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

public record Credentials(string? Email, string? Password);

public static class Accounts
{
    public static void MapAccounts(this WebApplication app)
    {
        app.MapPost("/api/auth/register", Register);
        app.MapPost("/api/auth/login", Login);
        app.MapGet("/api/auth/me", (System.Security.Claims.ClaimsPrincipal user) =>
            new { role = user.FindFirst("role")?.Value }).RequireAuthorization();
    }

    private static async Task<IResult> Register(Credentials input, CommerceContext db, IPasswordHasher<Account> hasher)
    {
        var email = input.Email?.Trim();
        if (email is not { Length: > 0 and <= 254 } || !MailAddress.TryCreate(email, out var parsed)
            || parsed.Address != email || input.Password is not { Length: >= 12 and <= 128 })
            return Results.Problem(statusCode: 400, detail: "Enter a valid email and a password of 12 to 128 characters.");
        var normalized = email.ToUpperInvariant();
        if (await db.Accounts.AnyAsync(x => x.NormalizedEmail == normalized)) return Duplicate();
        var account = new Account { Email = email, NormalizedEmail = normalized, PasswordHash = "" };
        account.PasswordHash = hasher.HashPassword(account, input.Password);
        db.Accounts.Add(account);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 }) { return Duplicate(); }
        return Results.Json(new { account.Email, account.Role }, statusCode: 201);
    }

    private static async Task<IResult> Login(Credentials input, CommerceContext db, IPasswordHasher<Account> hasher, AccessTokens tokens)
    {
        if (input.Email is not { Length: > 0 and <= 254 } || input.Password is not { Length: > 0 and <= 128 })
            return Results.Unauthorized();
        var normalized = input.Email.Trim().ToUpperInvariant();
        var account = await db.Accounts.SingleOrDefaultAsync(x => x.NormalizedEmail == normalized);
        if (account is null || hasher.VerifyHashedPassword(account, account.PasswordHash, input.Password) == PasswordVerificationResult.Failed)
            return Results.Unauthorized();
        return Results.Ok(tokens.Issue(account));
    }

    private static IResult Duplicate() => Results.Problem(statusCode: 409, detail: "Registration could not be completed with this email.");
}
