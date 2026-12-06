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

## Run it locally

**You need:** the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (10.0.100 or newer, check with `dotnet --version`), [Docker](https://docs.docker.com/get-started/get-docker/) running (with the `docker compose` command, included in Docker Desktop), and these ports free: 5433 (database), 5180 (API), 5009 (web app). No other setup: the local database password and the connection string already match.

Run these from the repository root. Each `dotnet run` needs its own terminal, and the first one must stay open.

1. Start PostgreSQL:
   ```bash
   docker compose up -d --wait
   ```
2. Start the API (first terminal). It applies the migrations and loads the demo data on startup:
   ```bash
   dotnet run --project src/Quorum.Api --launch-profile http
   ```
   Wait for `Now listening on: http://localhost:5180`. Opening http://localhost:5180/health should say `Healthy`.
3. Start the web app (second terminal). It opens your browser at http://localhost:5009 (if it does not, open that address yourself):
   ```bash
   dotnet run --project src/Quorum.Web --launch-profile http
   ```
4. Sign in with a demo account. The sign-in page lists them, and you can click one:

   | Account | Role | Starts on |
   |---|---|---|
   | maya@quorum.example | Hiring manager | Overview |
   | rizal@quorum.example | Interviewer | My tasks |
   | sari@quorum.example | Interviewer | My tasks |

   The password is `quorum-demo`. To see the blind evaluation, submit an evaluation as one interviewer, then sign in as the other: the first one's evaluation stays sealed until the second submits.

To stop, press Ctrl+C in both terminals, then `docker compose stop` (the data is kept). To start from clean demo data: `docker compose down -v`, then step 1 again.

### If something goes wrong

| What you see | Why, and what to do |
|---|---|
| `docker: command not found`, or `Cannot connect to the Docker daemon` | Docker is not installed or not running. Start Docker Desktop (or the Docker engine) and repeat step 1. |
| `Bind for ...:5433 failed: port is already allocated` | Another program uses that port. Find it with `lsof -i :5433` (macOS, Linux) or `netstat -ano \| findstr :5433` (Windows) and stop it. The same goes for 5180 and 5009. |
| `A compatible .NET SDK was not found` | Install the .NET 10 SDK. `global.json` accepts 10.0.100 or newer. |
| The sign-in page says the API is not reachable | The API in step 2 is not running yet (or stopped). Start it, then reload the page. |
| The API stops with `Cannot set up the database: Failed to connect to 127.0.0.1:5433` | PostgreSQL is not running. Repeat step 1, then start the API again. |
| The API stops with `password authentication failed`, or sign-in rejects every demo account | The database volume is from an earlier version or another password. Run `docker compose down -v`, then steps 1 and 2 again. |
| The API logs one `fail:` line about `__EFMigrationsHistory` on its first start | Normal. The empty database has no migration history yet, and the API creates it right after. |
| You use your own password in a `.env` file | Also run `dotnet user-secrets set "ConnectionStrings:Quorum" "Host=127.0.0.1;Port=5433;Database=quorum;Username=quorum;Password=<your password>" --project src/Quorum.Api` so the API uses it. |

## Tests

```bash
dotnet test
```

Docker must be running: the integration tests start their own PostgreSQL container (the first run downloads the `postgres:17` image, so it needs internet and takes a minute longer). They do not touch the local development database.
