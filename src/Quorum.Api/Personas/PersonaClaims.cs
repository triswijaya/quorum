using System.Security.Claims;
using Quorum.Domain;

namespace Quorum.Api.Personas;

/// <summary>Reads the persona that <see cref="PersonaAuthenticationHandler"/> put on the request.</summary>
public static class PersonaClaims
{
    public static Guid GetPersonaId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static Role GetRole(this ClaimsPrincipal user) =>
        Enum.Parse<Role>(user.FindFirstValue(ClaimTypes.Role)!);
}
