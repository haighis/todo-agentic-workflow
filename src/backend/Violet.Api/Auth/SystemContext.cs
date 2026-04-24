using Violet.Application.Abstractions;

namespace Violet.Api.Auth;

/// <summary>
/// Sprint 2 placeholder implementation of <see cref="ISystemContext"/>. The
/// real background-job principal is wired in plan-002 (Hangfire-runner seam);
/// we register this empty value so DI consumers can depend on the interface
/// today without waiting for the job runner to land.
/// </summary>
public sealed class SystemContext : ISystemContext
{
    public string SystemCallerName => "violet-system";
}
