using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Api.Data;
using Quorum.Domain;

namespace Quorum.Api.Tests;

public sealed class DecisionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly object Advance = new { outcome = "Advance", rationale = "Both reviewers saw strong problem solving." };

    [Fact]
    public async Task Hiring_manager_records_one_decision_per_candidate()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scenario = await CreateScenarioAsync(submittedEvaluations: 2, cancellationToken);
        using var client = ClientFor(scenario.HiringManager);

        using var recorded = await client.PostAsJsonAsync(scenario.DecisionUri, Advance, cancellationToken);
        using var again = await client.PostAsJsonAsync(scenario.DecisionUri, Advance, cancellationToken);

        Assert.Equal(HttpStatusCode.Created, recorded.StatusCode);
        var decision = await recorded.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("Advance", decision.GetProperty("outcome").GetString());
        Assert.Equal("Hiring Manager", decision.GetProperty("decidedByName").GetString());
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Decision_needs_the_required_submitted_evaluations()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scenario = await CreateScenarioAsync(submittedEvaluations: 1, cancellationToken);
        using var client = ClientFor(scenario.HiringManager);

        using var response = await client.PostAsJsonAsync(scenario.DecisionUri, Advance, cancellationToken);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Interviewer_cannot_record_a_decision()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scenario = await CreateScenarioAsync(submittedEvaluations: 2, cancellationToken);
        using var client = ClientFor(scenario.Interviewer);

        using var response = await client.PostAsJsonAsync(scenario.DecisionUri, Advance, cancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(null, "Good evidence.", "outcome")]
    [InlineData("Hold", "   ", "rationale")]
    public async Task Missing_outcome_or_blank_rationale_is_rejected(string? outcome, string rationale, string errorKey)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scenario = await CreateScenarioAsync(submittedEvaluations: 2, cancellationToken);
        using var client = ClientFor(scenario.HiringManager);

        using var response = await client.PostAsJsonAsync(scenario.DecisionUri, new { outcome, rationale }, cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(errorKey, out _));
    }

    private HttpClient ClientFor(User persona)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Persona-Id", persona.Id.ToString());
        return client;
    }

    private async Task<Scenario> CreateScenarioAsync(int submittedEvaluations, CancellationToken cancellationToken)
    {
        var criterion = new Criterion { Name = "Problem solving", Anchor1 = "1", Anchor2 = "2", Anchor3 = "3", Anchor4 = "4", SortOrder = 0 };
        var campaign = new Campaign { Name = "Decision test", Position = "Engineer", RequiredEvaluations = 2, Criteria = [criterion] };
        var candidate = new Candidate
        {
            CampaignId = campaign.Id,
            FullName = "Test Candidate",
            Email = "test@example.com",
            Assessment = new AssessmentResult
            {
                Provider = "Test", Status = AssessmentStatus.Completed, Payload = "{}", CompletedAt = DateTimeOffset.UtcNow,
            },
        };
        var interviewers = new[]
        {
            new User { DisplayName = "First Interviewer", Role = Role.Interviewer },
            new User { DisplayName = "Second Interviewer", Role = Role.Interviewer },
        };
        var hiringManager = new User { DisplayName = "Hiring Manager", Role = Role.HiringManager };

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
        db.AddRange(campaign, candidate, hiringManager);
        db.AddRange(interviewers);

        var now = DateTimeOffset.UtcNow;
        var criterionIds = new HashSet<Guid> { criterion.Id };
        for (var i = 0; i < submittedEvaluations; i++)
        {
            var progress = new CandidateProgress(AssessmentStatus.Completed, i, 2, HasDecision: false);
            var evaluation = Evaluation.Start(candidate.Id, interviewers[i].Id);
            evaluation.SaveDraft(null, Recommendation.Yes, [new RatingInput(criterion.Id, 3, "Clear steps.")], criterionIds, progress, now);
            evaluation.Submit(evaluation.Version, criterionIds, progress, now);
            db.Evaluations.Add(evaluation);
        }

        await db.SaveChangesAsync(cancellationToken);

        return new Scenario($"/api/candidates/{candidate.Id}/decision", interviewers[0], hiringManager);
    }

    private sealed record Scenario(string DecisionUri, User Interviewer, User HiringManager);
}
