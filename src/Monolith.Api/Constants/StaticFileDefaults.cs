namespace Monolith.Api.Constants;

/// <summary>Response header values for user-uploaded files served as static content.</summary>
public static class StaticFileDefaults
{
    /// <summary>Stops browsers from "sniffing" a file into a more dangerous type (e.g. a renamed script).</summary>
    public const string NoSniff = "nosniff";

    /// <summary>Even if something scriptable slipped through, a navigated-to upload runs nothing and loads nothing.</summary>
    public const string LockedDownCsp = "default-src 'none'; sandbox";
}
