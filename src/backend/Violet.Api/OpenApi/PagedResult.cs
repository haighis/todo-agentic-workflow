namespace Violet.Api.OpenApi;

/// <summary>
/// Canonical paginated envelope for every <c>GET</c> list endpoint under
/// <c>/api/v1/*</c>. Plan-007 T16.
/// </summary>
/// <remarks>
/// <see cref="NextCursor"/> is reserved for the future cursor-paginated
/// endpoints; Sprint-3 offset-pagination endpoints always emit <c>null</c>.
/// The schema filter in <see cref="PagedResultSchemaFilter"/> forces the
/// property into the Swagger document so clients see the full contract.
/// </remarks>
/// <typeparam name="T">The item type.</typeparam>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    string? NextCursor);
