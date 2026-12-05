namespace Quorum.Domain;

public enum CandidateStage
{
    AwaitingAssessment,
    AwaitingEvaluations,
    ReadyForDecision,
    Decided,
}
