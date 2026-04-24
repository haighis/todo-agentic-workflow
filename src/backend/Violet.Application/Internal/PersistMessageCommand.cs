using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain.Abstractions;
using Violet.Domain.Enums;

namespace Violet.Application.Internal;

/// <summary>
/// Sidecar command — append a <c>Message</c> to the named conversation after
/// verifying the acting user owns it. Plan-007 T29b.
/// </summary>
/// <remarks>
/// Issued from <c>POST /internal/messages</c>. The caller is the Python
/// agent sidecar authenticated via the <c>AgentService</c> scheme; the
/// <c>X-Acting-User-Id</c> header was already resolved into
/// <see cref="ICurrentUser.Id"/> by the auth handler, so the ownership
/// check here compares <c>Conversation.OwnerId</c> to that value and
/// throws <see cref="ForbiddenException"/> on mismatch.
/// </remarks>
public sealed record PersistMessageCommand(
    Guid ConversationId,
    string Role,
    string Body,
    string? ToolCallsJson,
    string Status) : IRequest<PersistMessageResult>;

/// <summary>Return shape — the generated message id.</summary>
public sealed record PersistMessageResult(Guid MessageId);

public sealed class PersistMessageValidator : AbstractValidator<PersistMessageCommand>
{
    public PersistMessageValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
        RuleFor(x => x.Body).NotEmpty();
        RuleFor(x => x.Role)
            .Must(role => string.Equals(role, "user", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "assistant", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Role must be 'user' or 'assistant'.");
        RuleFor(x => x.Status)
            .Must(status => string.Equals(status, "Completed", StringComparison.Ordinal)
                || string.Equals(status, "Truncated", StringComparison.Ordinal)
                || string.Equals(status, "Failed", StringComparison.Ordinal))
            .WithMessage("Status must be 'Completed', 'Truncated', or 'Failed'.");
    }
}

public sealed class PersistMessageHandler : IRequestHandler<PersistMessageCommand, PersistMessageResult>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public PersistMessageHandler(IVioletDbContext db, ICurrentUser currentUser, IClock clock)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public async Task<PersistMessageResult> Handle(
        PersistMessageCommand request,
        CancellationToken cancellationToken)
    {
        // IgnoreQueryFilters here because the agent-service principal is
        // populated before the global filter would run; we enforce
        // ownership explicitly below.
        var conversation = await _db.Conversations
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(c => c.Id == request.ConversationId, cancellationToken)
            .ConfigureAwait(false);
        if (conversation is null)
        {
            throw new NotFoundException("Conversation", request.ConversationId);
        }
        if (conversation.OwnerId != _currentUser.Id)
        {
            throw new ForbiddenException(
                "Acting user does not own the target conversation.");
        }

        var role = string.Equals(request.Role, "assistant", StringComparison.OrdinalIgnoreCase)
            ? MessageRole.Assistant
            : MessageRole.User;

        var message = conversation.AppendMessage(
            role,
            request.Body,
            _clock.UtcNow,
            tokensIn: 0,
            tokensOut: 0,
            toolCallsJson: request.ToolCallsJson);

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PersistMessageResult(message.Id);
    }
}
