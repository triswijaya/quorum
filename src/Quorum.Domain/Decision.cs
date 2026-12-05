namespace Quorum.Domain;

/// <summary>The hiring manager's decision on a candidate. One per candidate.</summary>
public sealed class Decision
{
    public const int MaxRationaleLength = 2000;

    private Decision()
    {
    }

    public Guid Id { get; private set; }

    public Guid CandidateId { get; private set; }

    public Outcome Outcome { get; private set; }

    public string Rationale { get; private set; } = string.Empty;

    public Guid DecidedBy { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    /// <summary>Records a decision. Checking that the decider is the hiring manager is the API's job.</summary>
    public static Decision Record(
        Guid candidateId,
        Guid decidedBy,
        Outcome outcome,
        string? rationale,
        CandidateProgress candidate,
        DateTimeOffset now)
    {
        if (candidate.HasDecision)
        {
            throw DomainException.Conflict("A decision has already been recorded for this candidate.");
        }

        if (candidate.Assessment != AssessmentStatus.Completed)
        {
            throw DomainException.RuleViolation("The assessment is not completed yet.");
        }

        if (candidate.SubmittedEvaluations < candidate.RequiredEvaluations)
        {
            throw DomainException.RuleViolation(
                $"At least {candidate.RequiredEvaluations} submitted evaluations are required; " +
                $"{candidate.SubmittedEvaluations} so far.");
        }

        var trimmed = rationale?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxRationaleLength)
        {
            throw DomainException.Invalid(
                "The rationale is invalid.",
                new Dictionary<string, string[]>
                {
                    ["rationale"] = [$"A rationale of 1 to {MaxRationaleLength} characters is required."],
                });
        }

        return new Decision
        {
            Id = Guid.CreateVersion7(),
            CandidateId = candidateId,
            Outcome = outcome,
            Rationale = trimmed,
            DecidedBy = decidedBy,
            DecidedAt = now,
        };
    }
}
