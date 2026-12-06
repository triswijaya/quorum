namespace Quorum.Web.Api;

/// <summary>A fictional sandbox user. Role is "HiringManager" or "Interviewer".</summary>
public sealed record Persona(Guid Id, string DisplayName, string Email, string Role)
{
    public string RoleLabel => Role == "HiringManager" ? "Hiring manager" : "Interviewer";
}
