using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

public sealed class AccessTokens(SymmetricSecurityKey key, TimeProvider clock)
{
    private const string Issuer = "commerce-api";
    private const string Audience = "commerce-storefront";
    public static void Configure(WebApplicationBuilder builder)
    {
        var configured = builder.Configuration["Auth:SigningKey"];
        var bytes = string.IsNullOrEmpty(configured) ? RandomNumberGenerator.GetBytes(32) : Convert.FromBase64String(configured);
        if (bytes.Length < 32) throw new InvalidOperationException("Auth signing key must contain at least 32 bytes.");
        var key = new SymmetricSecurityKey(bytes);
        builder.Services.AddSingleton(key);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<AccessTokens>();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new()
            {
                ValidIssuer = Issuer, ValidAudience = Audience, IssuerSigningKey = key,
                ValidateIssuerSigningKey = true, ValidateIssuer = true, ValidateAudience = true,
                ValidateLifetime = true, ClockSkew = TimeSpan.Zero, RoleClaimType = "role",
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
            };
        });
        builder.Services.AddAuthorization();
    }

    public object Issue(Account account)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now.AddMinutes(30);
        var token = new JwtSecurityToken(Issuer, Audience,
            [new Claim("sub", account.Id.ToString()), new Claim("role", account.Role)],
            now.UtcDateTime, expiresAt.UtcDateTime, new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new { accessToken = new JwtSecurityTokenHandler().WriteToken(token), expiresAt, account.Role };
    }
}
