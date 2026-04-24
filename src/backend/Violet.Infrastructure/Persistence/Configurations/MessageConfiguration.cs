using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Conversations;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>Maps the child <see cref="Message"/> entity inside the conversation aggregate.</summary>
internal sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("Messages");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.ConversationId).IsRequired();
        builder.Property(m => m.Role).HasConversion<int>().IsRequired();
        builder.Property(m => m.Content).IsRequired().HasColumnType("TEXT");
        builder.Property(m => m.TokensIn).IsRequired();
        builder.Property(m => m.TokensOut).IsRequired();
        builder.Property(m => m.ToolCallsJson).HasColumnType("TEXT");
        builder.Property(m => m.CreatedAt).IsRequired();

        builder.HasIndex(m => new { m.ConversationId, m.CreatedAt });
    }
}
