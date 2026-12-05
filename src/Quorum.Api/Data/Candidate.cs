namespace Quorum.Api.Data;

public sealed class Candidate
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid CampaignId { get; set; }

    public Campaign? Campaign { get; set; }

    public required string FullName { get; set; }

    public required string Email { get; set; }

    public AssessmentResult? Assessment { get; set; }
}
