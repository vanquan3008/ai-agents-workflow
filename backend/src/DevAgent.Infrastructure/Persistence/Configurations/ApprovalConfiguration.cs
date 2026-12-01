using DevAgent.Domain.Approvals;
using DevAgent.Domain.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

internal sealed class ApprovalConfiguration : IEntityTypeConfiguration<Approval>
{
    public void Configure(EntityTypeBuilder<Approval> builder)
    {
        builder.ToTable("approvals");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.CommitSha).HasMaxLength(64);
        builder.Property(a => a.Scope).HasMaxLength(8000).IsRequired();
        builder.Property(a => a.Comment).HasMaxLength(2000);
        builder.Ignore(a => a.DomainEvents);

        builder.HasOne<AgentTask>().WithMany().HasForeignKey(a => a.TaskId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => new { a.TaskId, a.Status });
        builder.HasIndex(a => new { a.Status, a.ExpiresAt });
        builder.HasXminConcurrencyToken();
    }
}
