namespace Quorum.Web.Components.Shared;

/// <summary>How each pipeline stage is named on screen and in the stage filter.</summary>
public static class Stages
{
    public static readonly (string Stage, string Key, string Label)[] All =
    [
        ("AwaitingAssessment", "assessment", "Awaiting assessment"),
        ("AwaitingEvaluations", "collecting", "Collecting evaluations"),
        ("ReadyForDecision", "ready", "Ready for decision"),
        ("Decided", "decided", "Decided"),
    ];

    public static readonly string[] Outcomes = ["Advance", "Hold", "Reject"];

    public static (string Key, string Label) Of(string stage) =>
        All.Where(s => s.Stage == stage).Select(s => (s.Key, s.Label)).First();
}
