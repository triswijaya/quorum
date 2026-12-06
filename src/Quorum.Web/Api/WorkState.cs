namespace Quorum.Web.Api;

/// <summary>What the sidebar shows: the campaign name and how many tasks wait for the signed-in user.</summary>
public sealed class WorkState(ApiClient api, AuthState auth)
{
    public string CampaignName { get; private set; } = string.Empty;

    public int TaskCount { get; private set; }

    public event Action? Changed;

    /// <summary>Pages that already hold a fresh list call this instead of <see cref="RefreshAsync"/>.</summary>
    public void Apply(CandidateList list)
    {
        CampaignName = list.CampaignName;
        TaskCount = list.Candidates.Count(c => Pipeline.NextStep(c, auth.IsHiringManager).Mine);
        Changed?.Invoke();
    }

    public async Task RefreshAsync()
    {
        try
        {
            Apply(await api.GetCandidatesAsync());
        }
        catch (HttpRequestException)
        {
            // The page that asked for the data shows the error; the sidebar just keeps its last numbers.
        }
    }
}
