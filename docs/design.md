# Quorum: design

Quorum is a hiring decision workspace. This document describes what it does, the rules it enforces, and how it is built. It is kept in step with the code.

- **Stack:** C# · .NET 10 · Blazor Interactive Server · ASP.NET Core Web API · EF Core + Npgsql · PostgreSQL
- **Data:** fictional only. The demo is a sandbox.

---

## 1. Problem

After candidates finish an external assessment, hiring teams still have to turn that evidence into a decision. Three things commonly go wrong:

1. **Anchoring.** Reviewers who read a colleague's opinion first tend to converge on it, so "three reviews" become one opinion.
2. **Inconsistency.** Reviewers write free text about different things, so their reviews can't be compared.
3. **Unclear decisions.** Nobody can say later who decided, on what basis, and how many independent reviews it rested on.

**Job to be done:** help a small hiring team reach a consistent, independent decision on each candidate, with the reasoning written down.

**What this product does not do:** it does not score, rank or assess people. Assessment results come from an external provider and are displayed as received.

## 2. Users

| Persona | Goal | Allowed actions |
|---|---|---|
| Hiring Manager (HM) | Make the final call | Read every *submitted* evaluation; record one decision per candidate |
| Interviewer | Give an independent evaluation | Draft and submit their own evaluation; read teammates' evaluations only once visibility allows (§4) |

The HM does not write evaluations. Any interviewer may evaluate any candidate; there is no assignment feature.

**Sign-in is simulated** (§7): three demo accounts share one password. The demo is a sandbox, not an authenticated production environment.

---

## 3. Domain rules

### 3.1 Invariants

| # | Invariant | Guarded by |
|---|---|---|
| **I1** | **Independence.** An interviewer never receives teammates' evaluations before visibility allows it (§4). | Visibility rule applied in the read query |
| **I2** | A submitted evaluation is immutable. | Domain |
| **I3** | **Evaluation window.** Creating, editing or submitting an evaluation is allowed only while the assessment is `Completed` and no decision has been recorded. | Domain |
| **I4** | **Submission completeness.** Submit requires a rating (1–4) and non-blank evidence for every criterion, plus a recommendation. Drafts may be incomplete. | Domain |
| **I5** | **Decision preconditions.** Only the HM can decide. A decision requires a completed assessment, at least `required_evaluations` submitted evaluations, and a non-blank rationale. | Domain + role check |
| **I6** | **One decision per candidate.** | Domain, unique index as backstop |
| **I7** | **No lost updates.** A save based on a stale copy of an evaluation is rejected, never applied silently. | Version check + EF Core concurrency token (§5) |
| **I8** | Ratings exist only for criteria of the candidate's campaign, at most one per criterion. | Request validation, primary key |

Assessment data is read-only: no endpoint modifies it.

### 3.2 Business rules

| Case | Rule |
|---|---|
| Draft before the assessment is completed | 422 (I3) |
| Incomplete draft | Allowed. Any subset of criteria; rating or evidence may be missing; recommendation optional |
| Submit | Requires a rating and evidence for every criterion and a recommendation (I4). Otherwise 422 with per-criterion errors |
| Whitespace-only evidence | Trimmed on save. Blank becomes `null`, so it counts as missing on submit |
| Unknown or duplicated criterion in the payload | 400 (I8) |
| Recommendation | `StrongNo`, `No`, `Yes`, `StrongYes`. No neutral option, so every reviewer commits to a lean |
| Evaluation after a decision | 409. Unsubmitted drafts stay private and are never counted |
| Missing assessment record | Stage `AwaitingAssessment`, evaluations blocked |

### 3.3 State transitions

**Evaluation** (one per interviewer per candidate)

| From | Command | Result |
|---|---|---|
| none | `SaveDraft(version: null)` | Draft, version 1 |
| Draft vN | `SaveDraft(version: N)` | Draft, version N+1 |
| Draft vN | `Submit(version: N)` | Submitted, version N+1 |
| Draft vN | any write with version ≠ N | 409, nothing changes |
| Submitted | any write | 409 |

**Candidate stage** is derived, never stored. The first matching rule wins:

1. A decision exists → `Decided`
2. Assessment missing or not `Completed` → `AwaitingAssessment`
3. Submitted evaluations < `required_evaluations` → `AwaitingEvaluations`
4. Otherwise → `ReadyForDecision`

---

## 4. Visibility (I1)

An interviewer can see the team's evaluations once they have submitted their own, or once a decision exists. The HM can always see them.

```
canSeeTeam(viewer, candidate) =
    viewer.Role == HiringManager
 || viewer.OwnEvaluation?.Status == Submitted
 || candidate.HasDecision
```

It lives in `Quorum.Domain` as one function. The candidate detail endpoint checks it **before loading teammates' evaluations**, so hidden data is never queried or serialized. Hiding a UI component is never the control.

| Information | HM | Interviewer, can't see team | Interviewer, can see team |
|---|---|---|---|
| Candidate, assessment result, rubric | ✓ | ✓ | ✓ |
| Stage and submitted count ("1 of 2") | ✓ | ✓ | ✓ |
| Own evaluation | n/a | ✓ | ✓ |
| Teammates' drafts | ✗ | ✗ | ✗ |
| Teammates' submitted evaluations | ✓ | ✗ (`null`) | ✓ |
| Decision | ✓ | n/a | ✓ |

Counts are visible: "1 of 2 submitted" carries no opinion.

---

## 5. Concurrency (I6, I7)

Each evaluation has a `version` column that the domain increments on every draft save and on submit, including saves that only change ratings.

1. The client sends the version it last read.
2. The service compares it with the stored version. A mismatch returns 409.
3. `version` is also an EF Core concurrency token, so if two saves pass step 2 at the same moment, the second `SaveChanges` fails and also returns 409.

Two creates of the same evaluation collide on `UNIQUE (candidate_id, reviewer_id)`; two decisions on the same candidate collide on `UNIQUE (candidate_id)`. Both return 409.

In every case the UI reloads the candidate and tells the user what changed.

**Known limit:** a submit and a decision arriving at the same instant are not serialized, so a submit can land just after the decision. With a handful of reviewers per candidate this is unlikely; a per-candidate row lock (`SELECT … FOR UPDATE`) is the fix if it matters.

---

## 6. Architecture

```
Runtime
  Browser ⇄ SignalR ⇄ Quorum.Web ──HTTP──▶ Quorum.Api ──EF Core──▶ PostgreSQL
                       (Blazor Server)        controllers → services
                                                     │ calls rules in
                                                     ▼
                                              Quorum.Domain

Compile-time references
  Quorum.Web     → none of ours; talks to the API over HTTP only
  Quorum.Api     → Quorum.Domain
  Quorum.Domain  → nothing (no EF Core, ASP.NET or Npgsql packages)
```

- **Domain:** entities with behavior (`Evaluation.SaveDraft`, `Evaluation.Submit`, `Decision.Record`) and pure functions (stage, visibility). EF mapping lives in the API with the Fluent API.
- **Api:** feature folders (`Candidates/`, `Evaluations/`, `Decisions/`, `Personas/`, `Auth/`), each with its controller, DTOs and service. `Data/` holds the DbContext, configurations, migrations and seed. No generic repository, CQRS or MediatR.
- **Web:** pages, components and a typed `ApiClient`. Web keeps its own small response records instead of sharing a contracts project.
- **Errors:** built-in ProblemDetails. Domain rule violations are typed exceptions, mapped to a status code in one exception handler.
- **Health:** `/health` with a database check.

---

## 7. Simulated sign-in (sandbox only)

| Concern | Rule |
|---|---|
| Sign-in | `POST /api/auth/login` with an email and the shared demo password (`Auth:DemoPassword`). Returns an opaque bearer token from ASP.NET Core's built-in bearer token handler |
| Who resolves identity | The API. The token carries the user ID and the role the API read from the database at sign-in. The client never sends a role |
| Wrong password or unknown email | 401 with the same message, so the response does not reveal which accounts exist |
| Missing, expired or invalid token | 401, never a default user. The Web signs the user out and shows the sign-in page |
| Where the Web keeps the token | A scoped `AuthState` (one per Blazor circuit), also saved in encrypted session storage so a refresh does not sign the user out. The typed `ApiClient` sets the `Authorization` header on each request |
| Tests | The `Testing` environment also accepts `X-Persona-Id`, so tests can act as any user without a token. No other environment does |
| Limit | One shared password and a short-lived opaque token. No registration, password hashing or refresh |
| Production path | Microsoft Entra ID, not built |

---

## 8. API

All bodies are JSON, enums are strings, times are ISO-8601 UTC. Every request except `/api/auth/login`, `/api/personas` and `/health` requires a bearer token.

| Method | Route | Who | Success |
|---|---|---|---|
| POST | `/api/auth/login` | anonymous | 200 token, 401 |
| GET | `/api/personas` | anonymous (the demo accounts on the sign-in page) | 200 |
| GET | `/api/me` | any | 200 |
| GET | `/api/candidates` | any | 200 |
| GET | `/api/candidates/{id}` | any | 200 |
| PUT | `/api/candidates/{id}/evaluations/me` | Interviewer | 201 created / 200 updated |
| POST | `/api/candidates/{id}/evaluations/me/submit` | Interviewer | 200 |
| POST | `/api/candidates/{id}/decision` | HM | 201 |
| GET | `/health` | anonymous | 200 / 503 |

Evaluation routes use `/me`, so no endpoint accepts another person's evaluation ID.

```
SaveEvaluationRequest   { version: int?, recommendation?, ratings: { criterionId, score?, evidence? }[] }
SubmitEvaluationRequest { version: int }
RecordDecisionRequest   { outcome: Advance | Hold | Reject, rationale: string }

CandidateList   { campaignName, requiredEvaluations, candidates: CandidateRow[] }
CandidateRow    { id, fullName, stage, submittedCount, requiredCount, outcome, myEvaluationStatus }
CandidateDetail { id, fullName, email, assessment, stage, submittedCount, requiredCount, evaluationWindowOpen,
                  criteria, myEvaluation, teamVisible, teamEvaluations (null when hidden), decision }
```

| Status | When |
|---|---|
| 400 | Invalid request: ranges, lengths, unknown or duplicate criterion, blank rationale |
| 401 | Missing or unknown persona |
| 403 | Role not allowed (an Interviewer deciding, the HM evaluating) |
| 404 | Candidate not found |
| 409 | Stale version, evaluation already submitted, evaluation after a decision, decision already recorded |
| 422 | Assessment not completed, incomplete submit, not enough submitted evaluations |

The version travels in the request body, not in an ETag header, because it belongs to the one evaluation being edited, not to the whole candidate resource.

---

## 9. Database

snake_case names, `uuid` keys generated by the app, `timestamptz` in UTC, enums stored as text.

| Table | Key columns | Constraints |
|---|---|---|
| `campaigns` | id, name, position, required_evaluations | |
| `criteria` | id, campaign_id, name, anchor1..anchor4, sort_order | FK campaign |
| `candidates` | id, campaign_id, full_name, email | FK campaign |
| `assessment_results` | id, candidate_id, provider, status, payload jsonb, completed_at | FK candidate, UNIQUE (candidate_id) |
| `users` | id, display_name, role | |
| `evaluations` | id, candidate_id, reviewer_id, status, recommendation, version, updated_at, submitted_at | FK candidate, FK user, UNIQUE (candidate_id, reviewer_id) |
| `evaluation_ratings` | evaluation_id, criterion_id, score, evidence | PK (evaluation_id, criterion_id), cascade from evaluation, FK criterion |
| `decisions` | id, candidate_id, outcome, rationale, decided_by, decided_at | FK candidate, FK user, UNIQUE (candidate_id) |

Rules live in the domain; the database keeps only foreign keys and the uniqueness backstops above. Deleting a user or criterion is restricted, so history is never removed by accident.

**Seed:** one campaign with four criteria (required evaluations = 2), eight candidates covering every stage, one HM and two interviewers. Applied in Development when the database is empty. Evaluations and the decision are created through the domain methods, so the seed follows the same rules as the API. Tests create their own data.

---

## 10. Testing

**Domain (xUnit):**
- `canSeeTeam` for HM, no evaluation, draft, submitted, decided.
- Submit twice and save after submit are rejected.
- Missing rating, blank evidence or missing recommendation make a submit incomplete.
- Evaluation window and decision preconditions.
- Every save increments the version, including rating-only changes.

**API integration (Testcontainers PostgreSQL):**
- Missing token → 401. Wrong password or unknown email → 401. A sign-in token identifies the user.
- Only the hiring manager sees which interviewers still owe an evaluation.
- **Hidden team:** before interviewer A submits, the candidate response does not contain interviewer B's evidence text; after A submits, it does.
- Saving with a stale version → 409.
- Submitting an incomplete evaluation → 422.

---

## 11. Screens

- **Sign in `/signin`:** email and password, plus the demo accounts as one-click buttons.
- **Overview `/overview` (HM):** a count per pipeline stage, the candidates waiting for a decision and the interviewers still to submit. The HM starts here.
- **My tasks `/tasks` (interviewer):** evaluations to start or finish, and the ones already submitted. The interviewer starts here.
- **Candidates `/candidates`:** table with stage, evaluations in, and the next step; search by name or email and a stage or outcome filter, both kept in the URL.
- **Candidate `/candidates/{id}`:** hiring progress, the next step, assessment result and rubric; the interviewer's evaluation form (save draft, submit) or the HM's decision panel; team evaluations side by side when visible, with a flag when scores differ by 2 or more points or recommendations are mixed. The flag is descriptive only.
- Sidebar: campaign name, navigation with the number of tasks waiting, and sign out. Pages show loading and error states.

## 12. Not built

Real identity provider, registration, interviewer assignment, multiple campaigns in the UI, campaign or criteria management, changing a recorded decision, audit history, paging and server-side search, any scoring, ranking or AI analysis of people, automated decisions, CV parsing, email, scheduling, MAUI, microservices, CQRS/MediatR, generic repositories.
