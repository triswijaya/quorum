using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Quorum.Domain;

namespace Quorum.Api.Data;

/// <summary>
/// Demo data for local development: one campaign, three personas and eight candidates covering every stage.
/// Evaluations and the decision go through the domain methods, so the seed obeys the same rules as the API.
/// </summary>
public static class DemoData
{
    private const int RequiredEvaluations = 2;

    // Evidence written for each criterion (by sort order) at each score from 1 to 4.
    private static readonly string[][] Evidence =
    [
        [
            "Could not break the take-home task into steps without help.",
            "Solved the main case; missed the empty-input edge case until prompted.",
            "Talked through two approaches, picked one and explained the trade-off.",
            "Spotted a simpler data structure mid-way and justified switching to it.",
        ],
        [
            "Single 200-line method, no tests.",
            "Readable names, but logic duplicated across three handlers.",
            "Small functions, clear names and a test for the main path.",
            "Tests for edge cases, and the commit history tells the story of the change.",
        ],
        [
            "Answers were hard to follow; did not check if the question was understood.",
            "Clear on familiar topics, vague when asked about a past project's design.",
            "Explained a past project to a non-technical panelist without jargon.",
            "Asked clarifying questions first and summarised the agreed scope back.",
        ],
        [
            "Dismissed review feedback during the pairing session.",
            "Accepted feedback but repeated the same mistake later in the session.",
            "Applied review feedback immediately and asked why the change was better.",
            "Taught themselves a new library during the exercise and used it correctly.",
        ],
    ];

    public static async Task SeedAsync(QuorumDbContext db, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        if (await db.Campaigns.AnyAsync(cancellationToken))
        {
            return;
        }

        // Fixed seed so every fresh database shows the same assessment scores.
        var assessmentScores = new Random(2027);

        var hiringManager = new User { DisplayName = "Maya Hartono", Email = "maya@quorum.example", Role = Role.HiringManager };
        var interviewerA = new User { DisplayName = "Rizal Pratama", Email = "rizal@quorum.example", Role = Role.Interviewer };
        var interviewerB = new User { DisplayName = "Sari Wulandari", Email = "sari@quorum.example", Role = Role.Interviewer };

        var campaign = new Campaign
        {
            Name = "Graduate Software Engineer 2027",
            Position = "Graduate Software Engineer",
            RequiredEvaluations = RequiredEvaluations,
            Criteria =
            [
                NewCriterion(0, "Problem solving",
                    "Needs step-by-step guidance", "Solves familiar problems", "Solves new problems with some hints", "Solves new problems independently"),
                NewCriterion(1, "Code quality",
                    "Hard to read or change", "Works but needs rework", "Clean and tested", "Clean, tested and easy to extend"),
                NewCriterion(2, "Communication",
                    "Unclear even on simple topics", "Clear on familiar topics", "Clear on complex topics", "Adapts the explanation to the audience"),
                NewCriterion(3, "Learning agility",
                    "Resists feedback", "Accepts feedback slowly", "Applies feedback quickly", "Seeks feedback and learns unprompted"),
            ],
        };
        var criterionIds = campaign.Criteria.Select(c => c.Id).ToHashSet();

        Candidate NewCandidate(string fullName, AssessmentStatus? status) => new()
        {
            CampaignId = campaign.Id,
            FullName = fullName,
            Email = $"{fullName.Split(' ')[0].ToLowerInvariant()}@example.com",
            Assessment = status is null ? null : NewAssessment(status.Value, assessmentScores, now),
        };

        Evaluation Evaluate(Candidate candidate, User reviewer, Recommendation recommendation, int[] scores, int submittedSoFar, bool submit)
        {
            var progress = new CandidateProgress(AssessmentStatus.Completed, submittedSoFar, RequiredEvaluations, HasDecision: false);
            var ratings = campaign.Criteria.Select(c => new RatingInput(c.Id, scores[c.SortOrder], Evidence[c.SortOrder][scores[c.SortOrder] - 1]));

            var evaluation = Evaluation.Start(candidate.Id, reviewer.Id);
            evaluation.SaveDraft(null, recommendation, ratings, criterionIds, progress, now);
            if (submit)
            {
                evaluation.Submit(evaluation.Version, criterionIds, progress, now);
            }

            return evaluation;
        }

        // One candidate per situation the workspace needs to show, in pipeline order.
        var notStarted = NewCandidate("Andi Saputra", null);
        var inProgress = NewCandidate("Bella Kusuma", AssessmentStatus.InProgress);
        var noEvaluations = NewCandidate("Citra Ramadhani", AssessmentStatus.Completed);
        var oneDraft = NewCandidate("Dimas Nugroho", AssessmentStatus.Completed);
        var oneSubmitted = NewCandidate("Eka Putri", AssessmentStatus.Completed);
        var ready = NewCandidate("Fajar Hidayat", AssessmentStatus.Completed);
        var readySplit = NewCandidate("Gita Permata", AssessmentStatus.Completed);
        var decided = NewCandidate("Hendra Wijaya", AssessmentStatus.Completed);

        Evaluation[] evaluations =
        [
            Evaluate(oneDraft, interviewerA, Recommendation.Yes, [3, 2, 3, 3], 0, submit: false),
            Evaluate(oneSubmitted, interviewerA, Recommendation.Yes, [3, 3, 2, 3], 0, submit: true),
            Evaluate(oneSubmitted, interviewerB, Recommendation.No, [2, 2, 3, 2], 1, submit: false),
            Evaluate(ready, interviewerA, Recommendation.Yes, [3, 3, 3, 4], 0, submit: true),
            Evaluate(ready, interviewerB, Recommendation.StrongYes, [4, 3, 3, 4], 1, submit: true),
            Evaluate(readySplit, interviewerA, Recommendation.StrongYes, [4, 3, 4, 4], 0, submit: true),
            Evaluate(readySplit, interviewerB, Recommendation.No, [2, 2, 3, 2], 1, submit: true),
            Evaluate(decided, interviewerA, Recommendation.Yes, [3, 3, 3, 3], 0, submit: true),
            Evaluate(decided, interviewerB, Recommendation.Yes, [3, 4, 3, 3], 1, submit: true),
        ];

        var decision = Decision.Record(
            decided.Id,
            hiringManager.Id,
            Outcome.Advance,
            "Both interviewers recommend hiring, with consistent evidence on problem solving and code quality.",
            new CandidateProgress(AssessmentStatus.Completed, 2, RequiredEvaluations, HasDecision: false),
            now);

        db.Users.AddRange(hiringManager, interviewerA, interviewerB);
        db.Campaigns.Add(campaign);
        db.Candidates.AddRange(notStarted, inProgress, noEvaluations, oneDraft, oneSubmitted, ready, readySplit, decided);
        db.Evaluations.AddRange(evaluations);
        db.Decisions.Add(decision);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static Criterion NewCriterion(int sortOrder, string name, string anchor1, string anchor2, string anchor3, string anchor4) =>
        new() { Name = name, SortOrder = sortOrder, Anchor1 = anchor1, Anchor2 = anchor2, Anchor3 = anchor3, Anchor4 = anchor4 };

    private static AssessmentResult NewAssessment(AssessmentStatus status, Random scores, DateTimeOffset now) => new()
    {
        Provider = "Sample assessment",
        Status = status,
        Payload = status == AssessmentStatus.Completed
            ? JsonSerializer.Serialize(new { reasoning = scores.Next(55, 95), drive = scores.Next(55, 95), teamwork = scores.Next(55, 95) })
            : "{}",
        CompletedAt = status == AssessmentStatus.Completed ? now : null,
    };
}
