namespace Quorum.Web.Api;

/// <param name="Version">The version last read, or null for a first save.</param>
public sealed record SaveEvaluationRequest(int? Version, string? Recommendation, List<RatingRequest> Ratings);

public sealed record RatingRequest(Guid CriterionId, int? Score, string? Evidence);

public sealed record SubmitEvaluationRequest(int Version);
