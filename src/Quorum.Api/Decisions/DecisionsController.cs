using Microsoft.AspNetCore.Mvc;
using Quorum.Api.Candidates;
using Quorum.Api.Data;
using Quorum.Api.Personas;
using Quorum.Domain;

namespace Quorum.Api.Decisions;

[ApiController]
[Route("api/candidates/{candidateId:guid}/decision")]
public sealed class DecisionsController(QuorumDbContext db) : ControllerBase
{
    /// <summary>Records the hiring manager's decision. A candidate gets one decision, and it cannot change.</summary>
    [HttpPost]
    public async Task<ActionResult<DecisionView>> Record(
        Guid candidateId, RecordDecisionRequest request, CancellationToken cancellationToken)
    {
        if (User.GetRole() != Role.HiringManager)
        {
            return Forbid();
        }

        var rules = await CandidateRules.LoadAsync(db, candidateId, cancellationToken);
        if (rules is null)
        {
            return NotFound();
        }

        if (request.Outcome is not { } outcome || !Enum.IsDefined(outcome))
        {
            throw DomainException.Invalid(
                "The outcome is invalid.",
                new Dictionary<string, string[]> { ["outcome"] = ["Choose Advance, Hold or Reject."] });
        }

        var decision = Decision.Record(
            candidateId, User.GetPersonaId(), outcome, request.Rationale, rules.Progress, DateTimeOffset.UtcNow);
        db.Decisions.Add(decision);

        // Two decisions at once collide on the unique candidate index; the exception handler answers 409.
        await db.SaveChangesAsync(cancellationToken);

        var view = new DecisionView(decision.Outcome, decision.Rationale, User.Identity!.Name!, decision.DecidedAt);
        return StatusCode(StatusCodes.Status201Created, view);
    }
}
