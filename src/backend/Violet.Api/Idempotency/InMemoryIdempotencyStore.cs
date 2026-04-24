using Microsoft.Extensions.Caching.Memory;

namespace Violet.Api.Idempotency;

/// <summary>
/// <see cref="IMemoryCache"/>-backed idempotency store with a 24h sliding
/// TTL. Keyed on the composite (<c>ownerId</c>, <c>key</c>) tuple so two
/// different users cannot collide on the same client-chosen key. Plan-007 T13.
/// </summary>
/// <remarks>
/// Singleton by design — the cache is process-local. Sliding expiration
/// refreshes the entry every time the caller replays with the same key,
/// matching the "24h from last use" semantics described in the ADR. Scale
/// past one host by swapping this implementation for a distributed cache.
/// </remarks>
public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    /// <summary>Sliding TTL for cached responses.</summary>
    public static readonly TimeSpan SlidingTtl = TimeSpan.FromHours(24);

    private readonly IMemoryCache _cache;

    public InMemoryIdempotencyStore(IMemoryCache cache)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    public Task<CachedResponse?> GetAsync(Guid ownerId, string key, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(Compose(ownerId, key), out var value) && value is CachedResponse cached)
        {
            return Task.FromResult<CachedResponse?>(cached);
        }
        return Task.FromResult<CachedResponse?>(null);
    }

    public Task PutAsync(
        Guid ownerId,
        string key,
        string bodyHash,
        byte[] responseBody,
        int statusCode,
        CancellationToken cancellationToken)
    {
        var entry = new CachedResponse(bodyHash, responseBody, statusCode);
        _cache.Set(Compose(ownerId, key), entry, new MemoryCacheEntryOptions
        {
            SlidingExpiration = SlidingTtl,
        });
        return Task.CompletedTask;
    }

    private static string Compose(Guid ownerId, string key) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"idem::{ownerId:N}::{key}");
}
