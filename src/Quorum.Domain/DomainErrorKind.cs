namespace Quorum.Domain;

/// <summary>What kind of rule was broken. The API maps each kind to a status code.</summary>
public enum DomainErrorKind
{
    /// <summary>The request itself is invalid (400).</summary>
    Invalid,

    /// <summary>The request conflicts with the current state, such as a stale version (409).</summary>
    Conflict,

    /// <summary>A business precondition is not met (422).</summary>
    RuleViolation,
}
