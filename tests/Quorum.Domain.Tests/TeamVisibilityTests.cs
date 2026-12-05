namespace Quorum.Domain.Tests;

public sealed class TeamVisibilityTests
{
    [Theory]
    [InlineData(Role.HiringManager, null, false, true)]
    [InlineData(Role.Interviewer, null, false, false)]
    [InlineData(Role.Interviewer, EvaluationStatus.Draft, false, false)]
    [InlineData(Role.Interviewer, EvaluationStatus.Submitted, false, true)]
    [InlineData(Role.Interviewer, null, true, true)]
    [InlineData(Role.Interviewer, EvaluationStatus.Draft, true, true)]
    public void Interviewers_see_the_team_only_after_submitting_or_once_decided(
        Role role, EvaluationStatus? ownStatus, bool hasDecision, bool expected)
    {
        Assert.Equal(expected, TeamVisibility.CanSeeTeam(role, ownStatus, hasDecision));
    }
}
