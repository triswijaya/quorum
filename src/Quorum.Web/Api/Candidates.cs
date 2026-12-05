namespace Quorum.Web.Api;

// Mirrors the API responses. Enum values arrive as strings, e.g. Stage = "ReadyForDecision".

public sealed record CandidateList(string CampaignName, int RequiredEvaluations, List<CandidateRow> Candidates);

public sealed record CandidateRow(
    Guid Id,
    string FullName,
    string Stage,
    int SubmittedCount,
    int RequiredCount,
    string? Outcome,
    string? MyEvaluationStatus);

public sealed record CandidateDetail(
    Guid Id,
    string FullName,
    string Email,
    AssessmentView? Assessment,
    string Stage,
    int SubmittedCount,
    int RequiredCount,
    bool EvaluationWindowOpen,
    List<CriterionView> Criteria,
    EvaluationView? MyEvaluation,
    bool TeamVisible,
    List<EvaluationView>? TeamEvaluations,
    DecisionView? Decision);

public sealed record AssessmentView(string Provider, string Status, Dictionary<string, int> Scores, DateTimeOffset? CompletedAt);

public sealed record CriterionView(Guid Id, string Name, List<string> Anchors);

public sealed record EvaluationView(
    string ReviewerName,
    string Status,
    string? Recommendation,
    int Version,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? SubmittedAt,
    List<RatingView> Ratings);

public sealed record RatingView(Guid CriterionId, int? Score, string? Evidence);

public sealed record DecisionView(string Outcome, string Rationale, string DecidedByName, DateTimeOffset DecidedAt);
