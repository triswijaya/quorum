using System.Net.Http.Json;
using System.Text.Json;

namespace Quorum.Web.Api;

public sealed class ApiClient(HttpClient http, AuthState auth)
{
    /// <summary>The demo accounts listed on the sign-in page.</summary>
    public Task<List<Persona>> GetPersonasAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<Persona>>("api/personas", cancellationToken);

    public Task<Persona> GetMeAsync(CancellationToken cancellationToken = default) =>
        GetAsync<Persona>("api/me", cancellationToken);

    /// <returns>The bearer token to send with later requests.</returns>
    public async Task<string> LoginAsync(string email, string password, CancellationToken cancellationToken = default) =>
        (await SendAsync<LoginResponse>(HttpMethod.Post, "api/auth/login", new { email, password }, cancellationToken)).AccessToken;

    public Task<CandidateList> GetCandidatesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<CandidateList>("api/candidates", cancellationToken);

    public Task<CandidateDetail> GetCandidateAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<CandidateDetail>($"api/candidates/{id}", cancellationToken);

    public Task<EvaluationView> SaveEvaluationAsync(Guid candidateId, SaveEvaluationRequest body, CancellationToken cancellationToken = default) =>
        SendAsync<EvaluationView>(HttpMethod.Put, $"api/candidates/{candidateId}/evaluations/me", body, cancellationToken);

    public Task<EvaluationView> SubmitEvaluationAsync(Guid candidateId, SubmitEvaluationRequest body, CancellationToken cancellationToken = default) =>
        SendAsync<EvaluationView>(HttpMethod.Post, $"api/candidates/{candidateId}/evaluations/me/submit", body, cancellationToken);

    public Task<DecisionView> RecordDecisionAsync(Guid candidateId, RecordDecisionRequest body, CancellationToken cancellationToken = default) =>
        SendAsync<DecisionView>(HttpMethod.Post, $"api/candidates/{candidateId}/decision", body, cancellationToken);

    private Task<T> GetAsync<T>(string uri, CancellationToken cancellationToken) =>
        SendAsync<T>(HttpMethod.Get, uri, null, cancellationToken);

    /// <exception cref="ApiProblemException">The API answered with a problem response (400, 409, 422).</exception>
    /// <exception cref="HttpRequestException">The API is unreachable or answered with another error.</exception>
    private async Task<T> SendAsync<T>(HttpMethod method, string uri, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, uri);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (auth.Token is { } token)
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        }

        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized && auth.SignedIn)
        {
            // The token expired: send the user back to the sign-in page.
            await auth.SignOutAsync();
        }

        if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            var errors = problem.TryGetProperty("errors", out var e)
                ? e.Deserialize<Dictionary<string, string[]>>() ?? []
                : [];
            var title = problem.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            throw new ApiProblemException(response.StatusCode, title, errors);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new InvalidOperationException($"The API returned an empty body for {uri}.");
    }
}

public sealed record LoginResponse(string AccessToken);
