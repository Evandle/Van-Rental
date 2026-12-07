using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class PaymentRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static PaymentDraft Draft(
        PaymentKind kind = PaymentKind.RentalPayment, decimal? amount = 1000m, DateOnly? paidAt = null,
        string? reference = null, string? notes = null) =>
        new(kind, PaymentMethod.Cash, amount, paidAt ?? Today, reference, notes);

    private static string[] Fields(PaymentDraft draft, decimal paidSoFar = 0m) =>
        PaymentRules.Validate(draft, paidSoFar, Today).Select(e => e.Field).ToArray();

    [Fact]
    public void A_good_payment_has_no_errors() =>
        Assert.Empty(PaymentRules.Validate(Draft(), 0m, Today));

    [Fact]
    public void A_missing_amount_is_refused()
    {
        var error = Assert.Single(PaymentRules.Validate(Draft(amount: null), 0m, Today));
        Assert.Equal("amount", error.Field);
        Assert.Equal("Please enter the amount.", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void The_amount_must_be_more_than_zero(double amount)
    {
        var error = Assert.Single(PaymentRules.Validate(Draft(amount: (decimal)amount), 0m, Today));
        Assert.Equal("The amount must be more than 0.", error.Message);
    }

    [Fact]
    public void The_amount_can_have_two_decimals_but_not_three()
    {
        Assert.Empty(PaymentRules.Validate(Draft(amount: 1234.56m), 0m, Today));
        Assert.Equal(new[] { "amount" }, Fields(Draft(amount: 1234.567m)));
    }

    [Fact]
    public void The_amount_has_the_same_ceiling_as_the_database_column()
    {
        Assert.Empty(PaymentRules.Validate(Draft(amount: 99_999_999.99m), 0m, Today));
        Assert.Equal(new[] { "amount" }, Fields(Draft(amount: 100_000_000m)));
    }

    [Fact]
    public void A_refund_cannot_be_more_than_what_has_been_paid()
    {
        var error = Assert.Single(PaymentRules.Validate(Draft(PaymentKind.Refund, 600m), 500m, Today));
        Assert.Equal("amount", error.Field);
        Assert.Equal("A refund cannot be more than the amount paid so far.", error.Message);
    }

    [Fact]
    public void A_refund_of_exactly_what_was_paid_is_allowed() =>
        Assert.Empty(PaymentRules.Validate(Draft(PaymentKind.Refund, 500m), 500m, Today));

    [Fact]
    public void A_refund_when_nothing_has_been_paid_is_refused() =>
        Assert.Equal(new[] { "amount" }, Fields(Draft(PaymentKind.Refund, 1m), paidSoFar: 0m));

    [Fact]
    public void Other_kinds_may_exceed_the_total_paid_so_far() =>
        Assert.Empty(PaymentRules.Validate(Draft(PaymentKind.Deposit, 9999m), 0m, Today));

    [Fact]
    public void The_date_is_required_and_cannot_be_in_the_future()
    {
        Assert.Equal(new[] { "date" }, Fields(Draft(paidAt: null) with { PaidAt = null }));
        Assert.Equal(new[] { "date" }, Fields(Draft(paidAt: Today.AddDays(1))));
        Assert.Empty(PaymentRules.Validate(Draft(paidAt: Today), 0m, Today));
        Assert.Empty(PaymentRules.Validate(Draft(paidAt: Today.AddDays(-90)), 0m, Today));
    }

    [Fact]
    public void The_reference_and_notes_have_length_limits()
    {
        Assert.Empty(PaymentRules.Validate(Draft(reference: new string('r', 100), notes: new string('n', 1000)), 0m, Today));
        Assert.Equal(new[] { "reference", "notes" },
            Fields(Draft(reference: new string('r', 101), notes: new string('n', 1001))));
    }

    [Fact]
    public void Every_problem_is_reported_at_once() =>
        Assert.Equal(new[] { "amount", "date", "reference" },
            Fields(Draft(amount: 0m, paidAt: Today.AddDays(2), reference: new string('r', 101))));

    // ---- balance preview ----

    [Fact]
    public void A_payment_lowers_the_balance() =>
        Assert.Equal(2000m, PaymentRules.BalanceAfter(5000m, 1000m, PaymentKind.RentalPayment, 2000m));

    [Fact]
    public void A_refund_raises_the_balance_again() =>
        Assert.Equal(3500m, PaymentRules.BalanceAfter(5000m, 2000m, PaymentKind.Refund, 500m));

    [Fact]
    public void An_overpayment_gives_a_negative_balance() =>
        Assert.Equal(-1000m, PaymentRules.BalanceAfter(5000m, 5000m, PaymentKind.Deposit, 1000m));

    // ---- voiding ----

    [Fact]
    public void A_void_note_with_no_history_and_no_reason_says_when()
    {
        Assert.Equal("Voided on 2026-12-04", PaymentRules.VoidNote(null, null, Today));
        Assert.Equal("Voided on 2026-12-04", PaymentRules.VoidNote("  ", "  ", Today));
    }

    [Fact]
    public void A_void_note_keeps_the_old_note_and_adds_the_reason() =>
        Assert.Equal("Deposit received | Voided on 2026-12-04: Entered twice",
            PaymentRules.VoidNote(" Deposit received ", " Entered twice ", Today));

    [Fact]
    public void A_void_note_is_cut_from_the_front_so_the_void_itself_survives()
    {
        var note = PaymentRules.VoidNote(new string('x', 1200), "Duplicate", Today);

        Assert.Equal(1000, note.Length);
        Assert.EndsWith("Voided on 2026-12-04: Duplicate", note);
    }
}

public class PaymentTextTests
{
    [Fact]
    public void Every_kind_method_and_status_has_its_own_label()
    {
        var kinds = Enum.GetValues<PaymentKind>().Select(PaymentText.Of).ToList();
        var methods = Enum.GetValues<PaymentMethod>().Select(PaymentText.Of).ToList();
        var statuses = Enum.GetValues<PaymentStatus>().Select(PaymentText.Of).ToList();

        Assert.Equal(kinds.Count, kinds.Distinct().Count());
        Assert.Equal(methods.Count, methods.Distinct().Count());
        Assert.Equal(statuses.Count, statuses.Distinct().Count());
        Assert.DoesNotContain(kinds.Concat(methods), label => label.Contains('_'));
    }

    [Fact]
    public void Words_for_the_underscore_labels()
    {
        Assert.Equal("Rental payment", PaymentText.Of(PaymentKind.RentalPayment));
        Assert.Equal("Bank transfer", PaymentText.Of(PaymentMethod.BankTransfer));
        Assert.Equal("E-wallet", PaymentText.Of(PaymentMethod.EWallet));
    }

    [Theory]
    [InlineData(PaymentState.Unpaid, "Unpaid")]
    [InlineData(PaymentState.Partial, "Partly paid")]
    [InlineData(PaymentState.Paid, "Paid")]
    public void Payment_state_words(PaymentState state, string expected) =>
        Assert.Equal(expected, PaymentText.Of(state));

    [Fact]
    public void A_refund_is_shown_as_money_going_out()
    {
        Assert.Equal(-200m, PaymentText.Signed(new Payment { Kind = PaymentKind.Refund, Amount = 200m }));
        Assert.Equal(200m, PaymentText.Signed(new Payment { Kind = PaymentKind.Deposit, Amount = 200m }));
        Assert.Equal(200m, PaymentText.Signed(new Payment { Kind = PaymentKind.RentalPayment, Amount = 200m }));
    }
}

public class AdminPaymentListTests
{
    private static DateOnly D(int day) => new(2026, 12, day);

    private static AdminPayment P(PaymentKind kind, decimal amount, PaymentStatus status, int paidDay, string? reference = null,
        string customer = "Maria Santos", string van = "Toyota Alphard", PaymentMethod method = PaymentMethod.Cash) =>
        new(new Payment
            {
                Id = Guid.NewGuid(), ReservationId = Guid.NewGuid(), Kind = kind, Amount = amount, Status = status,
                Method = method, PaidAt = D(paidDay), ReferenceNo = reference,
                CreatedAt = new DateTimeOffset(2026, 12, paidDay, 9, 0, 0, TimeSpan.Zero),
            },
            new AdminBooking(new Reservation { Id = Guid.NewGuid() }, new Profile { FullName = customer, Email = "c@example.com" }, new Vehicle { Name = van }));

    private static readonly AdminPayment[] Data =
    [
        P(PaymentKind.Deposit, 500m, PaymentStatus.Recorded, 1, "GCASH-1", "Maria Santos", "Toyota Alphard", PaymentMethod.EWallet),
        P(PaymentKind.RentalPayment, 3000m, PaymentStatus.Recorded, 3, null, "Juan Dela Cruz", "Suzuki APV", PaymentMethod.BankTransfer),
        P(PaymentKind.RentalPayment, 999m, PaymentStatus.Voided, 2, "BDO-9", "Juan Dela Cruz", "Suzuki APV", PaymentMethod.BankTransfer),
        P(PaymentKind.Refund, 200m, PaymentStatus.Recorded, 4, null, "Maria Santos", "Toyota Alphard", PaymentMethod.Cash),
    ];

    private static decimal[] Amounts(IEnumerable<AdminPayment> items) => items.Select(p => p.Payment.Amount).ToArray();

    [Theory]
    [InlineData(null, PaymentFilter.Recorded)]
    [InlineData("recorded", PaymentFilter.Recorded)]
    [InlineData("VOIDED", PaymentFilter.Voided)]
    [InlineData(" all ", PaymentFilter.All)]
    [InlineData("nonsense", PaymentFilter.Recorded)]
    public void The_status_in_the_address_is_understood(string? text, PaymentFilter expected) =>
        Assert.Equal(expected, AdminPaymentList.ParseFilter(text));

    [Fact]
    public void Every_filter_round_trips_through_the_address()
    {
        foreach (var filter in Enum.GetValues<PaymentFilter>())
        {
            Assert.Equal(filter, AdminPaymentList.ParseFilter(AdminPaymentList.ToQuery(filter)));
        }
    }

    [Fact]
    public void Recorded_payments_are_listed_newest_payment_date_first() =>
        Assert.Equal(new[] { 200m, 3000m, 500m }, Amounts(AdminPaymentList.Apply(Data, PaymentFilter.Recorded, null)));

    [Fact]
    public void Voided_payments_have_their_own_tab() =>
        Assert.Equal(new[] { 999m }, Amounts(AdminPaymentList.Apply(Data, PaymentFilter.Voided, null)));

    [Fact]
    public void All_shows_everything() =>
        Assert.Equal(4, AdminPaymentList.Apply(Data, PaymentFilter.All, null).Count);

    [Theory]
    [InlineData(PaymentFilter.Recorded, 3)]
    [InlineData(PaymentFilter.Voided, 1)]
    [InlineData(PaymentFilter.All, 4)]
    public void The_tab_counts(PaymentFilter filter, int expected) =>
        Assert.Equal(expected, AdminPaymentList.Count(Data, filter));

    [Fact]
    public void Search_finds_a_payment_by_customer() =>
        Assert.Equal(new[] { 200m, 500m }, Amounts(AdminPaymentList.Apply(Data, PaymentFilter.Recorded, "maria")));

    [Fact]
    public void Search_finds_a_payment_by_its_reference() =>
        Assert.Equal(new[] { 500m }, Amounts(AdminPaymentList.Apply(Data, PaymentFilter.All, "gcash")));

    [Fact]
    public void Search_finds_a_payment_by_method_or_kind_words()
    {
        Assert.Equal(new[] { 3000m }, Amounts(AdminPaymentList.Apply(Data, PaymentFilter.Recorded, "bank transfer")));
        Assert.Equal(new[] { 200m }, Amounts(AdminPaymentList.Apply(Data, PaymentFilter.Recorded, "refund")));
    }

    [Fact]
    public void The_net_total_adds_payments_takes_off_refunds_and_ignores_voided() =>
        Assert.Equal(500m + 3000m - 200m, AdminPaymentList.NetRecorded(Data));

    [Fact]
    public void The_net_total_of_nothing_is_zero() =>
        Assert.Equal(0m, AdminPaymentList.NetRecorded([]));

    [Fact]
    public void A_payment_whose_booking_cannot_be_read_still_appears()
    {
        var orphan = new AdminPayment(new Payment { Kind = PaymentKind.Deposit, Amount = 10m, Status = PaymentStatus.Recorded }, null);
        Assert.Single(AdminPaymentList.Apply([orphan], PaymentFilter.Recorded, null));
    }
}

public class ReservationPaymentsDataTests
{
    private static ReservationPaymentsData Data(decimal total, params Payment[] payments) =>
        new(new AdminBooking(new Reservation { TotalAmount = total }, null, null), payments);

    private static Payment P(PaymentKind kind, decimal amount, PaymentStatus status = PaymentStatus.Recorded) =>
        new() { Kind = kind, Amount = amount, Status = status };

    [Fact]
    public void No_payments_means_unpaid_and_the_whole_total_is_due()
    {
        var data = Data(6000m);
        Assert.Equal(0m, data.AmountPaid);
        Assert.Equal(6000m, data.BalanceDue);
        Assert.Equal(PaymentState.Unpaid, data.State);
    }

    [Fact]
    public void Deposits_and_payments_count_refunds_come_off_and_voided_rows_are_ignored()
    {
        var data = Data(8000m,
            P(PaymentKind.Deposit, 500m),
            P(PaymentKind.RentalPayment, 1000m),
            P(PaymentKind.RentalPayment, 700m, PaymentStatus.Voided),
            P(PaymentKind.Refund, 200m));

        Assert.Equal(1300m, data.AmountPaid);
        Assert.Equal(6700m, data.BalanceDue);
        Assert.Equal(PaymentState.Partial, data.State);
    }

    [Fact]
    public void Paying_the_total_makes_it_paid_with_nothing_due()
    {
        var data = Data(3000m, P(PaymentKind.RentalPayment, 3000m));
        Assert.Equal(0m, data.BalanceDue);
        Assert.Equal(PaymentState.Paid, data.State);
    }

    [Fact]
    public void A_deposit_on_top_of_the_total_is_overpaid_and_the_balance_is_negative()
    {
        var data = Data(3000m, P(PaymentKind.RentalPayment, 3000m), P(PaymentKind.Deposit, 1000m));
        Assert.Equal(-1000m, data.BalanceDue);
        Assert.Equal(PaymentState.Paid, data.State);
    }
}
