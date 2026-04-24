using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Notifications;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="ChannelBinding"/> inside the notification-preference aggregate.</summary>
internal sealed class ChannelBindingConfiguration : IEntityTypeConfiguration<ChannelBinding>
{
    public void Configure(EntityTypeBuilder<ChannelBinding> builder)
    {
        builder.ToTable("ChannelBindings");
        builder.HasKey(b => b.Id);

        builder.Property(b => b.NotificationPreferenceId).IsRequired();
        builder.Property(b => b.Channel).HasConversion<int>().IsRequired();
        builder.Property(b => b.IsEnabled).IsRequired();
        builder.Property(b => b.Address).IsRequired().HasMaxLength(320);
        builder.Property(b => b.QuietHoursStartLocal);
        builder.Property(b => b.QuietHoursEndLocal);
        builder.Property(b => b.DailyCap).IsRequired();

        builder.HasIndex(b => new { b.NotificationPreferenceId, b.Channel }).IsUnique();
    }
}
