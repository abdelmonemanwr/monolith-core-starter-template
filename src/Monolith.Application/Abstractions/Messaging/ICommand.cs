namespace Monolith.Application.Abstractions.Messaging;

/// <summary>Marker for a state-changing request that returns no payload.</summary>
public interface ICommand;

/// <summary>Marker for a state-changing request that returns <typeparamref name="TResponse"/> (typically a new id).</summary>
public interface ICommand<TResponse>;
