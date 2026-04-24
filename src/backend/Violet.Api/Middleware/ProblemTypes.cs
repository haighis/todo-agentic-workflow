namespace Violet.Api.Middleware;

/// <summary>
/// Canonical <c>type</c> URIs for every RFC 7807 <c>ProblemDetails</c> shape
/// the API emits. Centralising them here keeps the exception-to-problem
/// mapping in one place and lets docs link back to the error taxonomy.
/// Plan-007 T9.
/// </summary>
/// <remarks>
/// The base domain <c>docs.violet.example</c> is a placeholder — no actual
/// site is hosted there yet; the URIs are opaque identifiers per RFC 7807
/// §3.1 and resolvability is optional. When the docs site is wired up the
/// constants below are the only place to change.
/// </remarks>
public static class ProblemTypes
{
    /// <summary>Base URI all error types share.</summary>
    public const string Base = "https://docs.violet.example/errors/";

    public const string NotFound = Base + "not-found";
    public const string Validation = Base + "validation";
    public const string Conflict = Base + "conflict";
    public const string Forbidden = Base + "forbidden";
    public const string Unauthorized = Base + "unauthorized";
    public const string TooManyRequests = Base + "too-many-requests";
    public const string Internal = Base + "internal";
}
