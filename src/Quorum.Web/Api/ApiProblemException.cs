using System.Net;

namespace Quorum.Web.Api;

/// <summary>An RFC 9457 problem response from the API: 400, 409 or 422 with optional errors per field.</summary>
public sealed class ApiProblemException(HttpStatusCode status, string title, Dictionary<string, string[]> errors)
    : Exception(title)
{
    public HttpStatusCode Status { get; } = status;

    /// <summary>Keyed by field name or criterion ID.</summary>
    public Dictionary<string, string[]> Errors { get; } = errors;
}
