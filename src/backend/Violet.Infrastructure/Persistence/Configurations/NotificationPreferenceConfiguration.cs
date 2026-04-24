using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Notifications;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the <see cref="NotificationPreference"/> aggregate plus its owned
/// <see cref="ChannelBinding"/> collection. Enforces one preference row per
/// user and one binding row per <c>Channel</c>.
/// </summary>
internal sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.ToTable("NotificationPreferences");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.OwnerId).IsRequired();
        builder.Property(n => n.CreatedAt).IsRequired();
        builder.Property(n => n.UpdatedAt).IsRequired();

        builder.HasIndex(n => n.OwnerId).IsUnique();

        builder.HasMany(n => n.ChannelBindings)
            .WithOne()
            .HasForeignKey(b => b.NotificationPreferenceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Metadata.FindNavigation(nameof(NotificationPreference.ChannelBindings))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}
