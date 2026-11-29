using DevAgent.Domain.Departments;
using DevAgent.Domain.Departments.Layout;
using DevAgent.Domain.Projects;
using DevAgent.Domain.Users;
using DevAgent.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

/// <summary>
/// IT department tables. Composite, project-scoped keys let PostgreSQL itself reject a revision, room or repository link
/// that crosses projects, even when a write bypasses the application.
/// </summary>
internal sealed class ItDepartmentConfiguration : IEntityTypeConfiguration<ItDepartment>
{
    public void Configure(EntityTypeBuilder<ItDepartment> builder)
    {
        builder.ToTable("it_departments", table =>
        {
            table.HasCheckConstraint("ck_it_departments_edit_version_positive", "edit_version > 0");
            table.HasCheckConstraint("ck_it_departments_published_version_positive", "published_version IS NULL OR published_version > 0");
            table.HasCheckConstraint("ck_it_departments_slug_format", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            table.HasCheckConstraint("ck_it_departments_name_not_blank", "btrim(name) <> ''");

            // Drafts are validated by the domain; the database still bounds their shape and size.
            table.HasCheckConstraint(
                "ck_it_departments_draft_config_object",
                "draft_config IS NULL OR (jsonb_typeof(draft_config) = 'object' AND pg_column_size(draft_config) <= 65536)");
        });

        builder.HasKey(d => d.Id).HasName("pk_it_departments");
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Slug).HasMaxLength(ItDepartment.SlugMaxLength).IsRequired();
        builder.Property(d => d.Name).HasMaxLength(OfficeGrid.NameMaxLength).IsRequired();
        builder.Property(d => d.EditVersion).IsConcurrencyToken();
        builder.Property(d => d.Draft)
            .HasColumnName("draft_config")
            .HasColumnType("jsonb")
            .HasConversion(DepartmentJson.NullableConverter, DepartmentJson.NullableComparer);
        builder.Ignore(d => d.IsArchived);
        builder.Ignore(d => d.IsPublished);
        builder.Ignore(d => d.DomainEvents);

        // Target of the scoped foreign keys from revisions.
        builder.HasAlternateKey(d => new { d.ProjectId, d.Id }).HasName("ak_it_departments_project_id_id");

        // Slugs stay reserved after archive so old links never resolve to a different department.
        builder.HasIndex(d => new { d.ProjectId, d.Slug }).IsUnique().HasDatabaseName("ux_it_departments_project_slug");

        builder.HasOne<Project>().WithMany().HasForeignKey(d => d.ProjectId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_it_departments_project");
        builder.HasOne<User>().WithMany().HasForeignKey(d => d.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_it_departments_created_by");

        // The published pointer can only reference a revision of this same department.
        builder.HasOne<ItDepartmentRevision>().WithMany()
            .HasForeignKey(d => new { d.ProjectId, d.Id, d.PublishedVersion })
            .HasPrincipalKey(r => new { r.ProjectId, r.DepartmentId, r.Version })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_it_departments_published_revision");
    }
}
