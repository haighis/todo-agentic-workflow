using MediatR;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Conversations;
using Violet.Domain.Enums;

namespace Violet.Application.Internal;

/// <summary>
/// Sidecar command — create a <c>Conversation</c> of type
/// <see cref="ConversationType.WeeklyReview"/> capturing the agent's
/// generated weekly-review summary. Plan-007 T29d.
/// </summary>
/// <remarks>
/// The payload body (markdown, bullets, etc.) is stored as the first
/// assistant <c>Message</c> inside the new conversation. Ownership is
/// implicit: the handler stamps <c>ICurrentUser.Id</c>; the sidecar's
/// <c>X-Acting-User-Id</c> already authenticated that principal.
/// </remarks>
public sealed record CreateWeeklyReviewCommand(string Summary) : IRequest<CreateWeeklyReviewResult>;

public sealed record CreateWeeklyReviewResult(Guid ConversationId, Guid MessageId);

public sealed class CreateWeeklyReviewHandler
    : IRequestHandler<CreateWeeklyReviewCommand, CreateWeeklyReviewResult>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public CreateWeeklyReviewHandler(
        IVioletDbContext db,
        ICurrentUser currentUser,
        IClock clock)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public async Task<CreateWeeklyReviewResult> Handle(
        CreateWeeklyReviewCommand request,
        CancellationToken cancellationToken)
    {
        var conversation = Conversation.Start(
            _currentUser.Id,
            _clock.UtcNow,
            ConversationType.WeeklyReview);

        var summary = string.IsNullOrWhiteSpace(request.Summary)
            ? "(empty review)"
            : request.Summary;
        var message = conversation.AppendMessage(
            MessageRole.Assistant,
            summary,
            _clock.UtcNow);

        _db.Conversations.Add(conversation);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new CreateWeeklyReviewResult(conversation.Id, message.Id);
    }
}
