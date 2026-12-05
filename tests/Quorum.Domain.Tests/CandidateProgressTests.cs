namespace Quorum.Domain.Tests;

public sealed class CandidateProgressTests
{
    [Theory]
    [InlineData(null, 0, false, CandidateStage.AwaitingAssessment)]
    [InlineData(AssessmentStatus.InProgress, 0, false, CandidateStage.AwaitingAssessment)]
    [InlineData(AssessmentStatus.Completed, 1, false, CandidateStage.AwaitingEvaluations)]
    [InlineData(AssessmentStatus.Completed, 2, false, CandidateStage.ReadyForDecision)]
    [InlineData(AssessmentStatus.Completed, 2, true, CandidateStage.Decided)]
    public void Stage_is_derived_from_progress(
        AssessmentStatus? assessment, int submitted, bool hasDecision, CandidateStage expected)
    {
        var progress = new CandidateProgress(assessment, submitted, RequiredEvaluations: 2, hasDecision);

        Assert.Equal(expected, progress.Stage);
    }

    [Fact]
    public void Window_is_open_once_assessment_is_completed_and_no_decision_exists()
    {
        var progress = new CandidateProgress(AssessmentStatus.Completed, 0, 2, HasDecision: false);

        Assert.True(progress.IsEvaluationWindowOpen);
        progress.EnsureEvaluationWindowOpen();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(AssessmentStatus.Pending)]
    [InlineData(AssessmentStatus.InProgress)]
    public void Window_is_closed_until_assessment_is_completed(AssessmentStatus? assessment)
    {
        var progress = new CandidateProgress(assessment, 0, 2, HasDecision: false);

        var error = Assert.Throws<DomainException>(progress.EnsureEvaluationWindowOpen);
        Assert.Equal(DomainErrorKind.RuleViolation, error.Kind);
    }

    [Fact]
    public void Window_is_closed_after_a_decision()
    {
        var progress = new CandidateProgress(AssessmentStatus.Completed, 2, 2, HasDecision: true);

        var error = Assert.Throws<DomainException>(progress.EnsureEvaluationWindowOpen);
        Assert.Equal(DomainErrorKind.Conflict, error.Kind);
    }
}
