using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Notifications;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>Maps the <see cref="NotificationAuditEntry"/> aggregate. Plan-002 T26.</summary>
internal sealed class NotificationAuditEntryConfiguration : IEntityTypeConfiguration<NotificationAuditEntry>
{
    public void Configure(EntityTypeBuilder<NotificationAuditEntry> builder)
    {
        builder.ToTable("NotificationAuditEntries");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.OwnerId).IsRequired();
        builder.Property(a => a.Channel).HasConversion<int>().IsRequired();
        builder.Property(a => a.EventType).IsRequired().HasMaxLength(64);
        builder.Property(a => a.Source).HasMaxLength(64);
        builder.Property(a => a.Detail).HasMaxLength(2000);
        builder.Property(a => a.OccurredUtc).IsRequired();
        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.UpdatedAt).IsRequired();

        builder.HasIndex(a => new { a.OwnerId, a.OccurredUtc });
    }
}
