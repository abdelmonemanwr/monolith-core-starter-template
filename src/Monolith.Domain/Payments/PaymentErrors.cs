using Monolith.Domain.Constants;
using Monolith.Domain.Enums;
using Monolith.Domain.Results;

namespace Monolith.Domain.Payments;

public static class PaymentErrors
{
    public static readonly Error InvalidAmount =
        Error.Validation(ErrorCodes.Payment.InvalidAmount, "The amount must be zero or positive and use at most 3 decimal places.");

    public static readonly Error InvalidCurrency =
        Error.Validation(ErrorCodes.Payment.InvalidCurrency, "The currency must be a 3-letter ISO 4217 code.");

    /// <summary>The gateway understood the request and said no (decline, limit, fraud rule). A business outcome, not an outage.</summary>
    public static readonly Error GatewayRejected =
        Error.Validation(ErrorCodes.Payment.GatewayRejected, "The payment was rejected by the payment provider.");

    /// <summary>Timeout/5xx from the provider: safe to retry with the same idempotency key.</summary>
    public static readonly Error GatewayUnavailable =
        Error.Failure(ErrorCodes.Payment.GatewayUnavailable, "The payment provider is currently unavailable.");

    // Statuses are enum names from our own code (never user input), so echoing them is safe.
    public static Error InvalidStatusTransition(PaymentStatus from, PaymentStatus to) =>
        Error.Conflict(ErrorCodes.Payment.InvalidStatusTransition, $"A payment cannot move from {from} to {to}.");
}
