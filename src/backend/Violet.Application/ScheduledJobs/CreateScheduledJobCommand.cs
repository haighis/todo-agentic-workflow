using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Notifications;
using Violet.Domain.Common;
using Violet.Domain.Enums;

namespace Violet.Application.ScheduledJobs;

/// <summary>
/// Schedule a notification dispatch via the public API. Plan-002 T21.
/// </summary>
public sealed record CreateScheduledJobCommand(
    DateTimeOffset ScheduledFor,
    ScheduledJobType JobType,
    string TemplateId,
    Channel Channel,
    Dictionary<string, string> TemplateData,
    Guid? RelatedEntityId) : IRequest<ScheduledJobDto>;

public sealed class CreateScheduledJobValidator : AbstractValidator<CreateScheduledJobCommand>
{
    public CreateScheduledJobValidator()
    {
        RuleFor(x => x.TemplateId).NotEmpty().MaximumLength(FieldMaxLengths.ScheduledJobTemplateId);
        RuleFor(x => x.JobType).IsInEnum();
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.TemplateData).NotNull();
    }
}

public sealed class CreateScheduledJobHandler : IRequestHandler<CreateScheduledJobCommand, ScheduledJobDto>
{
    private readonly INotificationScheduler _scheduler;
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public CreateScheduledJobHandler(
        INotificationScheduler scheduler,
        IVioletDbContext db,
        ICurrentUser currentUser)
    {
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<ScheduledJobDto> Handle(
        CreateScheduledJobCommand request, CancellationToken cancellationToken)
    {
        var id = await _scheduler.ScheduleAsync(
            userId: _currentUser.Id,
            channel: request.Channel,
            templateId: request.TemplateId,
            templateData: request.TemplateData ?? new Dictionary<string, string>(),
            at: request.ScheduledFor,
            jobType: request.JobType,
            relatedEntityId: request.RelatedEntityId,
            ct: cancellationToken).ConfigureAwait(false);

        var row = await _db.ScheduledJobs.SingleAsync(j => j.Id == id, cancellationToken)
            .ConfigureAwait(false);
        return new ScheduledJobDto(
            row.Id, row.JobType, row.ScheduledFor, row.Status,
            row.HangfireJobId, row.RelatedEntityId, row.CreatedAt, row.UpdatedAt);
    }
}
