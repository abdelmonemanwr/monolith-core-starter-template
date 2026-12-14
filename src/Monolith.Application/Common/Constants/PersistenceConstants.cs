namespace Monolith.Application.Common.Constants;

public static class ConnectionStringNames
{
    public const string Default = "Default";
}

/// <summary>Ids of the template's own recurring jobs (also the keys used to update/remove them).</summary>
public static class BackgroundJobIds
{
    public const string PurgeRefreshTokens = "auth.purge-refresh-tokens";
    public const string PurgeIdempotencyRecords = "idempotency.purge-records";
}
