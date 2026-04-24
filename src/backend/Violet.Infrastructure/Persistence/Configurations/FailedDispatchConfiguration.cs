using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Notifications;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>Maps the <see cref="FailedDispatch"/> audit row.</summary>
internal sealed class FailedDispatchConfiguration : IEntityTypeConfiguration<FailedDispatch>
{
    public void Configure(EntityTypeBuilder<FailedDispatch> builder)
    {
        builder.ToTable("FailedDispatches");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.OwnerId).IsRequired();
        builder.Property(f => f.Channel).HasConversion<int>().IsRequired();
        builder.Property(f => f.TemplateId).IsRequired().HasMaxLength(128);
        builder.Property(f => f.ProviderMessageId).HasMaxLength(256);
        builder.Property(f => f.ErrorCode).HasMaxLength(64);
        builder.Property(f => f.ErrorMessage).HasMaxLength(2000);
        builder.Property(f => f.Attempts).IsRequired();
        builder.Property(f => f.WasTransient).IsRequired();
        builder.Property(f => f.OccurredUtc).IsRequired();
        builder.Property(f => f.CreatedAt).IsRequired();
        builder.Property(f => f.UpdatedAt).IsRequired();

        builder.HasIndex(f => new { f.OwnerId, f.OccurredUtc });
        builder.HasIndex(f => f.ProviderMessageId);
    }
}
