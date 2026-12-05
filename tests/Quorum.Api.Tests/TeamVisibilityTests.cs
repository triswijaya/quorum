using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Api.Data;
using Quorum.Domain;

namespace Quorum.Api.Tests;

public sealed class TeamVisibilityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string TeammateEvidence = "Teammate evidence that must stay hidden.";

    [Fact]
    public async Task Teammate_evidence_is_hidden_until_the_viewer_submits()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var now = DateTimeOffset.UtcNow;
        var viewer = new User { DisplayName = "Viewer", Role = Role.Interviewer };
        var teammate = new User { DisplayName = "Teammate", Role = Role.Interviewer };
        var criterion = new Criterion { Name = "Problem solving", Anchor1 = "1", Anchor2 = "2", Anchor3 = "3", Anchor4 = "4" };
        var campaign = new Campaign { Name = "Visibility test", Position = "Engineer", RequiredEvaluations = 2, Criteria = [criterion] };
        var candidate = new Candidate
        {
            CampaignId = campaign.Id,
            FullName = "Test Candidate",
            Email = "test@example.com",
            Assessment = new AssessmentResult { Provider = "Test", Status = AssessmentStatus.Completed, Payload = "{}", CompletedAt = now },
        };
        var criterionIds = new HashSet<Guid> { criterion.Id };
        var progress = new CandidateProgress(AssessmentStatus.Completed, 0, 2, HasDecision: false);

        Evaluation Evaluate(User reviewer, string evidence, bool submit)
        {
            var evaluation = Evaluation.Start(candidate.Id, reviewer.Id);
            evaluation.SaveDraft(null, Recommendation.Yes, [new RatingInput(criterion.Id, 3, evidence)], criterionIds, progress, now);
            if (submit)
            {
                evaluation.Submit(evaluation.Version, criterionIds, progress, now);
            }

            return evaluation;
        }

        var viewerDraft = Evaluate(viewer, "Viewer draft.", submit: false);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
            db.AddRange(viewer, teammate, campaign, candidate, viewerDraft, Evaluate(teammate, TeammateEvidence, submit: true));
            await db.SaveChangesAsync(cancellationToken);
        }

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Persona-Id", viewer.Id.ToString());
        var uri = $"/api/candidates/{candidate.Id}";

        var before = await client.GetStringAsync(uri, cancellationToken);
        Assert.DoesNotContain(TeammateEvidence, before);
        Assert.Contains("\"teamVisible\":false", before);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
            var draft = await db.Evaluations.SingleAsync(e => e.Id == viewerDraft.Id, cancellationToken);
            draft.Submit(draft.Version, criterionIds, progress with { SubmittedEvaluations = 1 }, now);
            await db.SaveChangesAsync(cancellationToken);
        }

        var after = await client.GetStringAsync(uri, cancellationToken);
        Assert.Contains(TeammateEvidence, after);
        Assert.Contains("\"teamVisible\":true", after);
    }
}
