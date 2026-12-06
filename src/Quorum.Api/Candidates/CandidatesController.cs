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
                c.Email,
                Assessment = (AssessmentStatus?)c.Assessment!.Status,
                AssessmentCompletedAt = c.Assessment!.CompletedAt,
                Required = c.Campaign!.RequiredEvaluations,
                Submitted = db.Evaluations.Count(e => e.CandidateId == c.Id && e.Status == EvaluationStatus.Submitted),
                Outcome = db.Decisions.Where(d => d.CandidateId == c.Id).Select(d => (Outcome?)d.Outcome).FirstOrDefault(),
                Mine = db.Evaluations
                    .Where(e => e.CandidateId == c.Id && e.ReviewerId == viewerId)
                    .Select(e => new { e.Status, e.Recommendation, e.UpdatedAt, e.SubmittedAt })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // Only the hiring manager sees who still owes an evaluation; an interviewer learns nothing about teammates.
        var interviewers = new List<(Guid Id, string Name)>();
        var submittedBy = new HashSet<(Guid CandidateId, Guid ReviewerId)>();
        if (User.GetRole() == Role.HiringManager)
        {
            interviewers = (await db.Users.Where(u => u.Role == Role.Interviewer).OrderBy(u => u.DisplayName)
                .Select(u => new { u.Id, u.DisplayName }).ToListAsync(cancellationToken))
                .Select(u => (u.Id, u.DisplayName)).ToList();
            submittedBy = (await db.Evaluations.Where(e => e.Status == EvaluationStatus.Submitted)
                .Select(e => new { e.CandidateId, e.ReviewerId }).ToListAsync(cancellationToken))
                .Select(e => (e.CandidateId, e.ReviewerId)).ToHashSet();
        }

        var candidates = rows
            .Select(r =>
            {
                var stage = new CandidateProgress(r.Assessment, r.Submitted, r.Required, r.Outcome is not null).Stage;
                return new CandidateRow(
                    r.Id,
                    r.FullName,
                    r.Email,
                    stage,
                    r.Assessment,
                    r.AssessmentCompletedAt,
                    r.Submitted,
                    r.Required,
                    r.Outcome,
                    r.Mine?.Status,
                    r.Mine?.Recommendation,
                    r.Mine?.UpdatedAt,
                    r.Mine?.SubmittedAt,
                    stage == CandidateStage.AwaitingEvaluations
                        ? interviewers.Where(i => !submittedBy.Contains((r.Id, i.Id))).Select(i => i.Name).ToList()
                        : []);
            })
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
                .Select(x => EvaluationView.From(x.Evaluation, x.DisplayName))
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
            mine is null ? null : EvaluationView.From(mine, User.Identity!.Name!),
            teamVisible,
            team,
            decision);
    }
}
