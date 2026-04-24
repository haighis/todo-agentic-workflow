using Violet.Domain.Abstractions;
using Violet.Domain.Common;

namespace Violet.Domain.Todos;

/// <summary>
/// Optional user-defined grouping for todo items. A <see cref="TodoItem"/>
/// with a null <c>ListId</c> belongs to the inbox.
/// </summary>
public sealed class TodoList : Entity, IOwnedByUser
{
    private TodoList()
    {
    }

    private TodoList(Guid ownerId, string name, string? description, string? colorHex)
    {
        OwnerId = ownerId;
        Name = name;
        Description = description;
        ColorHex = colorHex;
    }

    /// <summary>FK to the owning <c>User</c>. Every user-scoped aggregate carries this.</summary>
    public Guid OwnerId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    /// <summary>Optional 7-character CSS color (e.g. <c>#A1B2C3</c>).</summary>
    public string? ColorHex { get; private set; }

    public static TodoList Create(Guid ownerId, string name, string? description = null, string? colorHex = null)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Name is required.", nameof(name));
        }

        return new TodoList(ownerId, name, description, colorHex);
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Name is required.", nameof(name));
        }
        Name = name;
    }

    public void UpdateDescription(string? description) => Description = description;

    public void UpdateColor(string? colorHex) => ColorHex = colorHex;
}
