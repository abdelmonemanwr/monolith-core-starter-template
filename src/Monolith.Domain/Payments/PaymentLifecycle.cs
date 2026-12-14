using Monolith.Domain.Enums;
using Monolith.Domain.Results;
using static Monolith.Domain.Enums.PaymentStatus;

namespace Monolith.Domain.Payments;

/// <summary>
/// The only definition of which payment status moves are legal. Webhooks arrive late and out of order, so every
/// status update (from a gateway call or a webhook) goes through <see cref="EnsureTransition"/>; an illegal move is
/// reported instead of silently overwriting a terminal state.
/// </summary>
public static class PaymentLifecycle
{
    public static bool IsTerminal(PaymentStatus status) => status is Failed or Cancelled or Refunded;

    public static bool CanTransition(PaymentStatus from, PaymentStatus to) => from switch
    {
        Pending => to is RequiresAction or Authorized or Captured or Failed or Cancelled,
        RequiresAction => to is Authorized or Captured or Failed or Cancelled,
        Authorized => to is Captured or Cancelled or Failed,
        Captured => to is PartiallyRefunded or Refunded,
        PartiallyRefunded => to is PartiallyRefunded or Refunded, // several partial refunds are normal
        _ => false
    };

    public static Result EnsureTransition(PaymentStatus from, PaymentStatus to) =>
        CanTransition(from, to)
            ? Result.Success()
            : Result.Failure(PaymentErrors.InvalidStatusTransition(from, to));
}
