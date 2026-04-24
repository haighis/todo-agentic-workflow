namespace Violet.Api.OpenApi;

/// <summary>
/// Shared paging query parameters for list endpoints. Plan-007 T16.
/// </summary>
/// <remarks>
/// Handlers clamp values to safe bounds (<c>Page &gt;= 1</c>,
/// <c>1 ≤ PageSize ≤ 100</c>). The record sits in the API layer because
/// handlers live in <c>Violet.Application</c> and should not depend on HTTP
/// query binding types; per-query request DTOs declare their own bindable
/// parameters and pass these defaults forward.
/// </remarks>
public sealed record PagingQuery(int Page = 1, int PageSize = 20);
