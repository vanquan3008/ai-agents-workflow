using DevAgent.Domain.Repositories;
using DevAgent.Domain.Users;
using DevAgent.Domain.Workflows;
using DevAgent.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

internal sealed class WorkflowRevisionConfiguration : IEntityTypeConfiguration<WorkflowRevision>
{
    public void Configure(EntityTypeBuilder<WorkflowRevision> builder)
    {
        builder.ToTable("workflow_revisions");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Definition).HasColumnType("jsonb").HasConversion(WorkflowJson.Converter, WorkflowJson.Comparer).IsRequired();
        builder.Property(r => r.Comment).HasMaxLength(1000);
        builder.HasOne<CodeRepository>().WithMany().HasForeignKey(r => r.RepositoryId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.ChangedBy).OnDelete(DeleteBehavior.Restrict);

        // One row per repository version; also serves newest-first history reads.
        builder.HasIndex(r => new { r.RepositoryId, r.Version }).IsUnique();
        builder.Ignore(r => r.DomainEvents);
    }
}
