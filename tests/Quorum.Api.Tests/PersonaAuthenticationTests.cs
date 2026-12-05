using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Api.Data;
using Quorum.Domain;

namespace Quorum.Api.Tests;

public sealed class PersonaAuthenticationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    [InlineData("0199a1b2-0000-7000-8000-000000000000")]
    public async Task Missing_or_unknown_persona_is_rejected(string? personaId)
    {
        using var client = factory.CreateClient();
        if (personaId is not null)
        {
            client.DefaultRequestHeaders.Add("X-Persona-Id", personaId);
        }

        using var response = await client.GetAsync("/api/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Known_persona_gets_role_from_the_database()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = new User { DisplayName = "Test Interviewer", Role = Role.Interviewer };
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Persona-Id", user.Id.ToString());

        var me = await client.GetFromJsonAsync<Dictionary<string, string>>("/api/me", cancellationToken);

        Assert.Equal(user.Id.ToString(), me!["id"]);
        Assert.Equal("Interviewer", me["role"]);
    }
}
