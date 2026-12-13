using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;

namespace Finance.Api.Security;

public sealed class FinanceUser
{
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string[] Roles { get; set; } = [];
    public string[] Shops { get; set; } = [];
}

public sealed class FinanceAccounts(IConfiguration configuration, IWebHostEnvironment environment)
{
    public const string VersionClaim = "finance_account_version";
    private static readonly PasswordHasher<FinanceUser> Hasher = new();
    private static readonly FinanceUser Dummy = CreateUser("unavailable", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    private static readonly Lazy<FinanceUser[]> DemoUsers = new(() =>
        new[] { "maker", "checker", "controller", "admin", "connector", "viewer" }
            .Select(name => CreateUser(name, "FinanceDemo!2026")).ToArray());

    public FinanceUser? Find(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var configured = configuration.GetSection("FinanceUsers").Get<FinanceUser[]>() ?? [];
        var users = configured.Length == 0 && environment.IsDevelopment() ? DemoUsers.Value : configured;
        return users.SingleOrDefault(user => string.Equals(user.Username, name, StringComparison.OrdinalIgnoreCase));
    }

    public bool Verify(FinanceUser? account, string password)
    {
        if (password.Length > 128) return false;
        var candidate = account ?? Dummy;
        return Hasher.VerifyHashedPassword(candidate, candidate.PasswordHash, password) != PasswordVerificationResult.Failed &&
            account is not null;
    }

    public bool IsCurrent(ClaimsPrincipal? principal)
    {
        var account = Find(principal?.Identity?.Name);
        return account is not null && principal?.FindFirstValue(VersionClaim) == Version(account);
    }

    public static string Version(FinanceUser account) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(account)));

    private static FinanceUser CreateUser(string name, string password)
    {
        var user = new FinanceUser
        {
            Username = name,
            Roles = [name == "connector" ? "Integration" : char.ToUpperInvariant(name[0]) + name[1..]],
            Shops = name == "admin" ? ["TIKTOK-HCM", "SHOPEE-HCM"] : ["TIKTOK-HCM"],
        };
        user.PasswordHash = Hasher.HashPassword(user, password);
        return user;
    }
}
