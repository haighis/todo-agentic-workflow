using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Todos;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>Maps the <see cref="TodoList"/> aggregate.</summary>
internal sealed class TodoListConfiguration : IEntityTypeConfiguration<TodoList>
{
    public void Configure(EntityTypeBuilder<TodoList> builder)
    {
        builder.ToTable("TodoLists");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.OwnerId).IsRequired();
        builder.Property(l => l.Name).IsRequired().HasMaxLength(200);
        builder.Property(l => l.Description).HasMaxLength(2000);
        builder.Property(l => l.ColorHex).HasMaxLength(7);
        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.UpdatedAt).IsRequired();

        builder.HasIndex(l => l.OwnerId);
    }
}
