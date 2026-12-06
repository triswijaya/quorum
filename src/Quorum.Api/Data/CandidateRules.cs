using Microsoft.EntityFrameworkCore;
using Quorum.Domain;

namespace Quorum.Api.Data;

/// <summary>The facts the domain rules need about one candidate, loaded in one query.</summary>
public sealed record CandidateRules(CandidateProgress Progress, IReadOnlySet<Guid> CriterionIds)
{
    /// <returns>Null when the candidate does not exist.</returns>
    public static async Task<CandidateRules?> LoadAsync(QuorumDbContext db, Guid candidateId, CancellationToken cancellationToken)
    {
        var facts = await db.Candidates
            .Where(c => c.Id == candidateId)
            .Select(c => new
            {
                Assessment = (AssessmentStatus?)c.Assessment!.Status,
                c.Campaign!.RequiredEvaluations,
                CriterionIds = c.Campaign.Criteria.Select(criterion => criterion.Id).ToList(),
                Submitted = db.Evaluations.Count(e => e.CandidateId == c.Id && e.Status == EvaluationStatus.Submitted),
                HasDecision = db.Decisions.Any(d => d.CandidateId == c.Id),
            })
            .FirstOrDefaultAsync(cancellationToken);

        return facts is null
            ? null
            : new CandidateRules(
                new CandidateProgress(facts.Assessment, facts.Submitted, facts.RequiredEvaluations, facts.HasDecision),
                facts.CriterionIds.ToHashSet());
    }
}
