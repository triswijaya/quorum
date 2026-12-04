# Quorum: design

Quorum is a hiring decision workspace. This document describes what it does, the rules it enforces, and how it is built. It is kept in step with the code.

- **Stack:** C# · .NET 10 · Blazor Interactive Server · MudBlazor · ASP.NET Core Web API · EF Core + Npgsql · PostgreSQL
- **Data:** fictional only. The demo is a sandbox.

---

## 1. Problem

After candidates finish an external assessment, hiring teams still have to turn that evidence into a decision. Three things commonly go wrong:

1. **Anchoring.** Reviewers who read a colleague's opinion first tend to converge on it, so "three reviews" become one opinion.
2. **Inconsistency.** Reviewers write free text about different things, so their reviews can't be compared.
3. **No history.** Nobody can say later who decided what, when, and on what evidence.

**Job to be done:** help a small hiring team reach a consistent, independent and traceable decision on each candidate.

**What this product does not do:** it does not score, rank or assess people. Assessment results come from an external provider and are displayed as received.

## 2. Users

| Persona | Goal | Allowed actions |
|---|---|---|
| Hiring Manager (HM) | Make the final call | Read every *submitted* evaluation; record a decision; supersede it with a reason |
| Interviewer | Give an independent evaluation | Draft and submit their own evaluation; read teammates' evaluations only once visibility allows (§5) |

The HM does not write evaluations. Any interviewer may evaluate any candidate in the campaign; there is no assignment feature.

**Identity is simulated** (§9). The public demo is a sandbox, not an authenticated production environment.

## 3. Success metrics

These are the measures a production version would track. The app does not report them yet.

- Median time from assessment completed to decision.
- Share of decisions made with at least the required number of independent evaluations (enforced: 100%).
- Disagreement rate per campaign.

---

## 4. Domain rules

### 4.1 Invariants

| # | Invariant | Primary guard | Backstop |
|---|---|---|---|
| **I1** | **Independence.** Information derived from teammates' evaluations is never sent to an interviewer before visibility allows it, through any endpoint (§5). | Visibility predicate applied in every read query | Leak tests (§12) |
| **I2** | A submitted evaluation is immutable. | Domain | Conditional write (§6) |
| **I3** | **Evaluation window.** Creating, editing or submitting an evaluation is allowed only while the assessment is `Completed` *and* no decision has been recorded. | Domain, checked under the candidate lock | |
| **I4** | **Submission completeness.** Submit requires a rating (1–4) and non-blank evidence for *every* criterion of the campaign, plus a recommendation. Drafts may be incomplete. | Domain | |
| **I5** | **Decision preconditions.** Only the HM can decide. A decision requires a completed assessment, at least `required_evaluations` submitted evaluations, and a non-blank rationale. | Domain + authorization policy | |
| **I6** | **One active decision.** A new decision must name the active decision it replaces (or none). It supersedes that decision with a reason. | Domain, under the candidate lock | Partial unique index |
| **I7** | **No lost updates.** A write based on stale data is rejected, never applied silently. This covers rating changes. | Version / expected-ID check under the candidate lock | Unique constraints |
| **I8** | **Audit atomicity.** Each audited change and its audit event commit or roll back together. | One transaction per command | Atomicity tests |
| **I9** | **Assessment is read-only.** No endpoint modifies assessment data. | No write endpoints exist | Route test |
| **I10** | **Campaign integrity.** Ratings exist only for criteria of the candidate's own campaign, at most one per criterion. | Request validation | Composite foreign keys + primary key |

### 4.2 Business rules

| Case | Rule |
|---|---|
| Draft before the assessment is completed | Rejected: 422 `assessment_not_completed` (I3) |
| Incomplete draft | Allowed. Any subset of criteria; rating or evidence may be missing; recommendation optional |
| Submit | Requires a rating and evidence for every criterion (I4). Otherwise 422 `evaluation_incomplete`, with per-criterion errors |
| Whitespace-only evidence | Trimmed on save. Blank becomes `null`, so it counts as missing on submit |
| Criterion from another campaign, unknown, or duplicated in the payload | 400 `validation_failed` (I10) |
| Recommendation | Optional on a draft, required on submit. Values: `StrongNo`, `No`, `Yes`, `StrongYes`. No neutral option, so every reviewer commits to a lean |
| Evaluation after a decision | Rejected. Recording a decision closes the window (I3). Unsubmitted drafts stay private and read-only, and are never counted |
| Stage and disagreement after a decision | Frozen, because no further submissions are possible |
| Superseding a decision | `expectedActiveDecisionId` must equal the current active decision, or be `null` if there is none. Mismatch → 409 `decision_changed` |
| Missing assessment record | Status `NotReceived`, stage `AwaitingAssessment`, evaluations blocked |
| Rationale and supersede reason | Rationale required for every decision; supersede reason required when replacing. Both trimmed and non-blank |
| Disagreement | A criterion is flagged when submitted ratings differ by 2 or more (max − min ≥ 2). Computed only when at least 2 evaluations are submitted |

### 4.3 State transitions

**Evaluation** (one per interviewer per candidate)

| From | Command | Conditions (checked in this order) | Result | Audit event |
|---|---|---|---|---|
| none | `SaveDraft(version: null)` | assessment completed (422) → no decision (409) → valid payload (400) | Draft, version 1 | none |
| Draft vN | `SaveDraft(version: N)` | as above → version matches (409) | Draft, version N+1 | none |
| Draft vN | `Submit(version: N)` | assessment completed (422) → no decision (409) → version matches (409) → complete (422) | Submitted, version N+1 | `EvaluationSubmitted` |
| Submitted | any write | | 409 `evaluation_submitted` | none |
| none | `SaveDraft(version: N)` | | 409 `stale_version` (the row doesn't exist) | none |
| exists | `SaveDraft(version: null)` | | 409 `stale_version` (created elsewhere, e.g. another tab) | none |

**Decision**

| From | Command | Conditions | Result | Audit events |
|---|---|---|---|---|
| no active | `Decide(expected: null)` | HM (403) → assessment completed + quorum (422) → valid payload (400) | Active D1 | `DecisionRecorded` |
| Active D1 | `Decide(expected: D1, supersedeReason)` | HM → expected = D1 (409) → valid payload | D1 Superseded, D2 Active | `DecisionSuperseded`, `DecisionRecorded` |
| Active D1 | `Decide(expected: null or ≠ D1)` | | 409 `decision_changed` + current `activeDecisionId` | none |

**Candidate stage** is derived and never stored. The first matching rule wins, so the result is deterministic:

1. An active decision exists → `Decided`
2. Assessment missing or not `Completed` → `AwaitingAssessment`
3. Submitted evaluations < `required_evaluations` → `AwaitingEvaluations`
4. Otherwise → `ReadyForDecision`

---

## 5. Visibility (I1)

**Predicate:** an interviewer can see the team's evaluations if they have submitted their own **or** a decision exists (the window is closed, so there is nothing left to anchor). The HM can always see them.

```
canSeeTeam(viewer, candidate) =
    viewer.Role == HiringManager
 || viewer.OwnEvaluation?.Status == Submitted
 || candidate.HasActiveDecision
```

It lives in `Quorum.Domain` as one function. Every read endpoint applies it **in the query**, so hidden data is never loaded and never serialized. Hiding a UI component is never the control.

| Information | HM | Interviewer, can't see team | Interviewer, can see team |
|---|---|---|---|
| Candidate profile, assessment result, rubric | ✓ | ✓ | ✓ |
| Stage, submitted count, required count | ✓ | ✓ | ✓ |
| Own evaluation (incl. its `version`) | n/a | ✓ | ✓ |
| Teammates' **drafts** (any field, existence, ID) | ✗ | ✗ | ✗ |
| Teammates' submitted evaluations (ratings, evidence, recommendation, reviewer name, submitted time) | ✓ | ✗ (`null`) | ✓ |
| Teammates' evaluation IDs and versions | ✗ | ✗ | ✗ |
| Disagreement flags (list and detail) | ✓ | ✗ (`null`) | ✓ |
| Active decision (outcome, rationale, decider) | ✓ | n/a (can't exist while hidden) | ✓ |
| Superseded decisions | ✓ | n/a | ✓ |
| Audit events | ✓ | ✗ (empty list) | ✓ |

Notes:
- **Counts are visible.** "1 of 2 submitted" carries no opinion. Stage, which drives the workspace, is derived from counts only.
- **Audit payloads never contain evaluation content or rationale** (§8). This keeps the events table harmless even if visibility rules change.
- **The list endpoint applies the predicate per row.** One response can contain both visible and hidden rows.
- **No endpoint accepts another person's evaluation ID** (all evaluation routes use `/me`), so IDs can't be enumerated.

---

## 6. Concurrency and transactions (I6, I7, I8)

**One mechanism, two parts, chosen for simplicity:**

1. **Serialize writes per candidate.** Every write command runs in one transaction that first locks the candidate row (`SELECT … FROM candidates WHERE id = @id FOR UPDATE`). Two writes on the same candidate therefore run one after the other. Writes on different candidates don't block each other.
2. **Detect stale clients.** Inside the lock, compare what the client last saw with what is stored:
   - **Evaluation:** the client sends `version`. The app increments `evaluations.version` on every draft save and on submit, *always updating the parent row*, even when only child ratings changed. Rating changes therefore always bump the version.
   - **Decision:** the client sends `expectedActiveDecisionId`.

**Why not PostgreSQL `xmin`:** `xmin` changes only when the parent row is rewritten, and ratings live in a child table. An explicit version column that the app always bumps is simpler and visible in the schema.

**Why a lock and not only optimistic checks:** the decision-closes-the-window rule (I3) spans two tables, evaluations and decisions. A per-candidate lock makes "submit vs decide" atomic without clever SQL. Contention is negligible, since a few reviewers touch a candidate over days. Revisit if write volume per candidate ever becomes high.

| Scenario | Outcome |
|---|---|
| Two tabs save the same draft (both send version N) | First → N+1 (200). Second → 409 `stale_version` with `currentVersion` |
| Draft save vs submit, both from version N | Whichever locks first wins. The other gets 409: `stale_version`, or `evaluation_submitted` if the submit won |
| Two creates of the same evaluation (both `version: null`) | First → 201. Second → 409 `stale_version`. `UNIQUE (candidate_id, reviewer_id)` is the backstop |
| Two concurrent submits | First → 200. Second → 409 `evaluation_submitted` |
| Submit vs decision at the same moment | Serialized by the lock. If the decision is first, submit gets 409 `evaluation_window_closed`. If submit is first, it counts and the decision sees it |
| Two first decisions | First → 201. Second → 409 `decision_changed`. The partial unique index is the backstop |
| HM supersedes a decision they haven't seen | `expectedActiveDecisionId` is stale → 409 `decision_changed` with the current ID. The UI reloads and shows it |

**Transaction boundary:** one command equals one transaction. It locks the candidate, loads state, calls the domain method, writes the row, its ratings and the audit event, then commits. Read endpoints use no explicit transaction.

---

## 7. Architecture

```
Runtime
  Browser ⇄ SignalR ⇄ Quorum.Web ──HTTP──▶ Quorum.Api ──EF Core──▶ PostgreSQL
                       (Blazor Server)            controllers → command/query services
                                                          │ calls rules in
                                                          ▼
                                                   Quorum.Domain

Compile-time references
  Quorum.Web     → (none of ours; talks to the API over HTTP only)
  Quorum.Api     → Quorum.Domain
  Quorum.Domain  → nothing (no EF Core, ASP.NET, Blazor or Npgsql packages)
```

- **Domain:**
  - Entities with behavior (`Evaluation.SaveDraft`, `Evaluation.Submit`, `Decision.Supersede`).
  - Pure functions: stage, visibility, disagreement.
  - Persistence-ignorant. EF mapping is done with Fluent API inside `Api/Data`, and the only concession is private parameterless constructors.
- **Api:**
  - Feature folders (`Candidates/`, `Evaluations/`, `Decisions/`, `Campaigns/`, `Personas/`).
  - Each feature holds its controller, DTOs, and a service with the transaction and authorization.
  - `Data/` holds the DbContext, configurations, migrations and seeding.
  - No generic repository, CQRS, MediatR or event bus.
- **Web:**
  - Pages, components and a typed `ApiClient`.
  - Web keeps its own small response records rather than sharing a contracts project. That duplication is accepted; revisit if drift causes bugs.
- **Time:** `TimeProvider` is injected, so tests control "now". All timestamps are UTC `timestamptz`.
- **IDs:** UUID v7 (`Guid.CreateVersion7()`), generated by the app.
- **Errors:** `AddProblemDetails` plus one exception handler that maps domain errors to the codes in §10.
- **OpenAPI:** the built-in `Microsoft.AspNetCore.OpenApi` package, served in Development only.
- **Health:** `/health` with a DbContext check.

## 8. Audit (I8)

- **Events:**
  - `EvaluationSubmitted { evaluationId, reviewerId }`
  - `DecisionRecorded { decisionId, outcome }`
  - `DecisionSuperseded { decisionId, supersededById }`
- **Draft saves are not audited.** A draft is private work in progress. Its latest state plus `updated_at` is enough, and logging every keystroke-save would store content nobody needs.
- **Payloads hold IDs and enums only. They never hold ratings, evidence, recommendations or rationale.** Content lives in its own table and follows §5.
- Written by the same command transaction as the change.
- **Scope of the claim:** this is application-level history. It is not tamper-proof and makes no regulatory-compliance claim.

---

## 9. Simulated identity (sandbox only)

| Concern | Rule |
|---|---|
| Who resolves identity | The API. The `X-Persona-Id` header carries a user **ID** only. The API looks it up in `users` and builds the claims (including role) from the database. The client never sends a role |
| Unknown, missing or malformed persona | 401. Never silently a default user |
| Where the Web keeps the persona | A `PersonaState` service registered as **scoped**, which in Blazor Server means one per circuit. It is persisted per browser tab in `ProtectedSessionStorage`. No static or singleton mutable state |
| How the header is attached | The typed `ApiClient` is resolved in the circuit's scope and receives that circuit's `PersonaState`. It sets the header on each request it builds. **No `DelegatingHandler` is used for identity**, because `IHttpClientFactory` handlers live in their own DI scope and would not see the circuit's state |
| Switching persona | Saves the new ID, then `NavigateTo(currentUri, forceLoad: true)`. This creates a fresh circuit, so no stale data survives |
| Persona list for the switcher | `GET /api/personas` (anonymous). Exists only when dev auth is enabled |
| Environments | The dev auth handler is registered only when `DevAuth:Enabled = true`. **Startup fails** if that flag is true in the `Production` environment |
| Public demo | Runs as environment `Demo`, with a permanent banner: *"Sandbox with fictional data. Persona switching is not authentication."* |
| Production path | Microsoft Identity Platform (Entra ID), not built |

---

## 10. API contract

All bodies are JSON. Enums are strings. Times are ISO-8601 UTC. Every request except `/api/personas` and `/health` requires `X-Persona-Id`.

### Endpoints

| Method | Route | Who | Success |
|---|---|---|---|
| GET | `/api/personas` | anonymous (sandbox) | 200 `PersonaDto[]` |
| GET | `/api/me` | any | 200 `PersonaDto` |
| GET | `/api/campaigns` | any | 200 `CampaignDto[]` |
| GET | `/api/campaigns/{id}/candidates` | any | 200 `CandidatePageDto` |
| GET | `/api/candidates/{id}` | any | 200 `CandidateDetailDto` |
| PUT | `/api/candidates/{id}/evaluations/me` | Interviewer | 201 created, or 200 updated: `MyEvaluationDto` |
| POST | `/api/candidates/{id}/evaluations/me/submit` | Interviewer | 200 `MyEvaluationDto` |
| POST | `/api/candidates/{id}/decisions` | HM | 201 `DecisionDto` |
| GET | `/api/candidates/{id}/events` | any | 200 `AuditEventDto[]` (filtered by §5) |
| GET | `/health` | anonymous | 200 / 503 |

### Request DTOs and validation

```
SaveEvaluationRequest
  version:        int?      null = create; otherwise the version last read
  recommendation: Recommendation?           StrongNo | No | Yes | StrongYes
  ratings:        RatingInput[]             0..n, criterionId unique, each in the candidate's campaign
RatingInput
  criterionId:    Guid
  rating:         int?      1..4
  evidence:       string?   trimmed; blank → null; max 2000 chars
  (a RatingInput with both rating and evidence null is dropped)

SubmitEvaluationRequest
  version:        int       required

RecordDecisionRequest
  outcome:                 Outcome          Advance | Hold | Reject
  rationale:               string           required, trimmed non-blank, max 2000
  expectedActiveDecisionId: Guid?           null when no decision exists yet
  supersedeReason:         string?          required iff expectedActiveDecisionId != null; trimmed non-blank, max 500

Candidate list query
  search    string?   max 100; matches full name or email, case-insensitive
  stage     Stage?    AwaitingAssessment | AwaitingEvaluations | ReadyForDecision | Decided
  page      int       ≥1, default 1
  pageSize  int       1..100, default 25
  sort      string    name | -name | assessmentCompletedAt | -assessmentCompletedAt (default name)
```

### Response DTOs

```
PersonaDto          { id, displayName, role: HiringManager | Interviewer }
CampaignDto         { id, name, position, requiredEvaluations }
CandidatePageDto    { items: CandidateRowDto[], total, page, pageSize,
                      stageCounts: { AwaitingAssessment, AwaitingEvaluations, ReadyForDecision, Decided } }
                      -- stageCounts covers the whole campaign, ignoring search/stage filters
CandidateRowDto     { id, fullName, email, stage, submittedCount, requiredCount,
                      myEvaluationStatus: NotStarted | Draft | Submitted | null (HM),
                      hasDisagreement: bool | null (hidden),
                      assessmentCompletedAt: datetime | null }
CandidateDetailDto  { candidate: { id, fullName, email, campaignId, position },
                      assessment: { status: NotReceived | Pending | InProgress | Completed,
                                    provider: string | null, completedAt, payload: object | null },
                      stage, submittedCount, requiredCount, evaluationWindowOpen: bool,
                      criteria: { id, name, anchors: string[4], sortOrder }[],
                      myEvaluation: MyEvaluationDto | null,
                      teamVisible: bool,
                      teamEvaluations: TeamEvaluationDto[] | null,      -- submitted only; null when hidden
                      disagreements: { criterionId, min, max }[] | null,
                      activeDecision: DecisionDto | null,
                      supersededDecisions: DecisionDto[] | null }
MyEvaluationDto     { status: Draft | Submitted, version, recommendation, updatedAt, submittedAt,
                      ratings: { criterionId, rating, evidence }[] }
TeamEvaluationDto   { reviewerName, recommendation, submittedAt, ratings: { criterionId, rating, evidence }[] }
DecisionDto         { id, outcome, rationale, decidedBy, decidedAt, supersededAt, supersedeReason }
AuditEventDto       { type, actorName, occurredAt, data }
```

### Errors (ProblemDetails, `application/problem+json`)

Every error includes `status`, `title` and a stable `code`. Extra fields: `errors` (field → messages) on 400 and 422 `evaluation_incomplete`; `currentVersion` on `stale_version`; `activeDecisionId` on `decision_changed`.

| Status | `code` | When |
|---|---|---|
| 400 | `validation_failed` | Request shape: types, ranges, lengths, duplicate or foreign criterion, blank rationale |
| 401 | `unauthenticated` | Missing, malformed or unknown persona |
| 403 | `forbidden` | Role not allowed (an Interviewer deciding, the HM evaluating) |
| 404 | `not_found` | Campaign or candidate does not exist |
| 409 | `stale_version` | Evaluation version mismatch (incl. create-vs-exists) |
| 409 | `evaluation_submitted` | Write to a submitted evaluation |
| 409 | `evaluation_window_closed` | Evaluation write after a decision |
| 409 | `decision_changed` | `expectedActiveDecisionId` ≠ current |
| 422 | `assessment_not_completed` | Evaluation or decision before the assessment is completed |
| 422 | `evaluation_incomplete` | Submit with missing ratings, evidence or recommendation |
| 422 | `quorum_not_met` | Decision with fewer submitted evaluations than required |
| 500 | `unexpected` | Unhandled. Logged with a trace ID; no internals in the body |

**Why a version field and 409, not ETag and 412:** the candidate detail returns several evaluations, and a single HTTP ETag can't describe them. The version belongs to the one resource the client edits (`/evaluations/me`), so it travels in the body. This is chosen once and used everywhere.

---

## 11. Database schema

Conventions:
- snake_case names.
- `uuid` primary keys generated by the app (v7).
- `timestamptz` in UTC, set from `TimeProvider`.
- **Enums stored as `text` with a `CHECK` constraint.** Readable in SQL, and safe if enum members are reordered.
- **Delete behavior is `RESTRICT` everywhere except ratings, which cascade from their evaluation.** Nothing is deleted by the application.

| Table | Columns (null = nullable) | Constraints and indexes |
|---|---|---|
| `campaigns` | id, name varchar(200), position varchar(200), required_evaluations int, created_at | CHECK required_evaluations BETWEEN 1 AND 5 |
| `criteria` | id, campaign_id → campaigns, name varchar(100), anchor_1..anchor_4 varchar(300), sort_order int | UNIQUE (id, campaign_id) [alt key for composite FK]; UNIQUE (campaign_id, sort_order) |
| `candidates` | id, campaign_id → campaigns, full_name varchar(200), email varchar(320), created_at | UNIQUE (id, campaign_id) [alt key]; UNIQUE (campaign_id, email); INDEX (campaign_id) |
| `assessment_results` | id, candidate_id → candidates, provider varchar(100), external_ref varchar(200), status text, payload jsonb null, completed_at null, received_at | UNIQUE (candidate_id); UNIQUE (provider, external_ref); CHECK status IN (...); CHECK (status = 'Completed') = (completed_at IS NOT NULL) |
| `users` | id, display_name varchar(100), role text | CHECK role IN ('HiringManager','Interviewer') |
| `evaluations` | id, campaign_id, candidate_id, reviewer_id → users, status text, recommendation text null, version int, created_at, updated_at, submitted_at null | FK (candidate_id, campaign_id) → candidates(id, campaign_id); UNIQUE (candidate_id, reviewer_id); UNIQUE (id, campaign_id) [alt key]; CHECK status IN ('Draft','Submitted'); CHECK (status = 'Submitted') = (submitted_at IS NOT NULL); CHECK status = 'Draft' OR recommendation IS NOT NULL |
| `evaluation_ratings` | evaluation_id, campaign_id, criterion_id, rating smallint null, evidence varchar(2000) null | PK (evaluation_id, criterion_id); FK (evaluation_id, campaign_id) → evaluations(id, campaign_id) ON DELETE CASCADE; **FK (criterion_id, campaign_id) → criteria(id, campaign_id)**; CHECK rating BETWEEN 1 AND 4; CHECK evidence IS NULL OR btrim(evidence) <> ''; CHECK rating IS NOT NULL OR evidence IS NOT NULL |
| `decisions` | id, candidate_id → candidates, outcome text, rationale varchar(2000), decided_by → users, decided_at, superseded_at null, superseded_by → decisions null, supersede_reason varchar(500) null | **UNIQUE (candidate_id) WHERE superseded_at IS NULL**; CHECK outcome IN (...); CHECK btrim(rationale) <> ''; CHECK (superseded_at IS NULL) = (superseded_by IS NULL) |
| `audit_events` | id bigint identity, candidate_id → candidates, type text, actor_id → users, data jsonb, occurred_at | INDEX (candidate_id, occurred_at) |

### Which layer guards what

| Rule | Database | Domain / service |
|---|---|---|
| Rating range, blank evidence, enum values, one active decision, one evaluation per reviewer, campaign integrity of ratings | ✓ constraint (backstop) | ✓ validated first, for good error messages |
| Submit completeness (*all* criteria), quorum, evaluation window, visibility, version checks | ✗ (would need triggers) | ✓ only here |

**No triggers.**

**Search:** `ILIKE` on name and email, filtered by campaign. At demo scale (tens of rows) the `campaign_id` index is enough. A `pg_trgm` index is the documented next step, not built.

**Seed data:**
- Deterministic: fixed GUIDs and fixed timestamps.
- Idempotent: EF Core `UseAsyncSeeding`, skipped if the fixed campaign ID already exists.
- Runs in `Development` and `Demo` only.
- Tests build their own data and never depend on the demo seed.

---

## 12. Testing

Priorities:
- Test behavior and invariants, not implementation details.
- Race tests must make requests **actually compete**. The test opens its own connection, takes the candidate lock, fires both HTTP requests (both block on the lock), confirms both are waiting, then releases the lock. Sequential requests don't count.

| Invariant | Domain tests (xUnit) | API integration tests (Testcontainers PostgreSQL) |
|---|---|---|
| I1 | `canSeeTeam` truth table (HM / no eval / draft / submitted / decided) | **Canary leak test:** interviewer B's seeded evidence contains a unique canary string and B's evaluation has a known ID. For interviewer A (not submitted), the responses of list, detail and events must contain neither, and `teamEvaluations`, `disagreements` and `hasDisagreement` must be `null`. Repeated after A submits: now visible |
| I2 | `Submit` twice throws; `SaveDraft` after submit throws | PUT and submit on a submitted evaluation → 409 `evaluation_submitted` |
| I3 | Window rules | Draft before assessment completed → 422; draft or submit after decision → 409 `evaluation_window_closed`; **race:** submit vs decide → serialized, consistent end state |
| I4 | Missing rating, blank evidence, missing recommendation each → incomplete | Submit incomplete draft → 422 with per-criterion errors |
| I5 | Quorum and assessment preconditions | Interviewer decides → 403; quorum not met → 422; blank rationale → 400 |
| I6 | Supersede rules | Second first-decision → 409; stale `expectedActiveDecisionId` → 409; **race:** two concurrent decisions → exactly one 201, index holds |
| I7 | Version increments on every save including rating-only changes | Stale draft → 409 with `currentVersion`; **race:** two concurrent saves, and save vs submit → exactly one success; **rating-only change bumps the version** |
| I8 | | Failed submit (422) writes no event; **forced audit failure** (test-only EF `SaveChangesInterceptor` throws on `AuditEvent` insert) → 500 and evaluation still Draft at the old version |
| I9 | | Endpoint enumeration via `EndpointDataSource`: no POST, PUT, PATCH or DELETE route touches assessment data |
| I10 | Duplicate and foreign criterion rejected | Foreign criterion → 400; a direct DB insert of a foreign-campaign rating fails on the composite FK |
| Identity | | Unknown persona → 401; client cannot elevate role; **two concurrent requests with different personas** each get their own `/api/me` |
| Web identity | | `ApiClient`s built in two DI scopes with different `PersonaState` send different headers (fake `HttpMessageHandler` captures them) |

**Component tests (bUnit):**
- Submit is disabled while the form is incomplete.
- The evaluation renders read-only after submit.
- The conflict banner appears on a 409.

**Manual E2E checklist** in the README: the full journey across three personas, refresh persistence, API-down state, and a persona switch clearing data.

---

## 13. Screens

**Workspace `/`**
- Campaign selector and stage counts for the whole campaign.
- Candidate grid: name, stage, evaluations submitted ("1 / 2"), my evaluation status, disagreement flag, assessment completed date.
- Search by name or email, stage filter, server-side paging and sorting.

**Candidate `/candidates/{id}`**
- Main column: assessment result as received from the provider, team evaluations and disagreement flags (subject to §5), decision history and audit timeline.
- Side column: the current interviewer's evaluation form (rubric, evidence, recommendation, save draft, submit), or the decision panel for the hiring manager.

Both screens handle loading, empty, error, not found, saving, validation and conflict states. A persona switcher and a sandbox banner sit in the top bar.

## 14. Non-goals

Real identity provider, registration, interviewer assignment, multi-tenancy, campaign or criteria management, candidate-facing assessment, any scoring, ranking or AI analysis of people, automated decisions, CV parsing, PDF, email, scheduling, MAUI, provider webhook, data retention jobs, microservices, message brokers, Kubernetes, CQRS/MediatR, generic repositories, event sourcing, extra projects.
