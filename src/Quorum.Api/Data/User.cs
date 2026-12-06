using Quorum.Domain;

namespace Quorum.Api.Data;

public sealed class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string DisplayName { get; set; }

    /// <summary>The sign-in name. Fictional addresses only.</summary>
    public string Email { get; set; } = string.Empty;

    public Role Role { get; set; }
}
