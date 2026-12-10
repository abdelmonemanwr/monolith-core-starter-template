namespace Monolith.Application.Abstractions.Messaging;

/// <summary>Marker for a read-only request. Queries must never change state (they may be cached or retried freely).</summary>
public interface IQuery<TResponse>;
