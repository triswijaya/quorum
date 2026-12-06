using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Api.Data;

namespace Quorum.Api.Tests;

public sealed class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "quorum-demo";

    [Fact]
    public async Task Signing_in_returns_a_token_that_identifies_the_user()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
            db.Users.Add(new User { DisplayName = "Login Tester", Email = "login@quorum.example", Role = Quorum.Domain.Role.Interviewer });
            await db.SaveChangesAsync(cancellationToken);
        }

        using var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = " Login@Quorum.example ", password = Password }, cancellationToken);
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("accessToken").GetString();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var me = await client.GetFromJsonAsync<Dictionary<string, string>>("/api/me", cancellationToken);

        Assert.Equal("Login Tester", me!["displayName"]);
        Assert.Equal("login@quorum.example", me["email"]);
        Assert.Equal("Interviewer", me["role"]);
    }

    [Theory]
    [InlineData("login@quorum.example", "wrong")]
    [InlineData("nobody@quorum.example", Password)]
    public async Task Wrong_credentials_are_rejected(string email, string password)
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
