using System.Text.Json;
using DevAgent.Domain.Policies;
using DevAgent.Domain.Projects;
using DevAgent.Domain.Repositories;
using DevAgent.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

internal sealed class CodeRepositoryConfiguration : IEntityTypeConfiguration<CodeRepository>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<CodeRepository> builder)
    {
        builder.ToTable("code_repositories");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Owner).HasMaxLength(100).IsRequired();
        builder.Property(r => r.Name).HasMaxLength(100).IsRequired();
        builder.Property(r => r.DefaultBranch).HasMaxLength(255).IsRequired();
        builder.Ignore(r => r.FullName);
        builder.HasIndex(r => new { r.Owner, r.Name }).IsUnique();
        builder.HasIndex(r => r.ProjectId);
        builder.HasIndex(r => r.InstallationId);
        builder.HasOne<Project>().WithMany().HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.Restrict);

        // Target of project-scoped foreign keys (tasks, department revisions): a child row can only reference a
        // repository of its own project.
        builder.HasAlternateKey(r => new { r.ProjectId, r.Id }).HasName("ak_code_repositories_project_id_id");
        builder.HasXminConcurrencyToken();

        // The policy is an immutable, versioned value object stored as a single jsonb document.
        builder.Property(r => r.Policy)
            .HasColumnType("jsonb")
            .HasConversion(
                policy => JsonSerializer.Serialize(PolicySnapshot.From(policy), JsonOptions),
                json => JsonSerializer.Deserialize<PolicySnapshot>(json, JsonOptions)!.ToPolicy(),
                new ValueComparer<RepositoryPolicy>(
                    (a, b) => JsonSerializer.Serialize(PolicySnapshot.From(a!), JsonOptions) == JsonSerializer.Serialize(PolicySnapshot.From(b!), JsonOptions),
                    p => JsonSerializer.Serialize(PolicySnapshot.From(p), JsonOptions).GetHashCode(StringComparison.Ordinal),
                    p => p))
            .IsRequired();

        builder.Property(r => r.Workflow)
            .HasColumnType("jsonb")
            .HasConversion(WorkflowJson.Converter, WorkflowJson.Comparer)
            .IsRequired();

        builder.Ignore(r => r.DomainEvents);
    }

    private sealed record PolicySnapshot(
        int Version,
        string[] AutoFixPaths,
        SensitivePathRule[] SensitivePaths,
        string BuildCommand,
        string TestCommand,
        int MaxChangedFiles)
    {
        public static PolicySnapshot From(RepositoryPolicy policy) => new(
            policy.Version,
            [.. policy.AutoFixPaths],
            [.. policy.SensitivePaths],
            policy.BuildCommand,
            policy.TestCommand,
            policy.MaxChangedFiles);

        public RepositoryPolicy ToPolicy() => new(Version, AutoFixPaths, SensitivePaths, BuildCommand, TestCommand, MaxChangedFiles);
    }
}
