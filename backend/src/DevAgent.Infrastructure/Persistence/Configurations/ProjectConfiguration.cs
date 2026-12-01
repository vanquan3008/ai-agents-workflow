using DevAgent.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("projects");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Slug).HasMaxLength(64).IsRequired();
        builder.HasIndex(p => p.Slug).IsUnique();
        builder.HasXminConcurrencyToken();

        builder.OwnsMany(p => p.Members, member =>
        {
            member.ToTable("project_members");
            member.WithOwner().HasForeignKey("ProjectId");
            member.HasKey("ProjectId", nameof(ProjectMember.UserId));
            member.Property(m => m.UserId).ValueGeneratedNever();

            // Serves "my projects" queries and permission checks.
            member.HasIndex(m => m.UserId);
        });
        builder.Navigation(p => p.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(p => p.DomainEvents);
    }
}
