using Monolith.Domain.Enums;
using Monolith.Domain.Payments;
using Monolith.Domain.Results;

namespace Monolith.Application.Abstractions.Payments;

/// <param name="Amount">Validated amount and currency; the adapter converts it to the provider's minor units.</param>
/// <param name="Reference">Our own order/payment id, echoed by the provider for reconciliation.</param>
/// <param name="IdempotencyKey">Forwarded to the provider so a retried call cannot charge twice. Use the same key for retries of the same attempt.</param>
/// <param name="CustomerId">Provider-side customer id when the payment belongs to a saved customer; null for guest payments.</param>
/// <param name="ReturnUrl">Where the provider sends the customer after a redirect flow; must come from configuration/an allow-list, never raw user input.</param>
/// <param name="Metadata">Opaque key/value pairs echoed back by the provider (reconciliation, support); never put secrets or personal data here.</param>
public sealed record CreatePaymentRequest(
    Money Amount,
    string Reference,
    string IdempotencyKey,
    string? CustomerId = null,
    string? ReturnUrl = null,
    IReadOnlyDictionary<string, string>? Metadata = null);

/// <param name="GatewayReference">Provider's id for the payment; persist it, every later call needs it.</param>
/// <param name="Status">Provider status already mapped to <see cref="PaymentStatus"/>.</param>
/// <param name="ActionUrl">Set when <see cref="Status"/> is <see cref="PaymentStatus.RequiresAction"/> (redirect/3-D Secure).</param>
public sealed record PaymentGatewayResult(string GatewayReference, PaymentStatus Status, string? ActionUrl = null);

/// <summary>
/// Port to a payment provider (Stripe, Paymob, Fawry...). Contract only: no implementation ships with the template,
/// because a fake gateway would be dead code. Adapters map provider statuses to <see cref="PaymentStatus"/>, convert
/// <see cref="Money"/> to minor units, return <c>PaymentErrors.GatewayRejected</c> for declines and
/// <c>PaymentErrors.GatewayUnavailable</c> for timeouts/5xx (failures are values, not exceptions).
/// Every mutating call carries an idempotency key. Webhook ingestion is intentionally left for the feature that needs it.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>Lower-case provider name, e.g. <c>stripe</c>.</summary>
    string Name { get; }

    Task<Result<PaymentGatewayResult>> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken);

    /// <param name="gatewayReference">Provider id returned by <see cref="CreateAsync"/>.</param>
    /// <param name="amount">Null captures the full authorized amount.</param>
    /// <param name="idempotencyKey">Forwarded to the provider so a retried capture cannot capture twice.</param>
    /// <param name="cancellationToken">Cancels the provider call.</param>
    Task<Result<PaymentGatewayResult>> CaptureAsync(
        string gatewayReference, Money? amount, string idempotencyKey, CancellationToken cancellationToken);

    Task<Result<PaymentGatewayResult>> CancelAsync(
        string gatewayReference, string idempotencyKey, CancellationToken cancellationToken);

    Task<Result<PaymentGatewayResult>> RefundAsync(
        string gatewayReference, Money amount, string idempotencyKey, CancellationToken cancellationToken);

    /// <summary>Source of truth when a webhook is missing or late.</summary>
    Task<Result<PaymentGatewayResult>> GetStatusAsync(string gatewayReference, CancellationToken cancellationToken);
}
