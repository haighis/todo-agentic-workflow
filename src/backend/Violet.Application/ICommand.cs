using MediatR;

namespace Violet.Application;

/// <summary>
/// Marker for a CQRS Command per ADR-003 glossary: a request to change state,
/// named in the imperative (<c>CreateTodo</c>, <c>CompleteTodo</c>). Returns
/// no data beyond acknowledgement.
/// </summary>
public interface ICommand : IRequest<Unit>
{
}

/// <summary>
/// Marker for a CQRS Command that returns a result (typically an identifier
/// of the newly-created aggregate).
/// </summary>
public interface ICommand<out TResponse> : IRequest<TResponse>
{
}
