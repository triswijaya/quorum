using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quorum.Api.Data;
using Quorum.Api.Personas;
using Quorum.Domain;

namespace Quorum.Api.Candidates;

[ApiController]
[Route("api/candidates")]
public sealed class CandidatesController(QuorumDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<CandidateList> GetCandidates(CancellationToken cancellationToken)
    {
        var viewerId = User.GetPersonaId();
        var campaign = await db.Campaigns
            .OrderBy(c => c.Name)
            .Select(c => new { c.Name, c.RequiredEvaluations })
            .FirstOrDefaultAsync(cancellationToken);
        var rows = await db.Candidates
            .OrderBy(c => c.FullName)
            .Select(c => new
            {
                c.Id,
                c.FullName,
                Assessment = (AssessmentStatus?)c.Assessment!.Status,
                Required = c.Campaign!.RequiredEvaluations,
                Submitted = db.Evaluations.Count(e => e.CandidateId == c.Id && e.Status == EvaluationStatus.Submitted),
                Outcome = db.Decisions.Where(d => d.CandidateId == c.Id).Select(d => (Outcome?)d.Outcome).FirstOrDefault(),
                Mine = db.Evaluations
                    .Where(e => e.CandidateId == c.Id && e.ReviewerId == viewerId)
                    .Select(e => (EvaluationStatus?)e.Status)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var candidates = rows
            .Select(r => new CandidateRow(
                r.Id,
                r.FullName,
                new CandidateProgress(r.Assessment, r.Submitted, r.Required, r.Outcome is not null).Stage,
                r.Submitted,
                r.Required,
                r.Outcome,
                r.Mine))
            .ToList();
        return new CandidateList(campaign?.Name ?? string.Empty, campaign?.RequiredEvaluations ?? 0, candidates);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CandidateDetail>> GetCandidate(Guid id, CancellationToken cancellationToken)
    {
        var viewerId = User.GetPersonaId();
        var candidate = await db.Candidates
            .AsNoTracking()
            .Include(c => c.Campaign!).ThenInclude(c => c.Criteria)
            .Include(c => c.Assessment)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (candidate is null)
        {
            return NotFound();
        }

        var submittedCount = await db.Evaluations
            .CountAsync(e => e.CandidateId == id && e.Status == EvaluationStatus.Submitted, cancellationToken);
        var decision = await db.Decisions
            .Where(d => d.CandidateId == id)
            .Join(db.Users, d => d.DecidedBy, u => u.Id, (d, u) => new DecisionView(d.Outcome, d.Rationale, u.DisplayName, d.DecidedAt))
            .FirstOrDefaultAsync(cancellationToken);
        var mine = await db.Evaluations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.CandidateId == id && e.ReviewerId == viewerId, cancellationToken);

        var progress = new CandidateProgress(
            candidate.Assessment?.Status, submittedCount, candidate.Campaign!.RequiredEvaluations, decision is not null);
        var teamVisible = TeamVisibility.CanSeeTeam(User.GetRole(), mine?.Status, progress.HasDecision);

        // Visibility is decided before the query, so hidden evaluations are never loaded or serialized.
        List<EvaluationView>? team = null;
        if (teamVisible)
        {
            var submitted = await db.Evaluations
                .AsNoTracking()
                .Where(e => e.CandidateId == id && e.Status == EvaluationStatus.Submitted && e.ReviewerId != viewerId)
                .Join(db.Users, e => e.ReviewerId, u => u.Id, (e, u) => new { Evaluation = e, u.DisplayName })
                .ToListAsync(cancellationToken);
            team = submitted
                .OrderBy(x => x.Evaluation.SubmittedAt)
                .Select(x => ToView(x.Evaluation, x.DisplayName))
                .ToList();
        }

        return new CandidateDetail(
            candidate.Id,
            candidate.FullName,
            candidate.Email,
            candidate.Assessment is { } a
                ? new AssessmentView(a.Provider, a.Status, JsonSerializer.Deserialize<Dictionary<string, int>>(a.Payload) ?? [], a.CompletedAt)
                : null,
            progress.Stage,
            submittedCount,
            progress.RequiredEvaluations,
            progress.IsEvaluationWindowOpen,
            candidate.Campaign.Criteria
                .OrderBy(c => c.SortOrder)
                .Select(c => new CriterionView(c.Id, c.Name, [c.Anchor1, c.Anchor2, c.Anchor3, c.Anchor4]))
                .ToList(),
            mine is null ? null : ToView(mine, User.Identity!.Name!),
            teamVisible,
            team,
            decision);
    }

    private static EvaluationView ToView(Evaluation evaluation, string reviewerName) => new(
        reviewerName,
        evaluation.Status,
        evaluation.Recommendation,
        evaluation.Version,
        evaluation.UpdatedAt,
        evaluation.SubmittedAt,
        evaluation.Ratings.Select(r => new RatingView(r.CriterionId, r.Score, r.Evidence)).ToList());
}
