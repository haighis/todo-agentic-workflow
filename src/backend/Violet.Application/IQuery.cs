using MediatR;

namespace Violet.Application;

/// <summary>
/// Marker for a CQRS Query per ADR-003 glossary: a request to read state
/// without side effects (<c>GetTodos</c>, <c>GetTodayPlan</c>).
/// </summary>
public interface IQuery<out TResponse> : IRequest<TResponse>
{
}
