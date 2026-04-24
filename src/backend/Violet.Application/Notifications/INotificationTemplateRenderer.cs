namespace Violet.Application.Notifications;

/// <summary>
/// Renders an internal template id + data dictionary into the per-channel
/// payload slots (subject, body, plaintext body). Plan-002 T15.
/// </summary>
/// <remarks>
/// SendGrid resolves the template id server-side, so the email path can carry
/// only the template id + data and ignore the rendered strings — but the same
/// renderer also produces the SMS / Slack body inline. The Sprint 4 catalogue
/// is hard-coded here; richer template storage (Razor / MJML files on disk)
/// is reserved for plan-002 Phase 4 polish.
/// </remarks>
public interface INotificationTemplateRenderer
{
    RenderedTemplate Render(string templateId, IReadOnlyDictionary<string, string> data);

    /// <summary>True when the renderer recognises <paramref name="templateId"/>.</summary>
    bool Knows(string templateId);
}

/// <summary>Wire shape for a rendered template.</summary>
public sealed record RenderedTemplate(string Subject, string Body, string PlaintextBody);

/// <summary>
/// Hard-coded built-in template catalogue for Sprint 4. Implements the
/// minimum set of templates the dispatcher needs:
/// <list type="bullet">
///   <item><c>reminder_task_due</c></item>
///   <item><c>reminder_task_overdue</c></item>
///   <item><c>weekly_review_ready</c></item>
///   <item><c>nudge_task_deferred</c></item>
///   <item><c>test_delivery</c></item>
/// </list>
/// </summary>
public sealed class BuiltInNotificationTemplateRenderer : INotificationTemplateRenderer
{
    private static readonly IReadOnlyDictionary<string, (string Subject, string Body, string Plain)> _templates =
        new Dictionary<string, (string, string, string)>(StringComparer.Ordinal)
        {
            ["reminder_task_due"] = (
                "Reminder: {{taskTitle}}",
                "Heads up — \"{{taskTitle}}\" is due {{dueAt}}.",
                "Reminder: \"{{taskTitle}}\" is due {{dueAt}}."),
            ["reminder_task_overdue"] = (
                "Overdue: {{taskTitle}}",
                "\"{{taskTitle}}\" is now overdue (was due {{dueAt}}).",
                "Overdue: \"{{taskTitle}}\" was due {{dueAt}}."),
            ["weekly_review_ready"] = (
                "Your weekly review is ready",
                "Open Violet to see what shipped, what slipped, and what to plan for next week.",
                "Your weekly review is ready. Open Violet to view it."),
            ["nudge_task_deferred"] = (
                "Still on it? {{taskTitle}}",
                "You've moved \"{{taskTitle}}\" {{deferralCount}} times. Want to break it down or drop it?",
                "Still on \"{{taskTitle}}\"? Deferred {{deferralCount}} times."),
            ["test_delivery"] = (
                "Violet test notification",
                "This is a test notification from Violet. If you can read this, the channel is wired up.",
                "Violet test notification — channel is wired up."),
            ["verification_code"] = (
                "Violet verification code",
                "Your Violet verification code is {{code}}. It expires in 10 minutes.",
                "Violet code: {{code}} (expires in 10 min)."),
        };

    public bool Knows(string templateId) => _templates.ContainsKey(templateId);

    public RenderedTemplate Render(string templateId, IReadOnlyDictionary<string, string> data)
    {
        if (!_templates.TryGetValue(templateId, out var raw))
        {
            // Unknown template — render the id itself as the body so a typo is
            // visible at the receiver instead of silently dropping the send.
            return new RenderedTemplate(
                Subject: $"Violet ({templateId})",
                Body: $"[unknown template: {templateId}]",
                PlaintextBody: $"[unknown template: {templateId}]");
        }
        return new RenderedTemplate(
            Subject: Substitute(raw.Subject, data),
            Body: Substitute(raw.Body, data),
            PlaintextBody: Substitute(raw.Plain, data));
    }

    private static string Substitute(string template, IReadOnlyDictionary<string, string> data)
    {
        if (data.Count == 0)
        {
            return template;
        }
        var output = template;
        foreach (var (key, value) in data)
        {
            output = output.Replace("{{" + key + "}}", value, StringComparison.Ordinal);
        }
        return output;
    }
}
