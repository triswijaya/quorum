using Microsoft.EntityFrameworkCore;
using Quorum.Api.Data;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Quorum")
    ?? throw new InvalidOperationException(
        "Connection string 'Quorum' is not configured. See README: Local setup.");

builder.Services.AddDbContext<QuorumDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks().AddDbContextCheck<QuorumDbContext>();
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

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
    app.MapOpenApi();
}

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
