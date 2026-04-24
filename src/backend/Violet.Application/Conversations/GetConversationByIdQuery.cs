using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;

namespace Violet.Application.Conversations;

/// <summary>
/// Loads a conversation plus its full message list for the detail view.
/// Plan-007 T27.
/// </summary>
public sealed record GetConversationByIdQuery(Guid Id) : IRequest<ConversationDto>;

public sealed class GetConversationByIdHandler : IRequestHandler<GetConversationByIdQuery, ConversationDto>
{
    private readonly IVioletDbContext _db;

    public GetConversationByIdHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<ConversationDto> Handle(GetConversationByIdQuery request, CancellationToken cancellationToken)
    {
        // Owner-scoped by global query filter. Include is permitted here per
        // ADR-005 because Messages is an owned child of the Conversation
        // aggregate — not a cross-aggregate navigation.
        var conversation = await _db.Conversations
            .Include(c => c.Messages)
            .SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (conversation is null)
        {
            throw new NotFoundException("Conversation", request.Id);
        }

        var messages = conversation.Messages
            .OrderBy(m => m.CreatedAt)
            .Select(m => new MessageDto(
                m.Id, m.Role, m.Content, m.TokensIn, m.TokensOut, m.ToolCallsJson, m.CreatedAt))
            .ToList();

        return new ConversationDto(
            conversation.Id,
            conversation.Type,
            conversation.StartedAt,
            conversation.LastMessageAt,
            messages);
    }
}
