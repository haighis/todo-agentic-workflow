namespace Violet.Api.Idempotency;

/// <summary>
/// Abstracts the backing store for idempotency-key replay. Plan-007 T13.
/// </summary>
/// <remarks>
/// Sprint 3 ships an in-process <c>IMemoryCache</c> implementation. A
/// multi-instance deployment would swap this for a shared cache (Redis,
/// SQL, etc.) without touching the endpoint filter. Sliding 24h TTL is
/// enforced by the implementation, not the contract.
/// </remarks>
public interface IIdempotencyStore
{
    /// <summary>
    /// Look up a previously cached response for <paramref name="ownerId"/> +
    /// <paramref name="key"/>. Returns <c>null</c> on miss.
    /// </summary>
    Task<CachedResponse?> GetAsync(Guid ownerId, string key, CancellationToken cancellationToken);

    /// <summary>
    /// Store <paramref name="responseBody"/> (+status, +body hash) against
    /// <paramref name="ownerId"/> + <paramref name="key"/>. The body hash is
    /// kept so a subsequent call with the same key but a different payload
    /// can be rejected with 422.
    /// </summary>
    Task PutAsync(
        Guid ownerId,
        string key,
        string bodyHash,
        byte[] responseBody,
        int statusCode,
        CancellationToken cancellationToken);
}

/// <summary>
/// The replay payload. <see cref="BodyHash"/> is the SHA-256 of the original
/// request body (hex), used to detect key-reuse-with-different-payload.
/// </summary>
public sealed record CachedResponse(
    string BodyHash,
    byte[] ResponseBody,
    int StatusCode);
