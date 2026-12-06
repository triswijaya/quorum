# Quorum

A hiring decision workspace. Interviewers evaluate candidates independently against a shared rubric. A teammate's evaluation stays hidden until you have submitted your own. The hiring manager decides once enough independent evaluations are in, and records the decision with a rationale.

Built as a sandbox: every name and result is fictional, and sign-in uses three demo accounts. What it deliberately leaves out is listed in [docs/design.md](docs/design.md#12-not-built).

## Why

- **Independent judgement.** Reviewers who read a colleague's opinion first tend to converge on it. Quorum keeps evaluations sealed until you submit yours.
- **Comparable evidence.** Every interviewer rates the same criteria, and each rating needs written evidence.
- **Grounded decisions.** A decision needs a quorum of submitted evaluations and a written rationale.

## What it looks like

| | |
|---|---|
| ![Sign in with demo accounts](docs/screenshots/sign-in.jpg) | ![Overview for the hiring manager](docs/screenshots/overview.jpg) |
| **Sign in.** Three demo accounts share one password. | **Overview (hiring manager).** Candidates per stage, who is waiting for a decision, and which interviewers still owe an evaluation. |
| ![Evaluation comparison and decision](docs/screenshots/candidate-comparison.jpg) | ![An interviewer's evaluation form](docs/screenshots/evaluation-form.jpg) |
| **Candidate (hiring manager).** Submitted evaluations side by side, with the average per criterion. Mixed recommendations and score gaps of 2 or more points are flagged, never decided for you. | **Evaluation (interviewer).** A score, written evidence and a recommendation for each criterion. Teammates' evaluations stay sealed until you submit your own. |

## What works

**Interviewer**
- Starts on *My tasks*: evaluations to start or finish, and the ones already submitted.
- Scores each rubric criterion from 1 to 4 with written evidence, picks a recommendation, saves a draft and submits.
- Sees teammates' evaluations only after submitting their own.

**Hiring manager**
- Starts on *Overview*: candidates per stage and who is waiting on whom.
- Reads every submitted evaluation side by side.
- Records one decision (Advance, Hold, Reject) with a rationale, once enough independent evaluations are in.

**Both**
- Search candidates by name or email and filter by stage or decision outcome. The filter is kept in the URL.
- Sign in and out; a refresh keeps the session.

## Design decisions

- **Independence is enforced in the API, not the UI.** `TeamVisibility.CanSeeTeam` runs before teammates' evaluations are loaded, so hidden evidence is never queried or serialized. A test checks that the response does not contain a teammate's text. The list of interviewers who still owe an evaluation is only filled in for the hiring manager.
- **The stage is derived, never stored.** It follows from the assessment, the number of submitted evaluations and whether a decision exists, so it cannot drift out of step with them.
- **A stale save is rejected, never applied.** Each evaluation has a `version`. The domain compares the version the client last read, and the same column is an EF Core concurrency token, so two saves that race also end in a 409.
- **Known limit:** a submit and a decision arriving at the same instant are not serialized. A per-candidate row lock (`SELECT … FOR UPDATE`) would fix it.
- **Rules live in `Quorum.Domain`, which has no packages.** Rule violations are typed exceptions that one handler in the API turns into 400, 409 or 422 problem responses.
- **The web app talks to the API over HTTP only.** It keeps its own small response records and does not reference the domain, so the UI cannot skip a rule.
- **Tests use a real PostgreSQL container** (Testcontainers) in a `Testing` environment, so unique indexes and the concurrency token behave as they do in development, and local user secrets cannot point the tests at your dev database.
- **Sign-in is simulated.** One shared demo password and ASP.NET Core's built-in bearer token; the role is read from the database, never sent by the client. Real identity (Microsoft Entra ID) is not built.
- **Scores describe, they do not decide.** A score gap of 2 or more points and mixed recommendations are flagged. Nothing is ranked or decided automatically.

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

   Demo accounts (password `quorum-demo`):

   | Account | Role |
   |---|---|
   | maya@quorum.example | Hiring manager |
   | rizal@quorum.example | Interviewer |
   | sari@quorum.example | Interviewer |

## Tests

```bash
dotnet test
```

Integration tests start their own PostgreSQL container, so Docker must be running. They do not touch the local development database.
