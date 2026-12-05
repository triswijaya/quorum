using Microsoft.EntityFrameworkCore;
using Quorum.Domain;

namespace Quorum.Api.Data;

public sealed class QuorumDbContext(DbContextOptions<QuorumDbContext> options) : DbContext(options)
{
    public DbSet<Campaign> Campaigns => Set<Campaign>();

    public DbSet<Criterion> Criteria => Set<Criterion>();

    public DbSet<Candidate> Candidates => Set<Candidate>();

    public DbSet<AssessmentResult> AssessmentResults => Set<AssessmentResult>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Evaluation> Evaluations => Set<Evaluation>();

    public DbSet<Decision> Decisions => Set<Decision>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseSnakeCaseNamingConvention();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<Enum>().HaveConversion<string>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Criterion>()
            .HasOne<Campaign>().WithMany(c => c.Criteria).HasForeignKey(c => c.CampaignId);

        modelBuilder.Entity<Candidate>(candidate =>
        {
            candidate.HasOne(c => c.Campaign).WithMany().HasForeignKey(c => c.CampaignId);
            candidate.HasOne(c => c.Assessment).WithOne().HasForeignKey<AssessmentResult>(a => a.CandidateId);
        });

        modelBuilder.Entity<AssessmentResult>().Property(a => a.Payload).HasColumnType("jsonb");

        modelBuilder.Entity<Evaluation>(evaluation =>
        {
            evaluation.Property(e => e.Version).IsConcurrencyToken();
            evaluation.HasIndex(e => new { e.CandidateId, e.ReviewerId }).IsUnique();
            evaluation.HasOne<Candidate>().WithMany().HasForeignKey(e => e.CandidateId);
            evaluation.HasOne<User>().WithMany().HasForeignKey(e => e.ReviewerId).OnDelete(DeleteBehavior.Restrict);

            evaluation.OwnsMany(e => e.Ratings, rating =>
            {
                rating.ToTable("evaluation_ratings");
                rating.WithOwner().HasForeignKey("EvaluationId");
                rating.HasKey("EvaluationId", nameof(Rating.CriterionId));
                rating.HasOne<Criterion>().WithMany().HasForeignKey(r => r.CriterionId).OnDelete(DeleteBehavior.Restrict);
                rating.Property(r => r.Evidence).HasMaxLength(RatingRules.MaxEvidenceLength);
            });
        });

        modelBuilder.Entity<Decision>(decision =>
        {
            decision.HasIndex(d => d.CandidateId).IsUnique();
            decision.HasOne<Candidate>().WithMany().HasForeignKey(d => d.CandidateId);
            decision.HasOne<User>().WithMany().HasForeignKey(d => d.DecidedBy).OnDelete(DeleteBehavior.Restrict);
            decision.Property(d => d.Rationale).HasMaxLength(Decision.MaxRationaleLength);
        });
    }
}
