using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class PaymentMathTests
{
    private static PaymentEntry P(PaymentKind kind, decimal amount, PaymentStatus status = PaymentStatus.Recorded) =>
        new(kind, amount, status);

    [Fact]
    public void Amount_paid_is_deposits_plus_rental_payments_minus_refunds_ignoring_voided()
    {
        // The same numbers the database test used: 500 + 1000 - 200, with a voided 700 ignored.
        var payments = new[]
        {
            P(PaymentKind.Deposit, 500m),
            P(PaymentKind.RentalPayment, 1000m),
            P(PaymentKind.RentalPayment, 700m, PaymentStatus.Voided),
            P(PaymentKind.Refund, 200m),
        };

        var paid = PaymentMath.AmountPaid(payments);

        Assert.Equal(1300m, paid);
        Assert.Equal(6700m, PaymentMath.BalanceDue(8000m, paid));
        Assert.Equal(PaymentState.Partial, PaymentMath.StateOf(8000m, paid));
    }

    [Fact]
    public void No_payments_means_nothing_paid() =>
        Assert.Equal(0m, PaymentMath.AmountPaid(Array.Empty<PaymentEntry>()));

    [Fact]
    public void A_voided_refund_is_ignored()
    {
        var payments = new[]
        {
            P(PaymentKind.Deposit, 500m),
            P(PaymentKind.Refund, 500m, PaymentStatus.Voided),
        };
        Assert.Equal(500m, PaymentMath.AmountPaid(payments));
    }

    [Theory]
    [InlineData(3000, 0, PaymentState.Unpaid)]
    [InlineData(3000, -50, PaymentState.Unpaid)]      // a refund with nothing paid
    [InlineData(3000, 1, PaymentState.Partial)]
    [InlineData(3000, 2999, PaymentState.Partial)]
    [InlineData(3000, 3000, PaymentState.Paid)]
    [InlineData(3000, 3500, PaymentState.Paid)]       // overpaid, for example a deposit on top
    public void Payment_state(int total, int paid, PaymentState expected) =>
        Assert.Equal(expected, PaymentMath.StateOf(total, paid));

    [Fact]
    public void An_overpaid_balance_is_negative() =>
        Assert.Equal(-500m, PaymentMath.BalanceDue(3000m, 3500m));

    [Theory]
    [InlineData("paid", PaymentState.Paid)]
    [InlineData("PARTIAL", PaymentState.Partial)]
    [InlineData(" unpaid ", PaymentState.Unpaid)]
    [InlineData("something else", PaymentState.Unpaid)]
    [InlineData(null, PaymentState.Unpaid)]
    public void Parsing_the_views_payment_state(string? text, PaymentState expected) =>
        Assert.Equal(expected, PaymentMath.Parse(text));

    [Fact]
    public void The_seeded_completed_booking_is_fully_paid()
    {
        // Seed: 4 days x 4000 = 16000, paid as a 5000 deposit plus 11000.
        var total = RentalPricing.Total(RentalPricing.RentalDays(new DateOnly(2026, 9, 13), new DateOnly(2026, 9, 16)), 4000m);
        var paid = PaymentMath.AmountPaid(new[]
        {
            P(PaymentKind.Deposit, 5000m),
            P(PaymentKind.RentalPayment, 11000m),
        });

        Assert.Equal(16000m, total);
        Assert.Equal(PaymentState.Paid, PaymentMath.StateOf(total, paid));
        Assert.Equal(0m, PaymentMath.BalanceDue(total, paid));
    }
}
