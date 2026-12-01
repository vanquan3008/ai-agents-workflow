using DevAgent.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_entries");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.ActorId).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Action).HasMaxLength(100).IsRequired();
        builder.Property(a => a.ResourceType).HasMaxLength(100).IsRequired();
        builder.Property(a => a.ResourceId).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Reason).HasMaxLength(4000);
        builder.Property(a => a.DataJson).HasColumnType("jsonb");
        builder.Property(a => a.TraceId).HasMaxLength(64);
        builder.HasIndex(a => new { a.TaskId, a.OccurredAt });
        builder.HasIndex(a => new { a.ProjectId, a.OccurredAt });
        builder.HasIndex(a => new { a.Outcome, a.OccurredAt });
    }
}
