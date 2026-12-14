using Monolith.Domain.Constants;
using Monolith.Domain.Enums;
using Monolith.Domain.Payments;
using Monolith.Domain.Security;

namespace Monolith.UnitTests.Domain;

public class MoneyTests
{
    [Fact]
    public void Valid_amount_is_created_with_upper_case_currency()
    {
        var result = Money.Create(10.5m, "egp");

        Assert.True(result.IsSuccess);
        Assert.Equal("EGP", result.Value.Currency);
        Assert.Equal(10.5m, result.Value.Amount);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1.0001)] // more than 3 decimals would be silently rounded by a gateway
    public void Invalid_amounts_are_rejected(double amount) =>
        Assert.Equal(ErrorCodes.Payment.InvalidAmount, Money.Create((decimal)amount, "EGP").Error.Code);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("EG")]
    [InlineData("EGPP")]
    [InlineData("E1P")]
    public void Invalid_currencies_are_rejected(string? currency) =>
        Assert.Equal(ErrorCodes.Payment.InvalidCurrency, Money.Create(1, currency).Error.Code);
}

public class PaymentLifecycleTests
{
    [Theory]
    [InlineData(PaymentStatus.Pending, PaymentStatus.RequiresAction, true)]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Captured, true)]
    [InlineData(PaymentStatus.Authorized, PaymentStatus.Captured, true)]
    [InlineData(PaymentStatus.Captured, PaymentStatus.PartiallyRefunded, true)]
    [InlineData(PaymentStatus.PartiallyRefunded, PaymentStatus.PartiallyRefunded, true)]
    [InlineData(PaymentStatus.PartiallyRefunded, PaymentStatus.Refunded, true)]
    [InlineData(PaymentStatus.Captured, PaymentStatus.Cancelled, false)]  // captured money is refunded, not cancelled
    [InlineData(PaymentStatus.Failed, PaymentStatus.Captured, false)]     // a late webhook must not resurrect a failed payment
    [InlineData(PaymentStatus.Refunded, PaymentStatus.Captured, false)]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Refunded, false)]
    public void Transition_table(PaymentStatus from, PaymentStatus to, bool allowed) =>
        Assert.Equal(allowed, PaymentLifecycle.CanTransition(from, to));

    [Fact]
    public void EnsureTransition_reports_a_conflict_for_illegal_moves()
    {
        var result = PaymentLifecycle.EnsureTransition(PaymentStatus.Failed, PaymentStatus.Captured);

        Assert.Equal(ErrorCodes.Payment.InvalidStatusTransition, result.Error.Code);
        Assert.True(PaymentLifecycle.EnsureTransition(PaymentStatus.Pending, PaymentStatus.Authorized).IsSuccess);
    }

    [Theory]
    [InlineData(PaymentStatus.Failed, true)]
    [InlineData(PaymentStatus.Cancelled, true)]
    [InlineData(PaymentStatus.Refunded, true)]
    [InlineData(PaymentStatus.Captured, false)]
    public void Terminal_states(PaymentStatus status, bool terminal) =>
        Assert.Equal(terminal, PaymentLifecycle.IsTerminal(status));
}

public class UserTests
{
    [Fact]
    public void Create_normalizes_email_and_dedupes_roles()
    {
        var user = User.Create(Guid.NewGuid(), "  Admin@Example.com ", "hash", [Roles.Admin, Roles.Admin], [Permissions.Media.Upload]);

        Assert.Equal("Admin@Example.com", user.Email);
        Assert.Equal("ADMIN@EXAMPLE.COM", user.NormalizedEmail);
        Assert.Equal(new[] { Roles.Admin }, user.Roles);
        Assert.True(user.IsActive);
    }

    [Fact]
    public void Names_containing_the_storage_delimiter_are_rejected() =>
        Assert.Throws<ArgumentException>(() => User.Create(Guid.NewGuid(), "a@b.c", "h", ["Ad,min"], []));
}
