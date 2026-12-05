namespace Quorum.Domain;

public static class TeamVisibility
{
    /// <summary>
    /// Whether a viewer may see teammates' submitted evaluations of a candidate. An interviewer
    /// must submit first so their own judgement stays independent. The API checks this before
    /// loading teammates' evaluations, so hidden data is never queried.
    /// </summary>
    /// <param name="ownEvaluationStatus">The viewer's own evaluation status, or null if they have none.</param>
    public static bool CanSeeTeam(Role viewerRole, EvaluationStatus? ownEvaluationStatus, bool hasDecision) =>
        viewerRole == Role.HiringManager
        || ownEvaluationStatus == EvaluationStatus.Submitted
        || hasDecision;
}
