namespace Quorum.Domain;

public static class RatingRules
{
    public const int MinScore = 1;
    public const int MaxScore = 4;
    public const int MaxEvidenceLength = 2000;

    /// <summary>
    /// Checks ratings against the campaign's criteria and normalizes them: evidence is trimmed,
    /// blank evidence becomes null, and entries with neither score nor evidence are dropped.
    /// </summary>
    public static IReadOnlyList<Rating> Normalize(IEnumerable<RatingInput> inputs, IReadOnlySet<Guid> criterionIds)
    {
        var errors = new Dictionary<string, string[]>();
        var ratings = new List<Rating>();
        var seen = new HashSet<Guid>();

        foreach (var input in inputs)
        {
            var key = input.CriterionId.ToString();
            var evidence = string.IsNullOrWhiteSpace(input.Evidence) ? null : input.Evidence.Trim();

            string? error = input switch
            {
                _ when !criterionIds.Contains(input.CriterionId) => "Unknown criterion.",
                _ when !seen.Add(input.CriterionId) => "Criterion is rated more than once.",
                { Score: < MinScore or > MaxScore } => $"Score must be between {MinScore} and {MaxScore}.",
                _ when evidence?.Length > MaxEvidenceLength => $"Evidence must be at most {MaxEvidenceLength} characters.",
                _ => null,
            };

            if (error is not null)
            {
                errors[key] = [error];
            }
            else if (input.Score is not null || evidence is not null)
            {
                ratings.Add(new Rating(input.CriterionId, input.Score, evidence));
            }
        }

        return errors.Count > 0
            ? throw DomainException.Invalid("Some ratings are invalid.", errors)
            : ratings;
    }
}
