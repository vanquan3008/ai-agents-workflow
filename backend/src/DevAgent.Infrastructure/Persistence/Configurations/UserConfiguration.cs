using DevAgent.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DevAgent.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(u => u.Email).HasMaxLength(320).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(500);
        builder.Property(u => u.SecurityStamp).HasMaxLength(64).IsRequired();
        builder.Ignore(u => u.IsSuperAdmin);

        // The normalized (lower-case) email is the sign-in identifier.
        builder.HasIndex(u => u.Email).IsUnique();
        builder.HasIndex(u => new { u.SystemRole, u.IsActive });
        builder.HasXminConcurrencyToken();

        builder.OwnsMany(u => u.Identities, identity =>
        {
            identity.ToTable("user_identities");
            identity.WithOwner().HasForeignKey("UserId");
            identity.HasKey("UserId", nameof(ExternalIdentity.Provider));
            identity.Property(i => i.Provider).ValueGeneratedNever();
            identity.Property(i => i.ExternalId).HasMaxLength(200).IsRequired();

            // A Discord/GitHub account links to at most one DevAgent user.
            identity.HasIndex(i => new { i.Provider, i.ExternalId }).IsUnique();
        });
        builder.Navigation(u => u.Identities).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(u => u.DomainEvents);
    }
}
