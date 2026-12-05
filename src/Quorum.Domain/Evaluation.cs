namespace Quorum.Domain;

/// <summary>One interviewer's evaluation of one candidate.</summary>
public sealed class Evaluation
{
    private readonly List<Rating> _ratings = [];

    private Evaluation()
    {
    }

    public Guid Id { get; private set; }

    public Guid CandidateId { get; private set; }

    public Guid ReviewerId { get; private set; }

    public EvaluationStatus Status { get; private set; }

    public Recommendation? Recommendation { get; private set; }

    /// <summary>Incremented on every save and on submit. 0 means the evaluation has never been saved.</summary>
    public int Version { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public IReadOnlyList<Rating> Ratings => _ratings;

    public static Evaluation Start(Guid candidateId, Guid reviewerId) => new()
    {
        Id = Guid.CreateVersion7(),
        CandidateId = candidateId,
        ReviewerId = reviewerId,
        Status = EvaluationStatus.Draft,
    };

    /// <param name="expectedVersion">The version the client last read, or null if it has not seen a saved evaluation.</param>
    public void SaveDraft(
        int? expectedVersion,
        Recommendation? recommendation,
        IEnumerable<RatingInput> ratings,
        IReadOnlySet<Guid> criterionIds,
        CandidateProgress candidate,
        DateTimeOffset now)
    {
        EnsureWritable(expectedVersion, candidate);

        var normalized = RatingRules.Normalize(ratings, criterionIds);
        _ratings.Clear();
        _ratings.AddRange(normalized);
        Recommendation = recommendation;
        Touch(now);
    }

    public void Submit(int expectedVersion, IReadOnlySet<Guid> criterionIds, CandidateProgress candidate, DateTimeOffset now)
    {
        EnsureWritable(expectedVersion, candidate);

        var errors = new Dictionary<string, string[]>();
        foreach (var criterionId in criterionIds)
        {
            var rating = _ratings.Find(r => r.CriterionId == criterionId);
            if (rating?.Score is null || rating.Evidence is null)
            {
                errors[criterionId.ToString()] = ["A score and evidence are required."];
            }
        }

        if (Recommendation is null)
        {
            errors["recommendation"] = ["A recommendation is required."];
        }

        if (errors.Count > 0)
        {
            throw DomainException.RuleViolation("The evaluation is incomplete.", errors);
        }

        Status = EvaluationStatus.Submitted;
        SubmittedAt = now;
        Touch(now);
    }

    private void EnsureWritable(int? expectedVersion, CandidateProgress candidate)
    {
        if (Status == EvaluationStatus.Submitted)
        {
            throw DomainException.Conflict("This evaluation has already been submitted.");
        }

        candidate.EnsureEvaluationWindowOpen();

        int? currentVersion = Version == 0 ? null : Version;
        if (expectedVersion != currentVersion)
        {
            throw DomainException.Conflict("This evaluation was changed elsewhere. Reload it and try again.");
        }
    }

    private void Touch(DateTimeOffset now)
    {
        Version++;
        UpdatedAt = now;
    }
}
