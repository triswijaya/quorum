using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quorum.Api.Data;

namespace Quorum.Api.Auth;

[ApiController]
[AllowAnonymous]
public sealed class AuthController(QuorumDbContext db, IConfiguration configuration) : ControllerBase
{
    /// <summary>
    /// Sandbox sign-in: any demo account, one shared password (<c>Auth:DemoPassword</c>). Returns a bearer token;
    /// the role is read from the database here, so the client can never choose it.
    /// </summary>
    // shortcut: one shared demo password and the built-in opaque bearer token; real accounts would need per-user password hashes (Identity) and JWTs.
    [HttpPost("api/auth/login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
        var expected = Encoding.UTF8.GetBytes(configuration["Auth:DemoPassword"] ?? string.Empty);
        var given = Encoding.UTF8.GetBytes(request.Password);
        if (user is null || expected.Length == 0 || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(expected), SHA256.HashData(given)))
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "That email and password don’t match an account.");
        }

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString()),
        ];
        return SignIn(new ClaimsPrincipal(new ClaimsIdentity(claims, BearerTokenDefaults.AuthenticationScheme)), BearerTokenDefaults.AuthenticationScheme);
    }
}

public sealed record LoginRequest(string Email, string Password);
