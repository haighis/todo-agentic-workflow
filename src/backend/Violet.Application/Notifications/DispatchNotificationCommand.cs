/usr/bin/bash: warning: setlocale: LC_ALL: cannot change locale (en_US.UTF-8): No such file or directory
bash: warning: setlocale: LC_ALL: cannot change locale (en_US.UTF-8): No such file or directory
using System.Diagnostics;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;

namespace Violet.Application.Notifications;

/// <summary>
/// Dispatches a single notification through the channel pipeline. Plan-002 T10.
/// </summary>
/// <remarks>
/// Pipeline:
/// <list type="number">
///   <item>Look up the user's <see cref="NotificationPreference"/> and the
///         binding for <paramref name="Channel"/>; bail to <c>SkippedDisabled</c>
///         when the binding is missing or disabled.</item>
///   <item>Honour quiet hours — return <c>Deferred</c> when the local
///         clock is inside the window. Sprint 4 is UTC-only; tz-aware
///         evaluation is deferred to plan-002 Phase 4 (T14 in the plan doc).</item>
///   <item>Honour the per-channel daily cap via <see cref="IDailyDispatchCap"/>.</item>
///   <item>Render the template; compute the idempotency key.</item>
///   <item>Hand off to the channel registry's dispatcher behind the retry
///         policy. On exhaustion, persist a <see cref="FailedDispatch"/> row.</item>
/// </list>
/// Returns the final <see cref="DispatchOutcome"/> so callers (the Hangfire
/// job entry point in particular) can update the user's <c>ScheduledJob</c>
/// row to <c>Succeeded</c> / <c>Failed</c>.
/// </remarks>
public sealed record DispatchNotificationCommand(
    Guid UserId,
    Channel Channel,
    string TemplateId,
    Dictionary<string, string> TemplateData) : IRequest<DispatchOutcome>;

public enum DispatchOutcomeKind
{
    Sent = 0,
    Deferred = 1,
    SkippedDisabled = 2,
    SkippedCap = 3,
    Failed = 4,
}

public sealed record DispatchOutcome(
    DispatchOutcomeKind Kind,
    string? ProviderMessageId,
    string? ErrorCode,
    string? ErrorMessage,
    int Attempts);

public sealed class DispatchNotificationHandler : IRequestHandler<DispatchNotificationCommand, DispatchOutcome>
{
    private readonly IVioletDbContext _db;
    private readonly INotificationChannelRegistry _registry;
    private readonly INotificationTemplateRenderer _renderer;
    private readonly IDailyDispatchCap _dailyCap;
    private readonly IClock _clock;
    private readonly ILogger<DispatchNotificationHandler> _logger;

    public DispatchNotificationHandler(
        IVioletDbContext db,
        INotificationChannelRegistry registry,
        INotificationTemplateRenderer renderer,
        IDailyDispatchCap dailyCap,
        IClock clock,
        ILogger<DispatchNotificationHandler> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _dailyCap = dailyCap ?? throw new ArgumentNullException(nameof(dailyCap));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<DispatchOutcome> Handle(
        DispatchNotificationCommand request, CancellationToken cancellationToken)
    {
        // Load notification preferences explicitly for the target user to ensure
        // the global query filter is not bypassed by impersonation contexts.
        var pref = await _db.NotificationPreferences
            .Include(p => p.ChannelBindings)
            .Where(p => p.OwnerId == request.UserId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        var binding = pref?.ChannelBindings.FirstOrDefault(b => b.Channel == request.Channel);

        // Defense-in-depth: verify ownership even if the query returned something.
        if (pref is not null && pref.OwnerId != request.UserId)
        {
            binding = null;
        }

        if (binding is null || !binding.IsEnabled)
        {
            NotificationMetrics.Dispatched.WithLabels(request.Channel.ToString(), "skipped_disabled").Inc();
            return new DispatchOutcome(DispatchOutcomeKind.SkippedDisabled, null, null, null, 0);
        }

        var now = _clock.UtcNow;
        if (IsInQuietHours(binding.QuietHoursStartLocal, binding.QuietHoursEndLocal, TimeOnly.FromDateTime(now)))
        {
            NotificationMetrics.Dispatched.WithLabels(request.Channel.ToString(), "deferred_quiet").Inc();
            return new DispatchOutcome(DispatchOutcomeKind.Deferred, null, null,
                "Inside quiet-hours window.", 0);
        }

        if (!_dailyCap.TryConsume(request.UserId, request.Channel, binding.DailyCap, now.Date))
        {
            NotificationMetrics.Dispatched.WithLabels(request.Channel.ToString(), "skipped_cap").Inc();
            return new DispatchOutcome(DispatchOutcomeKind.SkippedCap, null, null,
                "Daily cap reached.", 0);
        }

        var rendered = _renderer.Render(request.TemplateId, request.TemplateData);
        var idempotencyKey = NotificationIdempotencyKey.Compute(
            request.UserId, request.Channel, request.TemplateId, request.TemplateData, now);
        var outbound = new OutboundMessage(
            UserId: request.UserId,
            Address: binding.Address,
            Subject: rendered.Subject,
            Body: rendered.Body,
            TemplateId: request.TemplateId,
            TemplateData: request.TemplateData,
            IdempotencyKey: idempotencyKey);

        var dispatcher = _registry.Resolve(request.Channel);
        var stopwatch = Stopwatch.StartNew();
        var attempt = await NotificationRetryPolicy.ExecuteAsync(
                dispatcher,
                outbound,
                onRetry: (n, prev) =>
                {
                    NotificationMetrics.Retries
                        .WithLabels(request.Channel.ToString(), prev.ErrorCode ?? "unknown")
                        .Inc();
                    _logger.LogInformation(
                        "Retrying notification (attempt {Attempt}) on channel {Channel}: {Code}.",
                        n + 1, request.Channel, prev.ErrorCode);
                },
                ct: cancellationToken)
            .ConfigureAwait(false);
        stopwatch.Stop();

        var outcomeLabel = attempt.Result.Success ? "sent" : (attempt.Result.IsTransient ? "transient_fail" : "permanent_fail");
        NotificationMetrics.Dispatched.WithLabels(request.Channel.ToString(), outcomeLabel).Inc();
        NotificationMetrics.DispatchDuration
            .WithLabels(request.Channel.ToString(), outcomeLabel)
            .Observe(stopwatch.Elapsed.TotalSeconds);

        if (attempt.Result.Success)
        {
            return new DispatchOutcome(
                DispatchOutcomeKind.Sent, attempt.Result.ProviderMessageId, null, null, attempt.Attempts);
        }

        var failure = FailedDispatch.Record(
            ownerId: request.UserId,
            channel: request.Channel,
            templateId: request.TemplateId,
            errorCode: attempt.Result.ErrorCode,
            errorMessage: attempt.Result.ErrorMessage,
            attempts: attempt.Attempts,
            wasTransient: attempt.Result.IsTransient,
            occurredUtc: now,
            providerMessageId: attempt.Result.ProviderMessageId);
        _db.FailedDispatches.Add(failure);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        // Plan-002 T34 — dead-letter audit record. Never include the rendered
        // body; the structured keys are what the Grafana dashboard queries on.
        _logger.LogError(
            "Notification permanently failed after retries: "
            + "{UserId} {Channel} {TemplateId} {ProviderMessageId} {ErrorCode} {Attempts}",
            request.UserId,
            request.Channel,
            request.TemplateId,
            attempt.Result.ProviderMessageId,
            attempt.Result.ErrorCode,
            attempt.Attempts);

        return new DispatchOutcome(
            DispatchOutcomeKind.Failed,
            null,
            attempt.Result.ErrorCode,
            attempt.Result.ErrorMessage,
            attempt.Attempts);
    }

    /// <summary>
    /// True when <paramref name="now"/> falls inside the quiet-hours window
    /// described by <paramref name="start"/> / <paramref name="end"/>. Treated
    /// as UTC for Sprint 4 (per plan caveat). Both null → never quiet; one
    /// null → never quiet (we don't guess the missing bound). Windows that
    /// wrap midnight (e.g. 22:00 → 07:00) are supported.
    /// </summary>
    internal static bool IsInQuietHours(TimeOnly? start, TimeOnly? end, TimeOnly now)
    {
        if (start is null || end is null)
        {
            return false;
        }
        var s = start.Value;
        var e = end.Value;
        if (s == e)
        {
            return false;
        }
        return s < e
            ? now >= s && now < e
            : now >= s || now < e;
    }
}

