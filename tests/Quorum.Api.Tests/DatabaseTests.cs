using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Api.Data;
using Quorum.Domain;

namespace Quorum.Api.Tests;

public sealed class DatabaseTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Seed_runs_once_and_draft_ratings_can_be_replaced()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await SeedAsync(cancellationToken);
        await SeedAsync(cancellationToken);

        Guid draftId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
            Assert.Equal(8, await db.Candidates.CountAsync(cancellationToken));

            var draft = await db.Evaluations.FirstAsync(e => e.Status == EvaluationStatus.Draft, cancellationToken);
            var criterionIds = draft.Ratings.Select(r => r.CriterionId).ToHashSet();
            var progress = new CandidateProgress(AssessmentStatus.Completed, 0, 2, HasDecision: false);

            // Every rating is replaced by one with the same key; EF must turn that into updates.
            draft.SaveDraft(
                draft.Version,
                Recommendation.StrongYes,
                criterionIds.Select(id => new RatingInput(id, 4, "Rewritten evidence.")),
                criterionIds,
                progress,
                DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
            draftId = draft.Id;
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
            var reloaded = await db.Evaluations.SingleAsync(e => e.Id == draftId, cancellationToken);

            Assert.Equal(2, reloaded.Version);
            Assert.Equal(4, reloaded.Ratings.Count);
            Assert.All(reloaded.Ratings, r => Assert.Equal(("Rewritten evidence.", 4), (r.Evidence, r.Score)));
        }
    }

    private async Task SeedAsync(CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
        await DemoData.SeedAsync(db, DateTimeOffset.UtcNow, cancellationToken);
    }
}
