namespace Violet.Domain.Abstractions;

/// <summary>
/// Produces primary-key identifiers for aggregate roots. Production returns
/// UUIDv7 (time-ordered, index-friendly) per ADR-005. Tests may substitute a
/// deterministic implementation.
/// </summary>
public interface IGuidGenerator
{
    /// <summary>Returns a fresh identifier.</summary>
    Guid NewId();
}
