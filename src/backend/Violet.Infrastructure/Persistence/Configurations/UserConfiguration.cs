using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Users;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="User"/> plus its owned <see cref="ExternalIdentity"/>
/// collection. Enforces uniqueness on <c>User.Email</c> and the composite
/// <c>(Provider, ProviderUserId)</c> per ADR-005.
/// </summary>
internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);

        builder.Property(u => u.DisplayName).IsRequired().HasMaxLength(200);
        builder.Property(u => u.Email).IsRequired().HasMaxLength(320);
        builder.Property(u => u.IanaTimeZone).IsRequired().HasMaxLength(100);
        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.UpdatedAt).IsRequired();

        builder.HasIndex(u => u.Email).IsUnique();

        builder.OwnsMany(u => u.ExternalIdentities, ib =>
        {
            ib.ToTable("ExternalIdentities");
            ib.WithOwner().HasForeignKey(e => e.UserId);
            ib.HasKey(e => e.Id);

            ib.Property(e => e.Provider).IsRequired().HasMaxLength(64);
            ib.Property(e => e.ProviderUserId).IsRequired().HasMaxLength(256);
            ib.Property(e => e.EmailAtProvider).IsRequired().HasMaxLength(320);

            ib.HasIndex(e => new { e.Provider, e.ProviderUserId }).IsUnique();
        });

        builder.Metadata.FindNavigation(nameof(User.ExternalIdentities))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}
