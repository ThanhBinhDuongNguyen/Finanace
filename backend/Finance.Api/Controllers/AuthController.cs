using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Finance.Api.Security;

namespace Finance.Api.Controllers;

public sealed record LoginInput(string Username, string Password);
[ApiController, Route("api/auth")]
public sealed class AuthController(FinanceAccounts accounts) : ControllerBase
{
    [AllowAnonymous, HttpPost("login"), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("sign-in")]
    public async Task<IActionResult> Login(LoginInput input)
    {
        var account = accounts.Find(input.Username);
        if (!accounts.Verify(account, input.Password) || account is null)
            return Unauthorized(new { message = "Tài khoản hoặc mật khẩu không đúng." });
        var claims = new List<Claim> { new(ClaimTypes.Name, account.Username), new(FinanceAccounts.VersionClaim, FinanceAccounts.Version(account)) };
        claims.AddRange(account.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(account.Shops.Select(shop => new Claim("shop", shop.ToUpperInvariant())));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        return Ok(new { username = account.Username, roles = account.Roles, shops = account.Shops });
    }
    [HttpGet("me")]
    public IActionResult Me() => Ok(new { username = User.Identity!.Name, roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value), shops = User.FindAll("shop").Select(c => c.Value) });
    [HttpPost("logout")]
    public async Task<IActionResult> Logout() { await HttpContext.SignOutAsync(); return NoContent(); }
}
