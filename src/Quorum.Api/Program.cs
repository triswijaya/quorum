using Microsoft.EntityFrameworkCore;
using Quorum.Api.Data;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Quorum")
    ?? throw new InvalidOperationException(
        "Connection string 'Quorum' is not configured. See README: Local setup.");

builder.Services.AddDbContext<QuorumDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.Run();
