using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Violet.Api.Idempotency;
using Violet.Application.Abstractions;
using AppValidationException = Violet.Application.Exceptions.ValidationException;

namespace Violet.Api.Endpoints.Filters;

/// <summary>
/// Endpoint filter honouring the <c>Idempotency-Key</c> header per ADR-007.
/// Plan-007 T13.
/// </summary>
/// <remarks>
/// Behavior:
/// <list type="bullet">
///   <item>No header → pass through untouched.</item>
///   <item>Header present + cache hit + same body hash → replay cached status+body.</item>
///   <item>Header present + cache hit + different body hash → throw
///       <see cref="AppValidationException"/> → 422 (mapped by the exception handler).</item>
///   <item>Header present + cache miss → run the handler, buffer the response,
///       persist it under (OwnerId, key, hash), then flush to the wire.</item>
/// </list>
/// The body is read once (<c>Request.EnableBuffering()</c>) so downstream
/// model-binding still sees the stream.
/// </remarks>
public sealed class IdempotencyKeyFilter : IEndpointFilter
{
    /// <summary>Standard client header; case-insensitive match.</summary>
    public const string HeaderName = "Idempotency-Key";

    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var http = context.HttpContext;

        if (!http.Request.Headers.TryGetValue(HeaderName, out var keyHeader)
            || string.IsNullOrWhiteSpace(keyHeader.ToString()))
        {
            return await next(context).ConfigureAwait(false);
        }

        var key = keyHeader.ToString().Trim();
        var currentUser = http.RequestServices.GetRequiredService<ICurrentUser>();
        if (!currentUser.IsAuthenticated)
        {
            // Shouldn't happen behind RequireUser, but the contract is clear:
            // idempotency keys are always scoped to an owner id.
            return await next(context).ConfigureAwait(false);
        }
        var ownerId = currentUser.Id;

        var bodyHash = await HashRequestBodyAsync(http, http.RequestAborted).ConfigureAwait(false);

        var store = http.RequestServices.GetRequiredService<IIdempotencyStore>();
        var cached = await store.GetAsync(ownerId, key, http.RequestAborted).ConfigureAwait(false);
        if (cached is not null)
        {
            if (!string.Equals(cached.BodyHash, bodyHash, StringComparison.Ordinal))
            {
                throw new AppValidationException(
                    "idempotencyKey",
                    "Reused key with different payload");
            }
            // Replay.
            http.Response.StatusCode = cached.StatusCode;
            http.Response.ContentType = "application/json";
            await http.Response.Body.WriteAsync(cached.ResponseBody, http.RequestAborted).ConfigureAwait(false);
            return Results.Empty;
        }

        // First hit — buffer the response so we can cache it.
        var originalBody = http.Response.Body;
        using var buffer = new MemoryStream();
        http.Response.Body = buffer;
        object? result;
        try
        {
            result = await next(context).ConfigureAwait(false);
            // If the handler returned an IResult, execute it against the buffered stream.
            if (result is IResult handlerResult)
            {
                await handlerResult.ExecuteAsync(http).ConfigureAwait(false);
                // Suppress the framework re-executing the result downstream.
                result = Results.Empty;
            }
        }
        finally
        {
            http.Response.Body = originalBody;
        }

        var bytes = buffer.ToArray();
        if (http.Response.StatusCode is >= 200 and < 300)
        {
            await store.PutAsync(
                    ownerId, key, bodyHash, bytes, http.Response.StatusCode, http.RequestAborted)
                .ConfigureAwait(false);
        }
        if (bytes.Length > 0)
        {
            await originalBody.WriteAsync(bytes, http.RequestAborted).ConfigureAwait(false);
        }
        return result;
    }

    private static async Task<string> HashRequestBodyAsync(
        HttpContext http,
        CancellationToken cancellationToken)
    {
        http.Request.EnableBuffering();
        http.Request.Body.Position = 0;

        using var sha = SHA256.Create();
        var buffer = new byte[8192];
        int read;
        while ((read = await http.Request.Body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            sha.TransformBlock(buffer, 0, read, null, 0);
        }
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        http.Request.Body.Position = 0;

        var hash = sha.Hash ?? Array.Empty<byte>();
        var sb = new StringBuilder(hash.Length * 2);
        foreach (var b in hash)
        {
            sb.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}
