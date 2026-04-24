namespace Violet.Domain.Abstractions;

/// <summary>
/// Abstracts the ambient "now" so domain- and infrastructure-level code can
/// be tested without reading the wall clock. Production binds this to
/// <c>SystemClock</c> (which returns <see cref="DateTime.UtcNow"/>); tests
/// bind it to <c>TestClock</c> so they can assert exact timestamps and
/// advance time explicitly (ADR-009 testing rules).
/// </summary>
public interface IClock
{
    /// <summary>The current UTC instant.</summary>
    DateTime UtcNow { get; }
}
