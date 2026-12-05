using Quorum.Domain;

namespace Quorum.Api.Data;

/// <summary>The latest result received from the assessment provider. At most one per candidate.</summary>
public sealed class AssessmentResult
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid CandidateId { get; set; }

    public required string Provider { get; set; }

    public AssessmentStatus Status { get; set; }

    /// <summary>The provider's scores, stored as received.</summary>
    public required string Payload { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }
}
