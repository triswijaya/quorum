# Quorum

A hiring decision workspace. Interviewers evaluate candidates independently against a shared rubric. A teammate's evaluation stays hidden until you have submitted your own. The hiring manager decides once enough independent evaluations are in, and records the decision with a rationale.

> Early development. This README is updated as features land.

## Why

- **Independent judgement.** Reviewers who read a colleague's opinion first tend to converge on it. Quorum keeps evaluations sealed until you submit yours.
- **Comparable evidence.** Every interviewer rates the same criteria, and each rating needs written evidence.
- **Grounded decisions.** A decision needs a quorum of submitted evaluations and a written rationale.

## Tech stack

C# · .NET 10 · Blazor Interactive Server · ASP.NET Core Web API · EF Core · PostgreSQL · xUnit · Testcontainers · GitHub Actions

## Design

The rules Quorum enforces, the API contract, the database schema and the testing approach are described in [docs/design.md](docs/design.md).

All data in this project is fictional.

## Local setup

Requirements: .NET 10 SDK and Docker.

1. Start PostgreSQL:
   ```bash
   cp .env.example .env        # then set your own POSTGRES_PASSWORD
   docker compose up -d --wait
   ```
2. Point the API at it (stored in user secrets, outside the repo):
   ```bash
   dotnet user-secrets set "ConnectionStrings:Quorum" \
     "Host=localhost;Port=5433;Database=quorum;Username=quorum;Password=<your POSTGRES_PASSWORD>" \
     --project src/Quorum.Api
   ```
3. Restore local tools:
   ```bash
   dotnet tool restore
   ```
4. Run the API and the web app, each in its own terminal:
   ```bash
   dotnet run --project src/Quorum.Api --launch-profile http
   dotnet run --project src/Quorum.Web --launch-profile http
   ```
   In Development the API applies migrations and seeds demo data on startup (skipped when data exists). Open http://localhost:5009 and sign in with a demo account (the sign-in page lists them and the shared password). The Hiring manager starts on the Overview, an Interviewer on My tasks.

   If you ran an earlier version, reset the local database first so the seed can add the demo accounts: `docker compose down -v`, then `docker compose up -d`.

## Tests

```bash
dotnet test
```

Integration tests start their own PostgreSQL container, so Docker must be running. They do not touch the local development database.
