namespace Violet.Application.Exceptions;

/// <summary>
/// Thrown when a handler cannot locate an aggregate by the supplied identifier
/// — whether the row does not exist or it exists but belongs to another
/// owner (the global query filter hides it either way, and we deliberately
/// do not distinguish the two to avoid an enumeration oracle). Mapped to 404
/// by the <c>ExceptionToProblemDetailsHandler</c>. Plan-007 T7.
/// </summary>
public sealed class NotFoundException : Exception
{
    /// <summary>Human-readable aggregate name, e.g. <c>"TodoItem"</c>.</summary>
    public string Entity { get; }

    /// <summary>Identifier the caller supplied — stringified for the body.</summary>
    public string EntityId { get; }

    public NotFoundException(string entity, object id)
        : base($"{entity} '{id}' was not found.")
    {
        Entity = entity ?? throw new ArgumentNullException(nameof(entity));
        EntityId = (id ?? throw new ArgumentNullException(nameof(id))).ToString() ?? string.Empty;
    }
}
