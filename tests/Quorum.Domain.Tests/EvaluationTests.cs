namespace Quorum.Domain.Tests;

public sealed class EvaluationTests
{
    private static readonly Guid Communication = Guid.NewGuid();
    private static readonly Guid ProblemSolving = Guid.NewGuid();
    private static readonly IReadOnlySet<Guid> Criteria = new HashSet<Guid> { Communication, ProblemSolving };
    private static readonly CandidateProgress Open = new(AssessmentStatus.Completed, 0, 2, HasDecision: false);
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    private static readonly RatingInput[] CompleteRatings =
    [
        new(Communication, 3, "Explained trade-offs clearly."),
        new(ProblemSolving, 2, "Needed hints on the second task."),
    ];

    [Fact]
    public void First_save_creates_a_draft_at_version_1()
    {
        var evaluation = NewEvaluation();

        evaluation.SaveDraft(null, null, [new(Communication, 3, null)], Criteria, Open, Now);

        Assert.Equal(EvaluationStatus.Draft, evaluation.Status);
        Assert.Equal(1, evaluation.Version);
        Assert.Equal(Now, evaluation.UpdatedAt);
    }

    [Fact]
    public void Every_save_increments_the_version_including_rating_only_changes()
    {
        var evaluation = NewEvaluation();
        evaluation.SaveDraft(null, Recommendation.Yes, [new(Communication, 3, "ok")], Criteria, Open, Now);

        evaluation.SaveDraft(1, Recommendation.Yes, [new(Communication, 4, "ok")], Criteria, Open, Now);

        Assert.Equal(2, evaluation.Version);
        Assert.Equal(4, evaluation.Ratings.Single().Score);
    }

    [Fact]
    public void Saving_with_a_stale_version_is_a_conflict()
    {
        var evaluation = SavedDraft();

        var error = Assert.Throws<DomainException>(() =>
            evaluation.SaveDraft(0, null, [], Criteria, Open, Now));

        Assert.Equal(DomainErrorKind.Conflict, error.Kind);
        Assert.Equal(1, evaluation.Version);
    }

    [Fact]
    public void Creating_an_evaluation_that_already_exists_is_a_conflict()
    {
        var evaluation = SavedDraft();

        var error = Assert.Throws<DomainException>(() =>
            evaluation.SaveDraft(null, null, [], Criteria, Open, Now));

        Assert.Equal(DomainErrorKind.Conflict, error.Kind);
    }

    [Fact]
    public void Saving_before_the_assessment_is_completed_is_rejected()
    {
        var notCompleted = Open with { Assessment = AssessmentStatus.InProgress };

        var error = Assert.Throws<DomainException>(() =>
            NewEvaluation().SaveDraft(null, null, [], Criteria, notCompleted, Now));

        Assert.Equal(DomainErrorKind.RuleViolation, error.Kind);
    }

    [Fact]
    public void Saving_after_a_decision_is_a_conflict()
    {
        var decided = Open with { HasDecision = true };

        var error = Assert.Throws<DomainException>(() =>
            NewEvaluation().SaveDraft(null, null, [], Criteria, decided, Now));

        Assert.Equal(DomainErrorKind.Conflict, error.Kind);
    }

    [Fact]
    public void Submitting_a_complete_draft_locks_it()
    {
        var evaluation = SavedDraft(Recommendation.Yes, CompleteRatings);

        evaluation.Submit(1, Criteria, Open, Now);

        Assert.Equal(EvaluationStatus.Submitted, evaluation.Status);
        Assert.Equal(2, evaluation.Version);
        Assert.Equal(Now, evaluation.SubmittedAt);
    }

    [Fact]
    public void Submitting_without_a_recommendation_is_incomplete()
    {
        var evaluation = SavedDraft(recommendation: null, CompleteRatings);

        var error = Assert.Throws<DomainException>(() => evaluation.Submit(1, Criteria, Open, Now));

        Assert.Equal(DomainErrorKind.RuleViolation, error.Kind);
        Assert.Equal(["recommendation"], error.Errors.Keys);
    }

    [Fact]
    public void Submitting_with_a_missing_score_or_evidence_reports_each_criterion()
    {
        var evaluation = SavedDraft(Recommendation.No, [new(Communication, null, "Clear."), new(ProblemSolving, 2, " ")]);

        var error = Assert.Throws<DomainException>(() => evaluation.Submit(1, Criteria, Open, Now));

        Assert.Equal(DomainErrorKind.RuleViolation, error.Kind);
        Assert.Equivalent(new[] { Communication.ToString(), ProblemSolving.ToString() }, error.Errors.Keys);
        Assert.Equal(EvaluationStatus.Draft, evaluation.Status);
    }

    [Fact]
    public void A_submitted_evaluation_cannot_be_changed()
    {
        var evaluation = SavedDraft(Recommendation.Yes, CompleteRatings);
        evaluation.Submit(1, Criteria, Open, Now);

        var save = Assert.Throws<DomainException>(() => evaluation.SaveDraft(2, null, [], Criteria, Open, Now));
        var submit = Assert.Throws<DomainException>(() => evaluation.Submit(2, Criteria, Open, Now));

        Assert.Equal(DomainErrorKind.Conflict, save.Kind);
        Assert.Equal(DomainErrorKind.Conflict, submit.Kind);
        Assert.Equal(2, evaluation.Version);
    }

    private static Evaluation NewEvaluation() => Evaluation.Start(Guid.NewGuid(), Guid.NewGuid());

    private static Evaluation SavedDraft(Recommendation? recommendation = null, RatingInput[]? ratings = null)
    {
        var evaluation = NewEvaluation();
        evaluation.SaveDraft(null, recommendation, ratings ?? [], Criteria, Open, Now);
        return evaluation;
    }
}
