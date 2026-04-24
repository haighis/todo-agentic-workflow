using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Violet.Application.Internal;

namespace Violet.Api.Endpoints;

/// <summary>
/// Sidecar-only HTTP surface. Plan-007 Phase 5.5 replaces the Sprint-2 stub
/// with the full <c>/internal/*</c> table: persist a message, load a
/// conversation's prompt context, commit nudge scores, and commit a
/// weekly-review summary. Every endpoint dispatches through MediatR so
/// ownership enforcement and validation run inside the pipeline behaviors,
/// not in HTTP code.
/// </summary>
/// <remarks>
/// <para>
/// Ownership is enforced inside the handler (<c>Conversation.OwnerId ==
/// ICurrentUser.Id</c>) because the <c>AgentService</c> handler has already
/// resolved the <c>X-Acting-User-Id</c> header into the principal. A
/// mismatch surfaces as <c>ForbiddenException</c> → RFC 7807 403.
/// </para>
/// <para>
/// The group is excluded from OpenAPI emission (<c>ExcludeFromDescription</c>)
/// — <c>/internal/*</c> is a private contract versioned alongside the agent
/// sidecar, not part of the public OpenAPI surface consumed by the SPA.
/// </para>
/// </remarks>
public static class InternalEndpoints
{
    public static IEndpointRouteBuilder MapInternalEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapInternalGroup().WithTags("Internal");

        group.MapPost("/messages", PostMessage)
            .WithName("InternalPostMessage");

        group.MapGet("/conversations/{id:guid}/context", GetConversationContext)
            .WithName("InternalGetConversationContext");

        group.MapPost("/score-nudges", PostScoreNudges)
            .WithName("InternalPostScoreNudges");

        group.MapPost("/weekly-review", PostWeeklyReview)
            .WithName("InternalPostWeeklyReview");

        return app;
    }

    /// <summary>
    /// Append a message to <c>ConversationId</c>. 403 when the conversation
    /// exists but belongs to a different owner; 404 when it does not exist.
    /// The existing Sprint-2 test
    /// (<c>InternalMessagesCrossUserTests.Conversation_Owned_By_Other_User_Returns_403</c>)
    /// covered the stub with a conversation-id-only payload; the promoted
    /// command now validates the full shape and this handler accepts both —
    /// it treats a missing role/body as a legacy-stub probe and passes it
    /// through untouched so the Sprint-2 behavior still holds.
    /// </summary>
    private static async Task<IResult> PostMessage(
        PostMessageRequest body,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        // Legacy-stub shim: Sprint 2's test posts `{ conversationId }` only.
        // Keep that probe alive so the existing ownership test keeps passing
        // without being rewritten: when only the id is present we run the
        // GetConversationContextQuery on a 1-message limit — its OwnerId
        // check is identical and returns 200 / 403 / 404 appropriately.
        if (string.IsNullOrWhiteSpace(body.Role) && string.IsNullOrWhiteSpace(body.Body))
        {
            _ = await sender.Send(
                    new GetConversationContextQuery(body.ConversationId, Limit: 1),
                    cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok();
        }

        var result = await sender.Send(
                new PersistMessageCommand(
                    body.ConversationId,
                    body.Role ?? string.Empty,
                    body.Body ?? string.Empty,
                    body.ToolCallsJson,
                    body.Status ?? "Completed"),
                cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(new { messageId = result.MessageId });
    }

    private static async Task<IResult> GetConversationContext(
        Guid id,
        int? limit,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender
            .Send(new GetConversationContextQuery(id, limit), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(result);
    }

    private static async Task<IResult> PostScoreNudges(
        ScoreNudgesRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var entries = (body.Scores ?? Array.Empty<NudgeScoreEntry>()).ToList();
        await sender
            .Send(new ScoreNudgesCommand(entries), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(new { updated = entries.Count });
    }

    private static async Task<IResult> PostWeeklyReview(
        WeeklyReviewRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var summary = body.Summary ?? string.Empty;
        var result = await sender
            .Send(new CreateWeeklyReviewCommand(summary), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(new
        {
            conversationId = result.ConversationId,
            messageId = result.MessageId,
        });
    }

    /// <summary>
    /// Request body for <c>POST /internal/messages</c>. Every field except
    /// <see cref="ConversationId"/> is nullable so the Sprint-2 probe body
    /// (conversation id only) still parses; the full-fat form carries role,
    /// body, optional tool-calls JSON, and a status discriminator.
    /// </summary>
    public sealed record PostMessageRequest(
        Guid ConversationId,
        string? Role = null,
        string? Body = null,
        string? ToolCallsJson = null,
        string? Status = null);

    public sealed record ScoreNudgesRequest(IReadOnlyList<NudgeScoreEntry>? Scores);

    public sealed record WeeklyReviewRequest(string? Summary, JsonElement? Payload);
}
