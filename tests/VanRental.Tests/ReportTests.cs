using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class ReportRangesTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void This_month_runs_from_the_first_to_the_last_day() =>
        Assert.Equal(new DateRange(D(2026, 12, 1), D(2026, 12, 31)), ReportRanges.ThisMonth(D(2026, 12, 4)));

    [Fact]
    public void This_month_handles_february_in_a_leap_year() =>
        Assert.Equal(new DateRange(D(2028, 2, 1), D(2028, 2, 29)), ReportRanges.ThisMonth(D(2028, 2, 10)));

    [Fact]
    public void Last_month_crosses_the_year_boundary_in_january() =>
        Assert.Equal(new DateRange(D(2025, 12, 1), D(2025, 12, 31)), ReportRanges.LastMonth(D(2026, 1, 15)));

    [Fact]
    public void Last_month_in_december_is_november() =>
        Assert.Equal(new DateRange(D(2026, 11, 1), D(2026, 11, 30)), ReportRanges.LastMonth(D(2026, 12, 4)));

    [Fact]
    public void Last_thirty_days_includes_today_and_is_thirty_days_long()
    {
        var range = ReportRanges.Last30Days(D(2026, 12, 4));
        Assert.Equal(D(2026, 11, 5), range.Start);
        Assert.Equal(D(2026, 12, 4), range.End);
        Assert.Equal(30, range.Days);
    }

    [Fact]
    public void No_dates_in_the_address_means_this_month()
    {
        var (period, error) = ReportRanges.Resolve(null, null, D(2026, 12, 4));
        Assert.Null(error);
        Assert.Equal(ReportRanges.ThisMonth(D(2026, 12, 4)), period);
    }

    [Fact]
    public void Two_good_dates_are_used()
    {
        var (period, error) = ReportRanges.Resolve("2026-10-01", "2026-10-15", D(2026, 12, 4));
        Assert.Null(error);
        Assert.Equal(new DateRange(D(2026, 10, 1), D(2026, 10, 15)), period);
    }

    [Theory]
    [InlineData("2026-10-01", null)]
    [InlineData(null, "2026-10-15")]
    [InlineData("not a date", "2026-10-15")]
    [InlineData("2026-10-01", "15/10/2026")]
    public void A_missing_or_unreadable_date_falls_back_to_this_month_with_a_message(string? from, string? to)
    {
        var (period, error) = ReportRanges.Resolve(from, to, D(2026, 12, 4));
        Assert.Equal("Please choose both a start date and an end date.", error);
        Assert.Equal(ReportRanges.ThisMonth(D(2026, 12, 4)), period);
    }

    [Fact]
    public void An_end_before_the_start_is_refused()
    {
        var (_, error) = ReportRanges.Resolve("2026-10-15", "2026-10-01", D(2026, 12, 4));
        Assert.Equal("The end date must be on or after the start date.", error);
    }

    [Fact]
    public void Three_hundred_sixty_six_days_is_the_longest_period()
    {
        Assert.Null(ReportRanges.Resolve("2026-01-01", "2027-01-01", D(2026, 12, 4)).Error);    // 366 days
        Assert.NotNull(ReportRanges.Resolve("2026-01-01", "2027-01-02", D(2026, 12, 4)).Error); // 367 days
    }

    [Theory]
    [InlineData(62.5, "62.5%")]
    [InlineData(0, "0.0%")]
    [InlineData(100, "100.0%")]
    public void Percentages_show_one_decimal(double value, string expected) =>
        Assert.Equal(expected, ReportText.Percent((decimal)value));
}

public class ReportCalculatorTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static readonly DateOnly Today = D(12, 11);
    private static readonly DateRange Period = new(D(12, 1), D(12, 10));   // 10 days

    private static readonly Vehicle VanA = new() { Id = Guid.NewGuid(), Name = "Van A", PlateNumber = "AAA 111", Status = VehicleStatus.Available };
    private static readonly Vehicle VanB = new() { Id = Guid.NewGuid(), Name = "Van B", PlateNumber = "BBB 222", Status = VehicleStatus.Available };
    private static readonly Vehicle VanC = new() { Id = Guid.NewGuid(), Name = "Van C", PlateNumber = "CCC 333", Status = VehicleStatus.Archived };
    private static readonly Vehicle VanD = new() { Id = Guid.NewGuid(), Name = "Van D", PlateNumber = "DDD 444", Status = VehicleStatus.Archived };

    private static AdminBooking Book(Vehicle van, ReservationStatus status, DateOnly start, DateOnly end, int createdDay = 1) =>
        new(new Reservation
        {
            Id = Guid.NewGuid(),
            VehicleId = van.Id,
            Status = status,
            StartDate = start,
            EndDate = end,
            TotalAmount = (end.DayNumber - start.DayNumber + 1) * 1000m,
            CreatedAt = new DateTimeOffset(2026, 11, createdDay, 9, 0, 0, TimeSpan.Zero),
        }, new Profile { FullName = "Customer" }, van);

    private static Payment Pay(AdminBooking booking, PaymentKind kind, decimal amount, PaymentMethod method, DateOnly paidOn,
        PaymentStatus status = PaymentStatus.Recorded) =>
        new() { Id = Guid.NewGuid(), ReservationId = booking.Reservation.Id, Kind = kind, Amount = amount, Method = method, PaidAt = paidOn, Status = status };

    // The scenario used by several tests:
    //  A1 confirmed  28 Nov to 3 Dec  (6 days, 3 inside the period)
    //  A2 completed  8 Dec to 15 Dec  (8 days, 3 inside)
    //  B  pending 1 to 10 Dec and cancelled 2 to 3 Dec (never count)
    //  D  confirmed 10 to 12 Dec      (3 days, 1 inside), on an archived van
    private static readonly AdminBooking A1 = Book(VanA, ReservationStatus.Confirmed, D(11, 28), D(12, 3));
    private static readonly AdminBooking A2 = Book(VanA, ReservationStatus.Completed, D(12, 8), D(12, 15));
    private static readonly AdminBooking BPending = Book(VanB, ReservationStatus.Pending, D(12, 1), D(12, 10));
    private static readonly AdminBooking BCancelled = Book(VanB, ReservationStatus.Cancelled, D(12, 2), D(12, 3));
    private static readonly AdminBooking Dd = Book(VanD, ReservationStatus.Confirmed, D(12, 10), D(12, 12));

    private static readonly AdminBooking[] Bookings = [A1, A2, BPending, BCancelled, Dd];
    private static readonly Vehicle[] Fleet = [VanA, VanB, VanC, VanD];

    private static readonly Payment[] Payments =
    [
        Pay(A1, PaymentKind.Deposit, 2000m, PaymentMethod.Cash, D(11, 27)),                  // before the period
        Pay(A1, PaymentKind.RentalPayment, 3000m, PaymentMethod.BankTransfer, D(12, 2)),
        Pay(A2, PaymentKind.RentalPayment, 8000m, PaymentMethod.Cash, D(12, 9)),
        Pay(A2, PaymentKind.Refund, 500m, PaymentMethod.Cash, D(12, 9)),
        Pay(A2, PaymentKind.RentalPayment, 999m, PaymentMethod.Cash, D(12, 5), PaymentStatus.Voided),
    ];

    private static ReportData Report() => ReportCalculator.Build(Period, Today, Fleet, Bookings, Payments);

    // ---- utilization ----

    [Fact]
    public void Only_days_inside_the_period_are_counted_for_each_van()
    {
        var a = Report().Utilization.Single(r => r.Van.Id == VanA.Id);

        Assert.Equal(6, a.DaysBooked);          // 1 to 3 Dec and 8 to 10 Dec
        Assert.Equal(2, a.Bookings);
        Assert.Equal(10, a.DaysInPeriod);
        Assert.Equal(60.0m, a.Percent);
    }

    [Fact]
    public void Pending_and_cancelled_bookings_never_count_as_booked_days()
    {
        var b = Report().Utilization.Single(r => r.Van.Id == VanB.Id);

        Assert.Equal(0, b.DaysBooked);
        Assert.Equal(0, b.Bookings);
        Assert.Equal(0m, b.Percent);
    }

    [Fact]
    public void An_archived_van_appears_only_if_it_was_rented_in_the_period()
    {
        var names = Report().Utilization.Select(r => r.Van.Name).ToArray();

        Assert.Contains("Van D", names);
        Assert.DoesNotContain("Van C", names);
    }

    [Fact]
    public void Vans_are_listed_most_used_first()
    {
        Assert.Equal(new[] { "Van A", "Van D", "Van B" }, Report().Utilization.Select(r => r.Van.Name).ToArray());
        Assert.Equal(10.0m, Report().Utilization.Single(r => r.Van.Id == VanD.Id).Percent);
    }

    [Fact]
    public void Fleet_utilization_is_total_booked_days_over_van_days_available()
    {
        var report = Report();

        Assert.Equal(7, report.TotalDaysBooked);                 // 6 + 0 + 1
        Assert.Equal(23.3m, report.OverallUtilizationPercent);   // 7 of 3 vans x 10 days = 30
    }

    [Fact]
    public void A_one_day_period_can_be_fully_booked()
    {
        var oneDay = new DateRange(D(12, 2), D(12, 2));
        var report = ReportCalculator.Build(oneDay, Today, [VanA], [A1], []);

        Assert.Equal(100.0m, report.Utilization.Single().Percent);
    }

    [Fact]
    public void Percent_is_rounded_to_one_decimal_and_safe_with_nothing_to_divide() =>
        Assert.Equal(new[] { 33.3m, 66.7m, 0m }, new[]
        {
            ReportCalculator.Percent(1, 3), ReportCalculator.Percent(2, 3), ReportCalculator.Percent(5, 0),
        });

    // ---- rentals in the period ----

    [Fact]
    public void Rentals_in_the_period_are_confirmed_and_completed_bookings_in_date_order_with_their_days_inside()
    {
        var rentals = Report().Rentals;

        Assert.Equal(new[] { A1.Reservation.Id, A2.Reservation.Id, Dd.Reservation.Id }, rentals.Select(r => r.Booking.Reservation.Id).ToArray());
        Assert.Equal(new[] { 3, 3, 1 }, rentals.Select(r => r.DaysInPeriod).ToArray());
    }

    [Fact]
    public void A_booking_outside_the_period_is_not_listed()
    {
        var elsewhere = Book(VanA, ReservationStatus.Confirmed, D(11, 1), D(11, 5));
        var report = ReportCalculator.Build(Period, Today, Fleet, [elsewhere], []);

        Assert.Empty(report.Rentals);
        Assert.Equal(0, report.TotalDaysBooked);
    }

    // ---- revenue ----

    [Fact]
    public void Revenue_counts_only_recorded_payments_dated_inside_the_period_by_method()
    {
        var revenue = Report().Revenue;

        var cash = revenue.Single(r => r.Method == PaymentMethod.Cash);
        Assert.Equal(8000m, cash.Collected);    // the 2000 deposit was paid before the period, the 999 is voided
        Assert.Equal(500m, cash.Refunded);
        Assert.Equal(7500m, cash.Net);

        var bank = revenue.Single(r => r.Method == PaymentMethod.BankTransfer);
        Assert.Equal(3000m, bank.Net);
    }

    [Fact]
    public void Revenue_is_listed_biggest_first_and_totalled()
    {
        var report = Report();

        Assert.Equal(new[] { PaymentMethod.Cash, PaymentMethod.BankTransfer }, report.Revenue.Select(r => r.Method).ToArray());
        Assert.Equal(10500m, report.RevenueNet);
    }

    [Fact]
    public void Payment_dates_at_both_ends_of_the_period_are_included()
    {
        var edges = new[]
        {
            Pay(A1, PaymentKind.RentalPayment, 100m, PaymentMethod.Cash, D(12, 1)),
            Pay(A1, PaymentKind.RentalPayment, 200m, PaymentMethod.Cash, D(12, 10)),
            Pay(A1, PaymentKind.RentalPayment, 400m, PaymentMethod.Cash, D(12, 11)),   // one day after
        };

        Assert.Equal(300m, ReportCalculator.Build(Period, Today, Fleet, Bookings, edges).RevenueNet);
    }

    [Fact]
    public void No_payments_means_no_revenue_rows() =>
        Assert.Empty(ReportCalculator.Build(Period, Today, Fleet, Bookings, []).Revenue);

    // ---- outstanding balances ----

    [Fact]
    public void Outstanding_balances_use_all_recorded_payments_and_are_biggest_first()
    {
        var outstanding = Report().Outstanding;

        Assert.Equal(new[] { Dd.Reservation.Id, A1.Reservation.Id, A2.Reservation.Id },
            outstanding.Select(r => r.Booking.Reservation.Id).ToArray());
        Assert.Equal(new[] { 3000m, 1000m, 500m }, outstanding.Select(r => r.BalanceDue).ToArray());
        Assert.Equal(new[] { 0m, 5000m, 7500m }, outstanding.Select(r => r.AmountPaid).ToArray());
        Assert.Equal(new[] { PaymentState.Unpaid, PaymentState.Partial, PaymentState.Partial },
            outstanding.Select(r => r.State).ToArray());
        Assert.Equal(4500m, Report().OutstandingTotal);
    }

    [Fact]
    public void Outstanding_balances_ignore_the_period_and_pending_bookings()
    {
        var otherPeriod = new DateRange(D(1, 1), D(1, 31));
        var report = ReportCalculator.Build(otherPeriod, Today, Fleet, Bookings, Payments);

        Assert.Equal(3, report.Outstanding.Count);     // the pending booking is never listed
        Assert.Equal(4500m, report.OutstandingTotal);
    }

    [Fact]
    public void A_booking_paid_in_full_or_overpaid_is_not_outstanding()
    {
        var paid = Book(VanA, ReservationStatus.Completed, D(12, 1), D(12, 2));       // 2000
        var over = Book(VanB, ReservationStatus.Confirmed, D(12, 3), D(12, 4));       // 2000
        var payments = new[]
        {
            Pay(paid, PaymentKind.RentalPayment, 2000m, PaymentMethod.Cash, D(12, 2)),
            Pay(over, PaymentKind.RentalPayment, 2000m, PaymentMethod.Cash, D(12, 3)),
            Pay(over, PaymentKind.Deposit, 500m, PaymentMethod.Cash, D(12, 3)),
        };

        Assert.Empty(ReportCalculator.Build(Period, Today, Fleet, [paid, over], payments).Outstanding);
    }

    [Fact]
    public void A_voided_payment_does_not_reduce_what_is_owed()
    {
        var booking = Book(VanA, ReservationStatus.Confirmed, D(12, 1), D(12, 2));    // 2000
        var payments = new[] { Pay(booking, PaymentKind.RentalPayment, 2000m, PaymentMethod.Cash, D(12, 1), PaymentStatus.Voided) };

        var row = Assert.Single(ReportCalculator.Build(Period, Today, Fleet, [booking], payments).Outstanding);
        Assert.Equal(2000m, row.BalanceDue);
    }

    [Fact]
    public void An_empty_system_gives_an_empty_report()
    {
        var report = ReportCalculator.Build(Period, Today, [], [], []);

        Assert.Empty(report.Utilization);
        Assert.Equal(0m, report.OverallUtilizationPercent);
        Assert.Empty(report.Rentals);
        Assert.Empty(report.Revenue);
        Assert.Equal(0m, report.RevenueNet);
        Assert.Empty(report.Outstanding);
        Assert.Equal(0m, report.OutstandingTotal);
    }

    [Fact]
    public void The_report_remembers_its_period_and_date()
    {
        var report = Report();
        Assert.Equal(Period, report.Period);
        Assert.Equal(Today, report.AsOf);
    }
}
