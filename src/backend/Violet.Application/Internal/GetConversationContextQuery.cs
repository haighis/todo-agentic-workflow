using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;

namespace Violet.Application.Internal;

/// <summary>
/// Sidecar query — fetch everything the agent needs to prompt a response:
/// the user profile, a placeholder today summary, and the last N messages.
/// Plan-007 T29c.
/// </summary>
/// <remarks>
/// <paramref name="Limit"/> defaults to 20 and is clamped to [1,50]. The
/// "today summary" is a placeholder <c>{ overdue:[], dueToday:[] }</c>
/// pending the real aggregation in Phase 5.
/// </remarks>
public sealed record GetConversationContextQuery(
    Guid ConversationId,
    int? Limit = null) : IRequest<ConversationContextDto>;

public sealed record ConversationContextDto(
    UserContextDto User,
    TodaySummaryDto Today,
    IReadOnlyList<ContextMessageDto> Messages);

public sealed record UserContextDto(Guid Id, string DisplayName, string IanaTimeZone);

public sealed record TodaySummaryDto(
    IReadOnlyList<Guid> Overdue,
    IReadOnlyList<Guid> DueToday)
{
    public static TodaySummaryDto Empty => new(Array.Empty<Guid>(), Array.Empty<Guid>());
}

public sealed record ContextMessageDto(
    string Role,
    string Body,
    string? ToolCallsJson);

public sealed class GetConversationContextHandler
    : IRequestHandler<GetConversationContextQuery, ConversationContextDto>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 50;

    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public GetConversationContextHandler(IVioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<ConversationContextDto> Handle(
        GetConversationContextQuery request,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(request.Limit ?? DefaultLimit, 1, MaxLimit);

        var conversation = await _db.Conversations
            .IgnoreQueryFilters()
            .Include(c => c.Messages)
            .SingleOrDefaultAsync(c => c.Id == request.ConversationId, cancellationToken)
            .ConfigureAwait(false);
        if (conversation is null)
        {
            throw new NotFoundException("Conversation", request.ConversationId);
        }
        if (conversation.OwnerId != _currentUser.Id)
        {
            throw new ForbiddenException("Acting user does not own the target conversation.");
        }

        var user = await _db.Users
            .IgnoreQueryFilters()
            .Where(u => u.Id == conversation.OwnerId)
            .Select(u => new UserContextDto(u.Id, u.DisplayName, u.IanaTimeZone))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            throw new NotFoundException("User", conversation.OwnerId);
        }

        // Most-recent `limit` messages, returned oldest-first so the agent
        // can splice them into its prompt in chronological order.
        var messages = conversation.Messages
            .OrderByDescending(m => m.CreatedAt)
            .Take(limit)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new ContextMessageDto(
                m.Role.ToString(),
                m.Content,
                m.ToolCallsJson))
            .ToList();

        return new ConversationContextDto(user, TodaySummaryDto.Empty, messages);
    }
}
