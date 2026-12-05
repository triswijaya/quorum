using System.Net.Http.Json;

namespace Quorum.Web.Api;

public sealed class ApiClient(HttpClient http, PersonaState persona)
{
    public Task<List<Persona>> GetPersonasAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<Persona>>("api/personas", cancellationToken);

    public Task<CandidateList> GetCandidatesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<CandidateList>("api/candidates", cancellationToken);

    public Task<CandidateDetail> GetCandidateAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<CandidateDetail>($"api/candidates/{id}", cancellationToken);

    private async Task<T> GetAsync<T>(string uri, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (persona.Current is { } current)
        {
            request.Headers.Add("X-Persona-Id", current.Id.ToString());
        }

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new InvalidOperationException($"The API returned an empty body for {uri}.");
    }
}
