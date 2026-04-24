using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Notifications;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>Maps the <see cref="VerificationCode"/> aggregate. Plan-002 T27.</summary>
internal sealed class VerificationCodeConfiguration : IEntityTypeConfiguration<VerificationCode>
{
    public void Configure(EntityTypeBuilder<VerificationCode> builder)
    {
        builder.ToTable("VerificationCodes");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.OwnerId).IsRequired();
        builder.Property(v => v.Channel).HasConversion<int>().IsRequired();
        builder.Property(v => v.Address).IsRequired().HasMaxLength(256);
        builder.Property(v => v.CodeHash).IsRequired().HasMaxLength(128);
        builder.Property(v => v.ExpiresUtc).IsRequired();
        builder.Property(v => v.Attempts).IsRequired();
        builder.Property(v => v.IsConsumed).IsRequired();
        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.UpdatedAt).IsRequired();

        builder.HasIndex(v => new { v.OwnerId, v.Channel, v.ExpiresUtc });
    }
}
