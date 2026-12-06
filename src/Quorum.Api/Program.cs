using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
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

// Callers sign in at /api/auth/login and send the token they get as "Authorization: Bearer ...".
// Tests also accept the X-Persona-Id header, so they can act as any user without a token.
if (builder.Environment.IsEnvironment("Testing"))
{
    const string Smart = "Smart";
    builder.Services
        .AddAuthentication(Smart)
        .AddPolicyScheme(Smart, null, options => options.ForwardDefaultSelector = context =>
            context.Request.Headers.ContainsKey("Authorization")
                ? BearerTokenDefaults.AuthenticationScheme
                : PersonaAuthenticationHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, PersonaAuthenticationHandler>(PersonaAuthenticationHandler.SchemeName, null)
        .AddBearerToken();
}
else
{
    builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme).AddBearerToken();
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
    try
    {
        await db.Database.MigrateAsync();
    }
    catch (Npgsql.NpgsqlException ex)
    {
        app.Logger.LogCritical("Cannot set up the database: {Message}. Start it with `docker compose up -d --wait`; if the password is wrong, run `docker compose down -v` first.", ex.Message);
        Environment.Exit(1);
    }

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
