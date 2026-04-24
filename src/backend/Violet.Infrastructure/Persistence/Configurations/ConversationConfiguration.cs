using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Conversations;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the <see cref="Conversation"/> aggregate plus its owned
/// <see cref="Message"/> collection.
/// </summary>
internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("Conversations");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.OwnerId).IsRequired();
        builder.Property(c => c.StartedAt).IsRequired();
        builder.Property(c => c.LastMessageAt).IsRequired();
        builder.Property(c => c.Type).HasConversion<int>().IsRequired();
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.UpdatedAt).IsRequired();

        builder.HasIndex(c => new { c.OwnerId, c.LastMessageAt })
            .IsDescending(false, true);

        builder.HasMany(c => c.Messages)
            .WithOne()
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Metadata.FindNavigation(nameof(Conversation.Messages))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}
