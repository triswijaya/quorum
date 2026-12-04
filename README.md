# Quorum

A hiring decision workspace. Interviewers evaluate candidates independently against a shared rubric. A teammate's evaluation stays hidden until you have submitted your own. The hiring manager decides once enough independent evaluations are in, and every decision is traceable.

> Early development. This README is updated as features land.

## Why

- **Independent judgement.** Reviewers who read a colleague's opinion first tend to converge on it. Quorum keeps evaluations sealed until you submit yours.
- **Comparable evidence.** Every interviewer rates the same criteria, and each rating needs written evidence.
- **Traceable decisions.** A decision needs a quorum of evaluations and a rationale. Changing it means superseding it with a reason.

## Tech stack

C# · .NET 10 · Blazor Interactive Server · MudBlazor · ASP.NET Core Web API · EF Core · PostgreSQL · xUnit · bUnit · Testcontainers · GitHub Actions

## Design

The rules Quorum enforces, the API contract, the database schema and the testing approach are described in [docs/design.md](docs/design.md).

All data in this project is fictional.
