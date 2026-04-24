using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Auth;
using Violet.Application.Abstractions;
using Violet.Domain.Users;
using Violet.Infrastructure.Persistence;

namespace Violet.Api.Endpoints;

/// <summary>
/// Auth-related HTTP endpoints for Sprint 2: OAuth challenge, logout, session
/// probes (<c>/auth/me</c>, <c>/api/v1/auth/whoami</c>), and the minimal
/// first-login profile-completion form. Registered from <c>Program.cs</c> via
/// <see cref="MapAuthEndpoints"/>. ADR-006 §Sign-in / Sign-out.
/// </summary>
public static class AuthEndpoints
{
    /// <summary>Cookie property key carrying the "needs TZ capture" flag.</summary>
    public const string NeedsTimeZoneCaptureProperty = "needs_tz_capture";

    private const string Auth0Scheme = "Auth0";

    public sealed record AntiforgeryResponse(string RequestToken);

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").WithTags("Auth");

        auth.MapGet("/login/{provider}", LoginChallenge)
            .WithName("AuthLoginChallenge")
            .AllowAnonymous();

        auth.MapPost("/logout", Logout)
            .WithName("AuthLogout")
            .RequireAuthorization();

        auth.MapGet("/me", Me)
            .WithName("AuthMe")
            .RequireAuthorization();

        auth.MapGet("/complete-profile", CompleteProfileGet)
            .WithName("AuthCompleteProfileGet")
            .RequireAuthorization();

        auth.MapPost("/complete-profile", CompleteProfilePost)
            .WithName("AuthCompleteProfilePost")
            .RequireAuthorization();

        // Versioned alias consumed by the Python agent sidecar. Same shape
        // as /auth/me; registered under /api/v1/* so versioning rules apply.
        app.MapGet("/api/v1/auth/whoami", Me)
            .WithName("AuthWhoami")
            .RequireAuthorization()
            .Produces<WhoAmIResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // GET is safe: no CSRF on this call. Mints the cookie + request token pair
        // for subsequent unsafe /api/v1 and /auth/* requests from the SPA.
        app.MapGet("/api/v1/auth/antiforgery", GetAntiforgery)
            .WithName("AuthAntiforgery")
            .RequireAuthorization()
            .Produces<AntiforgeryResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
    }

    /// <summary>
    /// Returns an auth challenge redirecting to the provider. Validates
    /// <c>returnUrl</c> as a same-origin relative path so we can't be used
    /// as an open redirector.
    /// </summary>
    private static IResult LoginChallenge(
        string provider,
        [FromQuery] string? returnUrl,
        HttpContext http)
    {
        var scheme = ResolveScheme(provider);
        if (scheme is null)
        {
            return Results.NotFound(new { error = "unknown_provider" });
        }

        var safeReturn = SanitizeReturnUrl(returnUrl);
        var props = new AuthenticationProperties
        {
            RedirectUri = safeReturn,
        };
        return Results.Challenge(props, new[] { scheme });
    }

    /// <summary>
    /// Clears the auth cookie. Idempotent (hitting it twice in a row is
    /// fine); returns 204 to keep the SPA client simple.
    /// </summary>
    private static async Task<IResult> Logout(HttpContext http, IAntiforgery antiforgery)
    {
        await antiforgery.ValidateRequestAsync(http).ConfigureAwait(false);
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme)
            .ConfigureAwait(false);
        return Results.NoContent();
    }

    /// <summary>
    /// Mints a request token + antiforgery cookie for <c>RequestVerificationToken</c> on
    /// subsequent unsafe /api and /auth calls from the SPA. GET is not CSRF-guarded.
    /// </summary>
    private static IResult GetAntiforgery(IAntiforgery antiforgery, HttpContext http)
    {
        var tokens = antiforgery.GetAndStoreTokens(http);
        if (tokens is null || string.IsNullOrEmpty(tokens.RequestToken))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Antiforgery token unavailable");
        }
        return TypedResults.Ok(new AntiforgeryResponse(tokens.RequestToken));
    }

    /// <summary>
    /// Session probe. Used by the SPA to detect a live session and by the
    /// Python agent sidecar to resolve cookie → User.Id.
    /// </summary>
    private static async Task<Results<Ok<WhoAmIResponse>, UnauthorizedHttpResult>> Me(
        ICurrentUser currentUser,
        VioletDbContext db,
        CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated)
        {
            return TypedResults.Unauthorized();
        }

        var id = currentUser.Id;
        var user = await db.Users
            .IgnoreQueryFilters()
            .Where(u => u.Id == id)
            .Select(u => new WhoAmIResponse(u.Id, u.Email, u.DisplayName, u.IanaTimeZone))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(user);
    }

    /// <summary>
    /// Minimal inline HTML form for first-login time-zone capture. Sprint 2
    /// ships v0 UX; the SPA replaces this in a later plan. Kept deliberately
    /// tiny — no Razor dependency.
    /// </summary>
    private static IResult CompleteProfileGet([FromQuery] string? returnUrl)
    {
        var safeReturn = WebUtility.HtmlEncode(SanitizeReturnUrl(returnUrl));
        // TODO: replace with a Vue form once the SPA is wired in plan-008.
        var html = $@"<!doctype html>
<html lang=""en"">
<head>
<meta charset=""utf-8"">
<title>Complete your profile — Violet</title>
<style>body{{font-family:system-ui,sans-serif;max-width:32rem;margin:3rem auto;padding:0 1rem}}
label{{display:block;margin-top:1rem}}input,button{{font:inherit;padding:.5rem;width:100%}}
button{{margin-top:1rem;cursor:pointer}}</style>
</head>
<body>
<h1>Welcome to Violet</h1>
<p>We need your time zone to resolve due dates correctly.</p>
<form method=""post"" action=""/auth/complete-profile"">
  <input type=""hidden"" name=""returnUrl"" value=""{safeReturn}"">
  <label>Display name (optional)
    <input name=""displayName"" autocomplete=""name"">
  </label>
  <label>IANA time zone (e.g. Europe/London, America/New_York)
    <input name=""ianaTimeZone"" required autocomplete=""off"" value=""UTC"">
  </label>
  <button type=""submit"">Save</button>
</form>
</body>
</html>";
        return Results.Content(html, "text/html; charset=utf-8");
    }

    /// <summary>
    /// Accepts the posted IANA zone, validates it via <see cref="TimeZoneInfo"/>,
    /// persists to the <c>User</c>, clears the needs-capture cookie flag,
    /// redirects to the original <c>returnUrl</c>.
    /// </summary>
    private static async Task<IResult> CompleteProfilePost(
        HttpContext http,
        ICurrentUser currentUser,
        VioletDbContext db,
        IAntiforgery antiforgery,
        [FromForm] CompleteProfileRequest body,
        CancellationToken cancellationToken)
    {
        await antiforgery.ValidateRequestAsync(http).ConfigureAwait(false);

        var tz = body.IanaTimeZone?.Trim();
        if (string.IsNullOrWhiteSpace(tz))
        {
            return Results.Problem(
                title: "Time zone required",
                detail: "An IANA time zone identifier is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(tz);
        }
        catch (TimeZoneNotFoundException)
        {
            return Results.Problem(
                title: "Unknown time zone",
                detail: $"'{tz}' is not a recognised IANA time zone identifier.",
                statusCode: StatusCodes.Status400BadRequest);
        }
        catch (InvalidTimeZoneException)
        {
            return Results.Problem(
                title: "Invalid time zone",
                detail: $"'{tz}' is not a valid IANA time zone identifier.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var id = currentUser.Id;
        var user = await db.Users
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(u => u.Id == id, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return Results.Unauthorized();
        }

        user.SetTimeZone(tz);
        if (!string.IsNullOrWhiteSpace(body.DisplayName))
        {
            user.UpdateProfile(body.DisplayName.Trim(), user.Email, tz);
        }
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Re-issue the auth cookie with the updated iana_tz claim and
        // without the "needs_tz_capture" property.
        var identity = (ClaimsIdentity)http.User.Identity!;
        var newIdentity = new ClaimsIdentity(identity.AuthenticationType);
        foreach (var claim in identity.Claims.Where(c => c.Type != CurrentUserAccessor.IanaTimeZoneClaimType))
        {
            newIdentity.AddClaim(claim);
        }
        newIdentity.AddClaim(new Claim(CurrentUserAccessor.IanaTimeZoneClaimType, tz));
        var principal = new ClaimsPrincipal(newIdentity);
        await http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties()).ConfigureAwait(false);

        var returnUrl = SanitizeReturnUrl(body.ReturnUrl);
        return Results.Redirect(returnUrl);
    }

    /// <summary>
    /// Accepts only relative paths that start with a single leading slash.
    /// Rejects anything that could escape the origin: scheme-qualified URLs,
    /// protocol-relative <c>//foo</c>, backslash tricks, anything empty.
    /// </summary>
    internal static string SanitizeReturnUrl(string? returnUrl)
    {
        const string defaultUrl = "/";
        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            return defaultUrl;
        }

        var trimmed = returnUrl.Trim();
        if (!trimmed.StartsWith('/'))
        {
            return defaultUrl;
        }
        if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("/\\", StringComparison.Ordinal))
        {
            return defaultUrl;
        }
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out _))
        {
            return defaultUrl;
        }
        return trimmed;
    }

    private static string? ResolveScheme(string provider) =>
        string.Equals(provider, Auth0Scheme, StringComparison.OrdinalIgnoreCase)
            ? Auth0Scheme
            : null;

    /// <summary>
    /// Shape of <c>/auth/me</c> and <c>/api/v1/auth/whoami</c>. The SPA and
    /// the Python sidecar both consume this — any shape change requires an
    /// ADR amendment per plan-006 done-when.
    /// </summary>
    public sealed record WhoAmIResponse(Guid Id, string Email, string DisplayName, string IanaTimeZone);

    /// <summary>Form-bound body of <c>POST /auth/complete-profile</c>.</summary>
    public sealed record CompleteProfileRequest(
        [property: FromForm(Name = "ianaTimeZone")] string? IanaTimeZone,
        [property: FromForm(Name = "displayName")] string? DisplayName,
        [property: FromForm(Name = "returnUrl")] string? ReturnUrl);
}
