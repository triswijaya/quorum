namespace Quorum.Domain;

/// <summary>
/// The facts about a candidate that the rules depend on. Stage and the evaluation window
/// are derived from these facts and never stored.
/// </summary>
/// <param name="Assessment">Null when no assessment result has been received.</param>
public sealed record CandidateProgress(
    AssessmentStatus? Assessment,
    int SubmittedEvaluations,
    int RequiredEvaluations,
    bool HasDecision)
{
    public CandidateStage Stage => this switch
    {
        { HasDecision: true } => CandidateStage.Decided,
        { Assessment: not AssessmentStatus.Completed } => CandidateStage.AwaitingAssessment,
        _ when SubmittedEvaluations < RequiredEvaluations => CandidateStage.AwaitingEvaluations,
        _ => CandidateStage.ReadyForDecision,
    };

    public bool IsEvaluationWindowOpen => Assessment == AssessmentStatus.Completed && !HasDecision;

    public void EnsureEvaluationWindowOpen()
    {
        if (Assessment != AssessmentStatus.Completed)
        {
            throw DomainException.RuleViolation("The assessment is not completed yet.");
        }

        if (HasDecision)
        {
            throw DomainException.Conflict("A decision has been recorded, so evaluations are closed.");
        }
    }
}
