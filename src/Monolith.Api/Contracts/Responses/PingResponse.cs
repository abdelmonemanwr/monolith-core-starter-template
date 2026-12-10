namespace Monolith.Api.Contracts.Responses;

public enum ServiceStatus
{
    Healthy = 1
}

/// <summary>Payload of the sample endpoint; proves envelope + UTC time wiring end to end.</summary>
public sealed record PingResponse(ServiceStatus Status, DateTime ServerTimeUtc);
