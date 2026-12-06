using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Api.Data;
using Quorum.Domain;

namespace Quorum.Api.Tests;

public sealed class CandidateListTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Only_the_hiring_manager_sees_who_still_owes_an_evaluation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await DemoData.SeedAsync(scope.ServiceProvider.GetRequiredService<QuorumDbContext>(), DateTimeOffset.UtcNow, cancellationToken);
        }

        // Eka Putri: Rizal has submitted, Sari only has a draft.
        Assert.Equal(["Sari Wulandari"], await StillToSubmitAsync(Role.HiringManager, cancellationToken));
        Assert.Empty(await StillToSubmitAsync(Role.Interviewer, cancellationToken));
    }

    private async Task<string[]> StillToSubmitAsync(Role role, CancellationToken cancellationToken)
    {
        Guid viewerId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
            viewerId = db.Users.First(u => u.Role == role).Id;
        }

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Persona-Id", viewerId.ToString());
        var list = await client.GetFromJsonAsync<JsonElement>("/api/candidates", cancellationToken);
        var eka = list.GetProperty("candidates").EnumerateArray().Single(c => c.GetProperty("fullName").GetString() == "Eka Putri");
        return eka.GetProperty("stillToSubmit").EnumerateArray().Select(n => n.GetString()!).ToArray();
    }
}
