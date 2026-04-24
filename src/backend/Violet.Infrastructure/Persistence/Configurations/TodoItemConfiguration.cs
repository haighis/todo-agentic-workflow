using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Todos;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the <see cref="TodoItem"/> aggregate. Enforces the (OwnerId)-prefixed
/// index set from ADR-005 and wires nullable FKs to <see cref="TodoList"/>
/// and <see cref="Violet.Domain.Goals.Goal"/> with <c>OnDelete SetNull</c>
/// — cross-aggregate references are deliberately by ID only, no navigation.
/// </summary>
internal sealed class TodoItemConfiguration : IEntityTypeConfiguration<TodoItem>
{
    public void Configure(EntityTypeBuilder<TodoItem> builder)
    {
        builder.ToTable("TodoItems");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.OwnerId).IsRequired();
        builder.Property(t => t.Title).IsRequired().HasMaxLength(TodoItem.TitleMaxLength);
        builder.Property(t => t.Description).HasColumnType("TEXT");
        builder.Property(t => t.Priority).HasConversion<int>().IsRequired();
        builder.Property(t => t.IsCompleted).IsRequired();
        builder.Property(t => t.CompletedAt);
        builder.Property(t => t.DueDate);
        builder.Property(t => t.SortOrder).IsRequired();
        builder.Property(t => t.DeferralCount).IsRequired();
        builder.Property(t => t.LastNudgeReason).HasColumnType("TEXT");
        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.UpdatedAt).IsRequired();

        // FK to TodoList — no navigation; cross-aggregate ref-by-id only.
        builder.HasOne<TodoList>()
            .WithMany()
            .HasForeignKey(t => t.ListId)
            .OnDelete(DeleteBehavior.SetNull);

        // FK to Goal — no navigation; cross-aggregate ref-by-id only.
        builder.HasOne<Violet.Domain.Goals.Goal>()
            .WithMany()
            .HasForeignKey(t => t.GoalId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(t => new { t.OwnerId, t.ListId });
        builder.HasIndex(t => new { t.OwnerId, t.IsCompleted, t.DueDate });
        builder.HasIndex(t => new { t.OwnerId, t.GoalId });
    }
}
