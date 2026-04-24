namespace Violet.Application;

/// <summary>
/// Marker interface identifying the Violet.Application assembly for assembly
/// scanning (MediatR handler registration, FluentValidation validator
/// registration, etc.). Never implemented by any type.
/// </summary>
public interface IApplicationMarker
{
}
