using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Api.Data;
using Quorum.Domain;

namespace Quorum.Api.Tests;

public sealed class EvaluationWriteTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Saving_with_a_stale_version_is_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scenario = await CreateScenarioAsync(cancellationToken);
        using var client = ClientFor(scenario.Interviewer);

        using var created = await client.PutAsJsonAsync(scenario.EvaluationUri, Draft(null, scenario), cancellationToken);
        using var updated = await client.PutAsJsonAsync(scenario.EvaluationUri, Draft(1, scenario), cancellationToken);
        using var stale = await client.PutAsJsonAsync(scenario.EvaluationUri, Draft(1, scenario), cancellationToken);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("application/problem+json", stale.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Submitting_an_incomplete_evaluation_returns_errors_per_criterion()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scenario = await CreateScenarioAsync(cancellationToken);
        using var client = ClientFor(scenario.Interviewer);
        var partial = new
        {
            version = (int?)null,
            recommendation = (string?)null,
            ratings = new[] { new { criterionId = scenario.CriterionIds[0], score = (int?)3, evidence = "Clear steps." } },
        };

        using var saved = await client.PutAsJsonAsync(scenario.EvaluationUri, partial, cancellationToken);
        using var submitted = await client.PostAsJsonAsync($"{scenario.EvaluationUri}/submit", new { version = 1 }, cancellationToken);

        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, submitted.StatusCode);
        using var problem = JsonDocument.Parse(await submitted.Content.ReadAsStringAsync(cancellationToken));
        var errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty(scenario.CriterionIds[1].ToString(), out _));
        Assert.True(errors.TryGetProperty("recommendation", out _));
        Assert.False(errors.TryGetProperty(scenario.CriterionIds[0].ToString(), out _));
    }

    [Fact]
    public async Task Complete_evaluation_can_be_submitted_once()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scenario = await CreateScenarioAsync(cancellationToken);
        using var client = ClientFor(scenario.Interviewer);

        using var saved = await client.PutAsJsonAsync(scenario.EvaluationUri, Draft(null, scenario), cancellationToken);
        using var submitted = await client.PostAsJsonAsync($"{scenario.EvaluationUri}/submit", new { version = 1 }, cancellationToken);
        using var again = await client.PostAsJsonAsync($"{scenario.EvaluationUri}/submit", new { version = 2 }, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        Assert.Equal("Submitted", (await submitted.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Hiring_manager_cannot_write_an_evaluation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scenario = await CreateScenarioAsync(cancellationToken);
        using var client = ClientFor(scenario.HiringManager);

        using var response = await client.PutAsJsonAsync(scenario.EvaluationUri, Draft(null, scenario), cancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static object Draft(int? version, Scenario scenario) => new
    {
        version,
        recommendation = "Yes",
        ratings = scenario.CriterionIds.Select(id => new { criterionId = id, score = (int?)3, evidence = "Explained the trade-off." }),
    };

    private HttpClient ClientFor(User persona)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Persona-Id", persona.Id.ToString());
        return client;
    }

    private async Task<Scenario> CreateScenarioAsync(CancellationToken cancellationToken)
    {
        var criteria = new List<Criterion>
        {
            new() { Name = "Problem solving", Anchor1 = "1", Anchor2 = "2", Anchor3 = "3", Anchor4 = "4", SortOrder = 0 },
            new() { Name = "Communication", Anchor1 = "1", Anchor2 = "2", Anchor3 = "3", Anchor4 = "4", SortOrder = 1 },
        };
        var campaign = new Campaign { Name = "Write test", Position = "Engineer", RequiredEvaluations = 2, Criteria = criteria };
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
        var interviewer = new User { DisplayName = "Interviewer", Role = Role.Interviewer };
        var hiringManager = new User { DisplayName = "Hiring Manager", Role = Role.HiringManager };

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
        db.AddRange(campaign, candidate, interviewer, hiringManager);
        await db.SaveChangesAsync(cancellationToken);

        return new Scenario(
            $"/api/candidates/{candidate.Id}/evaluations/me", [.. criteria.Select(c => c.Id)], interviewer, hiringManager);
    }

    private sealed record Scenario(string EvaluationUri, Guid[] CriterionIds, User Interviewer, User HiringManager);
}
