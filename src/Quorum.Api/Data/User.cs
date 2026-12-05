using Quorum.Domain;

namespace Quorum.Api.Data;

public sealed class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string DisplayName { get; set; }

    public Role Role { get; set; }
}
