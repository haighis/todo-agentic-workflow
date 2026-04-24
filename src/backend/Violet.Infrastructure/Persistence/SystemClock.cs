using Violet.Domain.Abstractions;

namespace Violet.Infrastructure.Persistence;

/// <summary>
/// Production <see cref="IClock"/> implementation — delegates to
/// <see cref="DateTime.UtcNow"/>. Registered as a singleton in
/// <see cref="DependencyInjection.AddVioletPersistence"/> via
/// <c>TryAddSingleton</c> so tests can substitute <c>TestClock</c> before
/// the Infrastructure registrations run.
/// </summary>
internal sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
