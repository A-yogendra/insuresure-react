using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using InsureSure.Core.Entities;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace InsureSure.Api.Infrastructure;

public sealed class JwtOptions
{
    public required string Key { get; init; }
    public string Issuer { get; init; } = "InsureSure";
    public string Audience { get; init; } = "InsureSure.Client";
    public int Hours { get; init; } = 8;

    public static JwtOptions From(IConfiguration config, IWebHostEnvironment env)
    {
        var key = config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key))
        {
            if (!env.IsDevelopment())
                throw new InvalidOperationException("Jwt:Key is not configured. Set it with user-secrets or the Jwt__Key environment variable.");
            // Development fallback: a random key per run (tokens stop working after a restart).
            key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        }
        if (Encoding.UTF8.GetByteCount(key) < 32) throw new InvalidOperationException("Jwt:Key must be at least 32 bytes.");
        return new JwtOptions { Key = key, Hours = config.GetValue("Jwt:Hours", 8) };
    }
}

public sealed class TokenService(JwtOptions options)
{
    public (string Token, DateTime ExpiresAt) Create(ApplicationUser user, string role)
    {
        var expires = DateTime.UtcNow.AddHours(options.Hours);
        var claims = new List<System.Security.Claims.Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new("name", user.DisplayName ?? user.Email ?? ""),
            new("role", role),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(options.Issuer, options.Audience, claims, expires: expires, signingCredentials: creds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}

/// <summary>The signed-in user, and their Customer row when they are a customer.</summary>
public sealed class CurrentUser(IHttpContextAccessor http, AppDbContext db)
{
    private Customer? _customer;
    private ClaimsPrincipal Principal => http.HttpContext?.User ?? new ClaimsPrincipal();

    public string Id => Principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? throw new UnauthorizedAccessException();
    public string Role => Principal.FindFirstValue("role") ?? "";
    public bool IsStaff => Role is AppRoles.Officer or AppRoles.Admin;

    /// <summary>The customer row; throws 403 for staff accounts.</summary>
    public async Task<Customer> CustomerAsync()
    {
        _customer ??= await db.Customers.FirstOrDefaultAsync(c => c.UserId == Id);
        return _customer ?? throw new ForbiddenException("This action is only available to customers.");
    }
}
