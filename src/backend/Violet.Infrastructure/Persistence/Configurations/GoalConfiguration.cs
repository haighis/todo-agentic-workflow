using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Goals;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>Maps the <see cref="Goal"/> aggregate.</summary>
internal sealed class GoalConfiguration : IEntityTypeConfiguration<Goal>
{
    public void Configure(EntityTypeBuilder<Goal> builder)
    {
        builder.ToTable("Goals");
        builder.HasKey(g => g.Id);

        builder.Property(g => g.OwnerId).IsRequired();
        builder.Property(g => g.Title).IsRequired().HasMaxLength(200);
        builder.Property(g => g.Description).HasColumnType("TEXT");
        builder.Property(g => g.TargetDate);
        builder.Property(g => g.Status).HasConversion<int>().IsRequired();
        builder.Property(g => g.LastDecomposedAt);
        builder.Property(g => g.CreatedAt).IsRequired();
        builder.Property(g => g.UpdatedAt).IsRequired();

        builder.HasIndex(g => new { g.OwnerId, g.Status });
    }
}
