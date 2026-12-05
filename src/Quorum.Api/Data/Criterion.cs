namespace Quorum.Api.Data;

/// <summary>One rubric criterion. Each anchor describes what a score of 1 to 4 looks like.</summary>
public sealed class Criterion
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid CampaignId { get; set; }

    public required string Name { get; set; }

    public required string Anchor1 { get; set; }

    public required string Anchor2 { get; set; }

    public required string Anchor3 { get; set; }

    public required string Anchor4 { get; set; }

    public int SortOrder { get; set; }
}
