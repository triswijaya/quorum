using Quorum.Domain;

namespace Quorum.Api.Decisions;

/// <summary>Outcome is nullable so a missing value is reported as an error instead of defaulting to Advance.</summary>
public sealed record RecordDecisionRequest(Outcome? Outcome, string? Rationale);
