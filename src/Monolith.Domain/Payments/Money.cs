using Monolith.Domain.Results;

namespace Monolith.Domain.Payments;

/// <summary>
/// Amount + ISO 4217 currency. Immutable, and only constructible through <see cref="Create"/>, so an invalid amount or
/// currency cannot exist as a value. Stored as decimal (never float); converting to a gateway's minor units
/// (cents, fils) is the adapter's job because the exponent differs per currency (JPY 0, EGP 2, KWD 3).
/// </summary>
public sealed record Money
{
    /// <summary>Highest scale of any ISO 4217 currency in circulation (KWD, BHD, OMR, JOD, TND, IQD use 3).</summary>
    public const int MaxDecimals = 3;

    private const int CurrencyLength = 3;

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    /// <summary>Upper-case ISO 4217 code (validated by shape, not by membership in the current list).</summary>
    public string Currency { get; }

    public static Result<Money> Create(decimal amount, string? currency)
    {
        if (currency is not { Length: CurrencyLength } || !currency.All(char.IsAsciiLetter))
            return Result.Failure<Money>(PaymentErrors.InvalidCurrency);

        // Rejecting (instead of silently rounding) keeps the caller's total and the charged total identical.
        if (amount < 0 || decimal.Round(amount, MaxDecimals) != amount)
            return Result.Failure<Money>(PaymentErrors.InvalidAmount);

        return Result.Success(new Money(amount, currency.ToUpperInvariant()));
    }
}
