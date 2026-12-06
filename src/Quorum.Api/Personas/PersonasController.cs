using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quorum.Api.Data;

namespace Quorum.Api.Personas;

[ApiController]
public sealed class PersonasController(QuorumDbContext db) : ControllerBase
{
    /// <summary>The fictional users shown as demo accounts on the sign-in page. Anonymous so the page can load.</summary>
    [AllowAnonymous]
    [HttpGet("api/personas")]
    public async Task<IReadOnlyList<PersonaResponse>> GetPersonas(CancellationToken cancellationToken) =>
        await db.Users
            .OrderBy(u => u.Role)
            .ThenBy(u => u.DisplayName)
            .Select(u => new PersonaResponse(u.Id, u.DisplayName, u.Email, u.Role))
            .ToListAsync(cancellationToken);

    [HttpGet("api/me")]
    public PersonaResponse GetMe() => new(User.GetPersonaId(), User.Identity!.Name!, User.FindFirstValue(ClaimTypes.Email) ?? string.Empty, User.GetRole());
}
