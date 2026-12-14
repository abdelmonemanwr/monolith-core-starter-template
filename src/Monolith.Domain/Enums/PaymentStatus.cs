namespace Monolith.Domain.Enums;

/// <summary>
/// Lifecycle of a payment as the template models it, independent of any gateway's vocabulary (adapters map to this).
/// Allowed moves are defined in one place: <c>PaymentLifecycle</c>. Values start at 1 so an unset field is never valid.
/// </summary>
public enum PaymentStatus
{
    Pending = 1,
    /// <summary>Customer must complete something (3-D Secure, redirect, wallet approval).</summary>
    RequiresAction = 2,
    /// <summary>Funds reserved, not yet taken (card auth / capture later).</summary>
    Authorized = 3,
    Captured = 4,
    Failed = 5,
    Cancelled = 6,
    PartiallyRefunded = 7,
    Refunded = 8
}
