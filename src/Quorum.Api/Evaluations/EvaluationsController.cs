using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quorum.Api.Candidates;
using Quorum.Api.Data;
using Quorum.Api.Personas;
using Quorum.Domain;

namespace Quorum.Api.Evaluations;

/// <summary>
/// The caller's own evaluation of a candidate. The route uses "me", so no endpoint accepts
/// another reviewer's evaluation ID.
/// </summary>
[ApiController]
[Route("api/candidates/{candidateId:guid}/evaluations/me")]
public sealed class EvaluationsController(QuorumDbContext db) : ControllerBase
{
    /// <summary>Creates (201) or updates (200) the caller's draft. Drafts may be incomplete.</summary>
    [HttpPut]
    public async Task<ActionResult<EvaluationView>> SaveDraft(
        Guid candidateId, SaveEvaluationRequest request, CancellationToken cancellationToken)
    {
        if (User.GetRole() != Role.Interviewer)
        {
            return Forbid();
        }

        var rules = await CandidateRules.LoadAsync(db, candidateId, cancellationToken);
        if (rules is null)
        {
            return NotFound();
        }

        var evaluation = await FindOwnAsync(candidateId, cancellationToken);
        var isNew = evaluation is null;
        evaluation ??= Evaluation.Start(candidateId, User.GetPersonaId());

        evaluation.SaveDraft(
            request.Version,
            request.Recommendation,
            request.Ratings.Select(r => new RatingInput(r.CriterionId, r.Score, r.Evidence)),
            rules.CriterionIds,
            rules.Progress,
            DateTimeOffset.UtcNow);

        if (isNew)
        {
            db.Evaluations.Add(evaluation);
        }

        // The version column is a concurrency token: if another save landed after this one was read,
        // EF Core updates no row and the exception handler answers 409.
        await db.SaveChangesAsync(cancellationToken);

        var view = EvaluationView.From(evaluation, User.Identity!.Name!);
        return isNew ? StatusCode(StatusCodes.Status201Created, view) : Ok(view);
    }

    /// <summary>Submits the caller's draft. After this it can no longer change.</summary>
    [HttpPost("submit")]
    public async Task<ActionResult<EvaluationView>> Submit(
        Guid candidateId, SubmitEvaluationRequest request, CancellationToken cancellationToken)
    {
        if (User.GetRole() != Role.Interviewer)
        {
            return Forbid();
        }

        var rules = await CandidateRules.LoadAsync(db, candidateId, cancellationToken);
        if (rules is null)
        {
            return NotFound();
        }

        var evaluation = await FindOwnAsync(candidateId, cancellationToken)
            ?? throw DomainException.RuleViolation("Save a draft before submitting.");

        evaluation.Submit(request.Version, rules.CriterionIds, rules.Progress, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return Ok(EvaluationView.From(evaluation, User.Identity!.Name!));
    }

    private Task<Evaluation?> FindOwnAsync(Guid candidateId, CancellationToken cancellationToken)
    {
        var reviewerId = User.GetPersonaId();
        return db.Evaluations.FirstOrDefaultAsync(e => e.CandidateId == candidateId && e.ReviewerId == reviewerId, cancellationToken);
    }
}
