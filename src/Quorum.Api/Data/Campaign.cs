namespace Quorum.Api.Data;

/// <summary>A hiring campaign for one position, with its rubric.</summary>
public sealed class Campaign
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string Name { get; set; }

    public required string Position { get; set; }

    /// <summary>Submitted evaluations needed before the hiring manager can decide.</summary>
    public int RequiredEvaluations { get; set; }

    public List<Criterion> Criteria { get; set; } = [];
}
