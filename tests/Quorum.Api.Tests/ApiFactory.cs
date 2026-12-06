using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Quorum.Api.Tests;

/// <summary>Hosts the API in memory against a throwaway PostgreSQL container.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17").Build();

    public async ValueTask InitializeAsync()
    {
        try
        {
            await _database.StartAsync();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "The integration tests start a PostgreSQL container, but Docker is not reachable. Start Docker (Docker Desktop or the Docker engine) and run the tests again.", ex);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            // Not Development, so local user secrets cannot point the tests at the dev database.
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:Quorum", _database.GetConnectionString());

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}
