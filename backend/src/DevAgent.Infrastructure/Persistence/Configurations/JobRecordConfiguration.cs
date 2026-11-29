using DevAgent.Infrastructure.Persistence.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

internal sealed class JobRecordConfiguration : IEntityTypeConfiguration<JobRecord>
{
    public void Configure(EntityTypeBuilder<JobRecord> builder)
    {
        builder.ToTable("jobs");
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Type).HasMaxLength(100).IsRequired();
        builder.Property(j => j.Payload).HasColumnType("jsonb").IsRequired();
        builder.Property(j => j.DeduplicationKey).HasMaxLength(300).IsRequired();
        builder.Property(j => j.LeasedBy).HasMaxLength(200);
        builder.Property(j => j.LastError).HasMaxLength(JobErrorText.MaxLength);

        builder.HasIndex(j => j.DeduplicationKey).IsUnique();

        // Small, hot partial indexes for the lease query.
        builder.HasIndex(j => j.AvailableAt).HasFilter("status = 'Queued'").HasDatabaseName("ix_jobs_queued_available_at");
        builder.HasIndex(j => j.LeasedUntil).HasFilter("status = 'Leased'").HasDatabaseName("ix_jobs_leased_until");
        builder.HasIndex(j => new { j.Status, j.UpdatedAt });

        // Sweep for unreconciled dead letters.
        builder.HasIndex(j => j.DeadLetteredAt).HasFilter("status = 'DeadLetter' AND reconciled_at IS NULL").HasDatabaseName("ix_jobs_unreconciled_dead_letters");
    }
}
