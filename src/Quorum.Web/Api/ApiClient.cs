namespace Quorum.Web.Api;

public sealed class ApiClient(HttpClient http)
{
    /// <summary>Returns the API health status text (Healthy, Degraded or Unhealthy).</summary>
    public async Task<string> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync("health", cancellationToken);
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}
