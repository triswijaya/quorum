using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quorum.Api.Data;
using Quorum.Domain;

namespace Quorum.Api.Personas;

[ApiController]
public sealed class PersonasController(QuorumDbContext db) : ControllerBase
{
    /// <summary>The fictional users a visitor can switch between. Anonymous so the switcher can load.</summary>
    [AllowAnonymous]
    [HttpGet("api/personas")]
    public async Task<IReadOnlyList<PersonaResponse>> GetPersonas(CancellationToken cancellationToken) =>
        await db.Users
            .OrderBy(u => u.Role)
            .ThenBy(u => u.DisplayName)
            .Select(u => new PersonaResponse(u.Id, u.DisplayName, u.Role))
            .ToListAsync(cancellationToken);

    [HttpGet("api/me")]
    public PersonaResponse GetMe() => new(
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
        User.Identity!.Name!,
        Enum.Parse<Role>(User.FindFirstValue(ClaimTypes.Role)!));
}
