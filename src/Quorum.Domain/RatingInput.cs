namespace Quorum.Domain;

/// <summary>A rating as sent by the client. Either part may be missing while the evaluation is a draft.</summary>
public sealed record RatingInput(Guid CriterionId, int? Score, string? Evidence);
