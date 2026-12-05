namespace Quorum.Domain;

/// <summary>No neutral option, so every reviewer commits to a lean.</summary>
public enum Recommendation
{
    StrongNo,
    No,
    Yes,
    StrongYes,
}
