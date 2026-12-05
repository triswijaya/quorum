namespace Quorum.Domain;

public sealed class DomainException : Exception
{
    private DomainException(DomainErrorKind kind, string message, IReadOnlyDictionary<string, string[]>? errors)
        : base(message)
    {
        Kind = kind;
        Errors = errors ?? new Dictionary<string, string[]>();
    }

    public DomainErrorKind Kind { get; }

    /// <summary>Errors per field, keyed by field name or criterion ID.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public static DomainException Invalid(string message, IReadOnlyDictionary<string, string[]>? errors = null) =>
        new(DomainErrorKind.Invalid, message, errors);

    public static DomainException Conflict(string message) =>
        new(DomainErrorKind.Conflict, message, null);

    public static DomainException RuleViolation(string message, IReadOnlyDictionary<string, string[]>? errors = null) =>
        new(DomainErrorKind.RuleViolation, message, errors);
}
