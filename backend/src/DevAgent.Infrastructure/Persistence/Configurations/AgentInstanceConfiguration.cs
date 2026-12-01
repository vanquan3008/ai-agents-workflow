using DevAgent.Domain.Agents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

internal sealed class AgentInstanceConfiguration : IEntityTypeConfiguration<AgentInstance>
{
    public void Configure(EntityTypeBuilder<AgentInstance> builder)
    {
        builder.ToTable("agent_instances");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.WorkerId).HasMaxLength(200).IsRequired();
        builder.Property(i => i.HostName).HasMaxLength(200).IsRequired();
        builder.HasIndex(i => i.WorkerId).IsUnique();
        builder.HasIndex(i => new { i.Status, i.LastHeartbeatAt });
        builder.Ignore(i => i.DomainEvents);
    }
}
