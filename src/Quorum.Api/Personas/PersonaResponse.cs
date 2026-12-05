using Quorum.Domain;

namespace Quorum.Api.Personas;

public sealed record PersonaResponse(Guid Id, string DisplayName, Role Role);
