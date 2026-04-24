namespace Violet.Application.Notifications;

/// <summary>
/// Tiny HTTP wrapper for invoking endpoints on the agent sidecar from the
/// Hangfire recurring jobs. Plan-002 T23.
/// </summary>
/// <remarks>
/// The contract intentionally stays generic — the recurring jobs hit several
/// per-user endpoints (<c>/internal/score-nudges</c>, <c>/internal/weekly-review</c>)
/// and each call needs both the bearer token and the <c>X-Acting-User-Id</c>
/// header. Callers pass the path + the impersonated user id; the
/// implementation supplies the rest.
/// </remarks>
public interface IAgentSidecarClient
{
    Task PostAsync(string path, Guid actingUserId, object? payload, CancellationToken ct);
}
