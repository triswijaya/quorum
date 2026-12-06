using Quorum.Domain;

namespace Quorum.Api.Candidates;

/// <summary>The workspace: the sandbox has a single campaign, so the list carries its name and quorum.</summary>
public sealed record CandidateList(string CampaignName, int RequiredEvaluations, IReadOnlyList<CandidateRow> Candidates);

/// <param name="StillToSubmit">Interviewers who have not submitted yet. Hiring manager only; empty for everyone else.</param>
public sealed record CandidateRow(
    Guid Id,
    string FullName,
    string Email,
    CandidateStage Stage,
    AssessmentStatus? AssessmentStatus,
    DateTimeOffset? AssessmentCompletedAt,
    int SubmittedCount,
    int RequiredCount,
    Outcome? Outcome,
    EvaluationStatus? MyEvaluationStatus,
    Recommendation? MyRecommendation,
    DateTimeOffset? MyUpdatedAt,
    DateTimeOffset? MySubmittedAt,
    IReadOnlyList<string> StillToSubmit);

public sealed record CandidateDetail(
    Guid Id,
    string FullName,
    string Email,
    AssessmentView? Assessment,
    CandidateStage Stage,
    int SubmittedCount,
    int RequiredCount,
    bool EvaluationWindowOpen,
    IReadOnlyList<CriterionView> Criteria,
    EvaluationView? MyEvaluation,
    bool TeamVisible,
    IReadOnlyList<EvaluationView>? TeamEvaluations,
    DecisionView? Decision);

public sealed record AssessmentView(
    string Provider,
    AssessmentStatus Status,
    IReadOnlyDictionary<string, int> Scores,
    DateTimeOffset? CompletedAt);

/// <summary>Anchors describe scores 1 to 4, in order.</summary>
public sealed record CriterionView(Guid Id, string Name, IReadOnlyList<string> Anchors);

public sealed record EvaluationView(
    string ReviewerName,
    EvaluationStatus Status,
    Recommendation? Recommendation,
    int Version,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? SubmittedAt,
    IReadOnlyList<RatingView> Ratings)
{
    public static EvaluationView From(Evaluation evaluation, string reviewerName) => new(
        reviewerName,
        evaluation.Status,
        evaluation.Recommendation,
        evaluation.Version,
        evaluation.UpdatedAt,
        evaluation.SubmittedAt,
        evaluation.Ratings.Select(r => new RatingView(r.CriterionId, r.Score, r.Evidence)).ToList());
}

public sealed record RatingView(Guid CriterionId, int? Score, string? Evidence);

public sealed record DecisionView(Outcome Outcome, string Rationale, string DecidedByName, DateTimeOffset DecidedAt);
