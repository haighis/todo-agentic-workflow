using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Domain.Enums;

namespace Violet.Application.Conversations;

/// <summary>Paged list of recent conversation summaries. Plan-007 T27.</summary>
public sealed record GetConversationsQuery(int Page = 1, int PageSize = 20) : IRequest<PagedConversationsResult>;

public sealed record PagedConversationsResult(
    IReadOnlyList<ConversationSummaryDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed class GetConversationsHandler : IRequestHandler<GetConversationsQuery, PagedConversationsResult>
{
    private readonly IVioletDbContext _db;

    public GetConversationsHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<PagedConversationsResult> Handle(GetConversationsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var total = await _db.Conversations.CountAsync(cancellationToken).ConfigureAwait(false);

        var rows = await _db.Conversations
            .OrderByDescending(c => c.LastMessageAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id, c.Type, c.LastMessageAt,
                MessageCount = c.Messages.Count,
                LastUserPreview = c.Messages
                    .Where(m => m.Role == MessageRole.User)
                    .OrderByDescending(m => m.CreatedAt)
                    .Select(m => m.Content)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rows
            .Select(r => new ConversationSummaryDto(
                r.Id, r.Type, r.LastMessageAt, r.MessageCount,
                string.IsNullOrWhiteSpace(r.LastUserPreview)
                    ? null
                    : r.LastUserPreview.Length > 80 ? r.LastUserPreview[..80] : r.LastUserPreview))
            .ToList();

        return new PagedConversationsResult(items, total, page, pageSize);
    }
}
