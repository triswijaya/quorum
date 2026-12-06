namespace Quorum.Web.Api;

/// <summary>What has to happen next for a candidate, and whether the signed-in user is the one to do it.</summary>
public static class Pipeline
{
    public static string Plural(int n, string word) => $"{n} {(n == 1 ? word : word + "s")}";

    public static (string Text, bool Mine) NextStep(CandidateRow c, bool isHiringManager)
    {
        var mine = c.MyEvaluationStatus;
        if (!isHiringManager && c.Stage is "AwaitingEvaluations" or "ReadyForDecision" && mine != "Submitted")
        {
            return (mine == "Draft" ? "Finish and submit your draft" : "Write your evaluation", true);
        }

        return c.Stage switch
        {
            "AwaitingAssessment" => (c.AssessmentStatus == "InProgress" ? "Candidate is taking the assessment" : "Waiting for the assessment", false),
            "AwaitingEvaluations" => ($"Waiting for {Plural(c.RequiredCount - c.SubmittedCount, "evaluation")}", false),
            "ReadyForDecision" => isHiringManager ? ("Record a decision", true) : ("Waiting for the hiring manager", false),
            _ => ($"Decided: {c.Outcome}", false),
        };
    }
}
