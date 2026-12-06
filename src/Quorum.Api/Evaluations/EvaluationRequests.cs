using Quorum.Domain;

namespace Quorum.Api.Evaluations;

/// <param name="Version">The version the client last read, or null for a first save.</param>
public sealed record SaveEvaluationRequest(int? Version, Recommendation? Recommendation, IReadOnlyList<RatingRequest> Ratings);

public sealed record RatingRequest(Guid CriterionId, int? Score, string? Evidence);

public sealed record SubmitEvaluationRequest(int Version);
