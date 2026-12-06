using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Quorum.Api.Data;
using Quorum.Api.Errors;
using Quorum.Api.Personas;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Quorum")
    ?? throw new InvalidOperationException(
        "Connection string 'Quorum' is not configured. See README: Local setup.");

builder.Services.AddDbContext<QuorumDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks().AddDbContextCheck<QuorumDbContext>();
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

if (!builder.Environment.IsProduction())
{
    builder.Services
        .AddAuthentication(PersonaAuthenticationHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, PersonaAuthenticationHandler>(PersonaAuthenticationHandler.SchemeName, null);
}

// Every endpoint requires a persona unless it opts out with [AllowAnonymous].
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();

// shortcut: migrations run at startup outside Production; a real deployment would apply them in the release pipeline.
if (!app.Environment.IsProduction())
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<QuorumDbContext>();
    await db.Database.MigrateAsync();

    if (app.Environment.IsDevelopment())
    {
        await DemoData.SeedAsync(db, DateTimeOffset.UtcNow);
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();

app.Run();
