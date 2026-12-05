namespace Quorum.Domain;

/// <summary>One criterion's score (1 to 4) and written evidence within an evaluation.</summary>
public sealed class Rating
{
    private Rating()
    {
    }

    internal Rating(Guid criterionId, int? score, string? evidence)
    {
        CriterionId = criterionId;
        Score = score;
        Evidence = evidence;
    }

    public Guid CriterionId { get; private set; }

    public int? Score { get; private set; }

    public string? Evidence { get; private set; }
}
