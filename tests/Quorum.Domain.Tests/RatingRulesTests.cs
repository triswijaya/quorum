namespace Quorum.Domain.Tests;

public sealed class RatingRulesTests
{
    private static readonly Guid Communication = Guid.NewGuid();
    private static readonly Guid ProblemSolving = Guid.NewGuid();
    private static readonly IReadOnlySet<Guid> Criteria = new HashSet<Guid> { Communication, ProblemSolving };

    [Fact]
    public void Evidence_is_trimmed_and_blank_evidence_becomes_null()
    {
        var ratings = RatingRules.Normalize(
            [new(Communication, 3, "  Explained trade-offs clearly.  "), new(ProblemSolving, 2, "   ")],
            Criteria);

        Assert.Equal("Explained trade-offs clearly.", ratings.Single(r => r.CriterionId == Communication).Evidence);
        Assert.Null(ratings.Single(r => r.CriterionId == ProblemSolving).Evidence);
    }

    [Fact]
    public void Entries_without_score_or_evidence_are_dropped()
    {
        var ratings = RatingRules.Normalize([new(Communication, null, " ")], Criteria);

        Assert.Empty(ratings);
    }

    [Fact]
    public void Unknown_criterion_is_invalid()
    {
        var unknown = Guid.NewGuid();

        var error = Assert.Throws<DomainException>(() => RatingRules.Normalize([new(unknown, 3, "ok")], Criteria));

        Assert.Equal(DomainErrorKind.Invalid, error.Kind);
        Assert.Contains(unknown.ToString(), error.Errors.Keys);
    }

    [Fact]
    public void Rating_the_same_criterion_twice_is_invalid()
    {
        var error = Assert.Throws<DomainException>(() =>
            RatingRules.Normalize([new(Communication, 3, "a"), new(Communication, 4, "b")], Criteria));

        Assert.Equal(DomainErrorKind.Invalid, error.Kind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Score_outside_one_to_four_is_invalid(int score)
    {
        var error = Assert.Throws<DomainException>(() =>
            RatingRules.Normalize([new(Communication, score, "ok")], Criteria));

        Assert.Equal(DomainErrorKind.Invalid, error.Kind);
    }

    [Fact]
    public void Evidence_longer_than_the_limit_is_invalid()
    {
        var evidence = new string('x', RatingRules.MaxEvidenceLength + 1);

        var error = Assert.Throws<DomainException>(() =>
            RatingRules.Normalize([new(Communication, 3, evidence)], Criteria));

        Assert.Equal(DomainErrorKind.Invalid, error.Kind);
    }
}
