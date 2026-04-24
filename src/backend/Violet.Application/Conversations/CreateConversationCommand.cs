using MediatR;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Conversations;
using Violet.Domain.Enums;

namespace Violet.Application.Conversations;

/// <summary>Starts a new conversation for the current user. Plan-007 T27.</summary>
public sealed record CreateConversationCommand(ConversationType Type = ConversationType.Chat)
    : IRequest<ConversationDto>;

public sealed class CreateConversationHandler : IRequestHandler<CreateConversationCommand, ConversationDto>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public CreateConversationHandler(IVioletDbContext db, ICurrentUser currentUser, IClock clock)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public async Task<ConversationDto> Handle(CreateConversationCommand request, CancellationToken cancellationToken)
    {
        var conversation = Conversation.Start(_currentUser.Id, _clock.UtcNow, request.Type);
        _db.Conversations.Add(conversation);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new ConversationDto(
            conversation.Id,
            conversation.Type,
            conversation.StartedAt,
            conversation.LastMessageAt,
            Array.Empty<MessageDto>());
    }
}
