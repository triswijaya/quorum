namespace Quorum.Domain.Tests;

public sealed class DecisionTests
{
    private static readonly CandidateProgress Ready = new(AssessmentStatus.Completed, 2, 2, HasDecision: false);
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Records_a_decision_once_enough_evaluations_are_submitted()
    {
        var candidateId = Guid.NewGuid();
        var decidedBy = Guid.NewGuid();

        var decision = Decision.Record(candidateId, decidedBy, Outcome.Advance, "  Strong on both tasks.  ", Ready, Now);

        Assert.Equal(candidateId, decision.CandidateId);
        Assert.Equal(decidedBy, decision.DecidedBy);
        Assert.Equal(Outcome.Advance, decision.Outcome);
        Assert.Equal("Strong on both tasks.", decision.Rationale);
        Assert.Equal(Now, decision.DecidedAt);
    }

    [Fact]
    public void A_second_decision_is_a_conflict()
    {
        var error = Record(Ready with { HasDecision = true });

        Assert.Equal(DomainErrorKind.Conflict, error.Kind);
    }

    [Fact]
    public void Deciding_before_the_assessment_is_completed_is_rejected()
    {
        var error = Record(Ready with { Assessment = AssessmentStatus.InProgress });

        Assert.Equal(DomainErrorKind.RuleViolation, error.Kind);
    }

    [Fact]
    public void Deciding_without_enough_submitted_evaluations_is_rejected()
    {
        var error = Record(Ready with { SubmittedEvaluations = 1 });

        Assert.Equal(DomainErrorKind.RuleViolation, error.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_rationale_is_invalid(string? rationale)
    {
        var error = Record(Ready, rationale);

        Assert.Equal(DomainErrorKind.Invalid, error.Kind);
        Assert.Equal(["rationale"], error.Errors.Keys);
    }

    [Fact]
    public void A_rationale_over_the_limit_is_invalid()
    {
        var error = Record(Ready, new string('x', Decision.MaxRationaleLength + 1));

        Assert.Equal(DomainErrorKind.Invalid, error.Kind);
    }

    private static DomainException Record(CandidateProgress candidate, string? rationale = "Solid evidence.") =>
        Assert.Throws<DomainException>(() =>
            Decision.Record(Guid.NewGuid(), Guid.NewGuid(), Outcome.Hold, rationale, candidate, Now));
}
