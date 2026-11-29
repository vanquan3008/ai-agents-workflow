using DevAgent.Domain.Agents;
using DevAgent.Domain.Executions;
using DevAgent.Domain.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

internal sealed class AgentExecutionConfiguration : IEntityTypeConfiguration<AgentExecution>
{
    public void Configure(EntityTypeBuilder<AgentExecution> builder)
    {
        builder.ToTable("agent_executions");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Model).HasMaxLength(100).IsRequired();
        builder.Property(e => e.WorkerId).HasMaxLength(200);
        builder.Property(e => e.Checkpoint).HasColumnType("jsonb");
        builder.Property(e => e.Error).HasMaxLength(8000);
        builder.Ignore(e => e.Duration);
        builder.Ignore(e => e.DomainEvents);

        builder.OwnsOne(e => e.Usage, usage =>
        {
            usage.Property(u => u.InputTokens).HasColumnName("usage_input_tokens");
            usage.Property(u => u.OutputTokens).HasColumnName("usage_output_tokens");
            usage.Property(u => u.CacheReadTokens).HasColumnName("usage_cache_read_tokens");
            usage.Property(u => u.EstimatedCostUsd).HasColumnName("usage_cost_usd");
            usage.Ignore(u => u.TotalTokens);
        });
        builder.Navigation(e => e.Usage).IsRequired();

        builder.OwnsMany(e => e.ToolExecutions, tool =>
        {
            tool.ToTable("tool_executions");
            tool.WithOwner().HasForeignKey(t => t.ExecutionId);
            tool.HasKey(t => t.Id);
            tool.Property(t => t.Id).ValueGeneratedNever();
            tool.Property(t => t.ToolName).HasMaxLength(100).IsRequired();
            tool.Property(t => t.InputJson).HasColumnType("jsonb").IsRequired();
            tool.Property(t => t.OutputJson).HasColumnType("jsonb");
            tool.Property(t => t.DenialReason).HasMaxLength(2000);
            tool.HasIndex(t => new { t.ExecutionId, t.Sequence }).IsUnique();
        });
        builder.Navigation(e => e.ToolExecutions).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasOne<AgentTask>().WithMany().HasForeignKey(e => e.TaskId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AgentProfile>().WithMany().HasForeignKey(e => e.AgentProfileId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(e => new { e.TaskId, e.Step, e.Attempt });
        builder.HasIndex(e => new { e.TaskId, e.StartedAt });
        builder.HasIndex(e => e.Status).HasFilter("status = 'Running'");
        builder.HasXminConcurrencyToken();
    }
}
