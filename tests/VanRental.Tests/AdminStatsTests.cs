using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class AdminStatsCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 24);

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static Reservation R(ReservationStatus status, DateOnly start, DateOnly end, DateTimeOffset? created = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Status = status,
            StartDate = start,
            EndDate = end,
            CreatedAt = created ?? new DateTimeOffset(2026, 11, 20, 3, 0, 0, TimeSpan.Zero),
        };

    private static Vehicle V(VehicleStatus status) => new() { Id = Guid.NewGuid(), Status = status };

    private static AdminStats Calc(IEnumerable<Reservation>? reservations = null, IEnumerable<Vehicle>? vans = null, int customers = 0) =>
        AdminStatsCalculator.Calculate(reservations ?? [], vans ?? [], customers, Today);

    [Fact]
    public void An_empty_system_has_all_zeros()
    {
        var stats = Calc();

        Assert.Equal(Today, stats.AsOf);
        Assert.Equal(0, stats.PendingRequests);
        Assert.Null(stats.OldestPendingDays);
        Assert.Equal(0, stats.ActiveRentals);
        Assert.Equal(0, stats.PickUpsToday);
        Assert.Equal(0, stats.ReturnsToday);
        Assert.Equal(0, stats.UpcomingConfirmed);
        Assert.Equal(0, stats.NeedsClosing);
        Assert.Equal(0, stats.VansAvailable);
        Assert.Equal(0, stats.Customers);
    }

    [Fact]
    public void Pending_requests_are_counted()
    {
        var stats = Calc([
            R(ReservationStatus.Pending, D(12, 1), D(12, 2)),
            R(ReservationStatus.Pending, D(12, 5), D(12, 6)),
            R(ReservationStatus.Confirmed, D(12, 1), D(12, 2)),
        ]);

        Assert.Equal(2, stats.PendingRequests);
    }

    [Fact]
    public void A_booking_is_active_on_its_first_and_last_day_and_in_between()
    {
        Assert.Equal(1, Calc([R(ReservationStatus.Confirmed, Today, D(11, 26))]).ActiveRentals);        // first day
        Assert.Equal(1, Calc([R(ReservationStatus.Confirmed, D(11, 22), Today)]).ActiveRentals);        // last day
        Assert.Equal(1, Calc([R(ReservationStatus.Confirmed, D(11, 20), D(11, 28))]).ActiveRentals);    // in between
    }

    [Fact]
    public void A_booking_is_not_active_the_day_before_it_starts_or_the_day_after_it_ends()
    {
        Assert.Equal(0, Calc([R(ReservationStatus.Confirmed, D(11, 25), D(11, 27))]).ActiveRentals);
        Assert.Equal(0, Calc([R(ReservationStatus.Confirmed, D(11, 20), D(11, 23))]).ActiveRentals);
    }

    [Fact]
    public void Pick_ups_and_returns_today_are_counted_separately()
    {
        var stats = Calc([
            R(ReservationStatus.Confirmed, Today, D(11, 27)),     // picks up today
            R(ReservationStatus.Confirmed, D(11, 21), Today),     // returns today
            R(ReservationStatus.Confirmed, Today, Today),         // both, a one-day rental
        ]);

        Assert.Equal(2, stats.PickUpsToday);
        Assert.Equal(2, stats.ReturnsToday);
        Assert.Equal(3, stats.ActiveRentals);
    }

    [Fact]
    public void Upcoming_bookings_start_after_today()
    {
        var stats = Calc([
            R(ReservationStatus.Confirmed, D(11, 25), D(11, 26)),
            R(ReservationStatus.Confirmed, D(12, 10), D(12, 12)),
            R(ReservationStatus.Confirmed, Today, D(11, 26)),     // starts today, so not upcoming
        ]);

        Assert.Equal(2, stats.UpcomingConfirmed);
    }

    [Fact]
    public void A_confirmed_booking_whose_return_date_has_passed_needs_closing()
    {
        var stats = Calc([
            R(ReservationStatus.Confirmed, D(11, 1), D(11, 5)),
            R(ReservationStatus.Confirmed, D(11, 20), D(11, 23)),  // ended yesterday
            R(ReservationStatus.Confirmed, D(11, 20), Today),      // ends today, so not yet
        ]);

        Assert.Equal(2, stats.NeedsClosing);
    }

    [Theory]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    public void Finished_reservations_are_not_counted_anywhere(ReservationStatus status)
    {
        var stats = Calc([R(status, D(11, 20), D(11, 28))]);

        Assert.Equal(0, stats.PendingRequests);
        Assert.Equal(0, stats.ActiveRentals);
        Assert.Equal(0, stats.PickUpsToday);
        Assert.Equal(0, stats.ReturnsToday);
        Assert.Equal(0, stats.UpcomingConfirmed);
        Assert.Equal(0, stats.NeedsClosing);
    }

    [Fact]
    public void Pending_requests_are_never_counted_as_rentals()
    {
        var stats = Calc([R(ReservationStatus.Pending, D(11, 20), D(11, 28))]);

        Assert.Equal(1, stats.PendingRequests);
        Assert.Equal(0, stats.ActiveRentals);
        Assert.Equal(0, stats.NeedsClosing);
    }

    // ---- oldest pending ----

    [Fact]
    public void The_oldest_pending_request_age_counts_philippine_days()
    {
        // 15:00 UTC on 22 Nov is 23:00 on 22 Nov in Manila, so it is 2 days old on 24 Nov.
        var stats = Calc([
            R(ReservationStatus.Pending, D(12, 1), D(12, 2), new DateTimeOffset(2026, 11, 22, 15, 0, 0, TimeSpan.Zero)),
            R(ReservationStatus.Pending, D(12, 1), D(12, 2), new DateTimeOffset(2026, 11, 23, 9, 0, 0, TimeSpan.Zero)),
        ]);

        Assert.Equal(2, stats.OldestPendingDays);
    }

    [Fact]
    public void A_request_sent_just_after_midnight_in_manila_came_in_today()
    {
        // 17:00 UTC on 23 Nov is 01:00 on 24 Nov in Manila.
        var stats = Calc([R(ReservationStatus.Pending, D(12, 1), D(12, 2), new DateTimeOffset(2026, 11, 23, 17, 0, 0, TimeSpan.Zero))]);
        Assert.Equal(0, stats.OldestPendingDays);
    }

    [Fact]
    public void A_creation_time_in_the_future_never_gives_a_negative_age()
    {
        var stats = Calc([R(ReservationStatus.Pending, D(12, 1), D(12, 2), new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero))]);
        Assert.Equal(0, stats.OldestPendingDays);
    }

    // ---- vans and customers ----

    [Fact]
    public void Vans_are_counted_by_status()
    {
        var stats = Calc(vans: [
            V(VehicleStatus.Available), V(VehicleStatus.Available), V(VehicleStatus.Available),
            V(VehicleStatus.Maintenance),
            V(VehicleStatus.Archived), V(VehicleStatus.Archived),
        ]);

        Assert.Equal(3, stats.VansAvailable);
        Assert.Equal(1, stats.VansInMaintenance);
        Assert.Equal(2, stats.VansArchived);
    }

    [Fact]
    public void The_customer_count_is_passed_through() =>
        Assert.Equal(17, Calc(customers: 17).Customers);

    [Fact]
    public void The_sample_data_gives_the_expected_picture()
    {
        // The sample bookings were dated around 28 Oct, so on 24 Nov all three confirmed ones have ended.
        var stats = Calc(
            [
                R(ReservationStatus.Confirmed, D(10, 27), D(10, 30)),
                R(ReservationStatus.Confirmed, D(11, 2), D(11, 6)),
                R(ReservationStatus.Confirmed, D(11, 11), D(11, 13)),
                R(ReservationStatus.Pending, D(11, 22), D(11, 25), new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero)),
                R(ReservationStatus.Pending, D(11, 23), D(11, 26), new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero)),
                R(ReservationStatus.Pending, D(11, 4), D(11, 5), new DateTimeOffset(2026, 10, 28, 9, 0, 0, TimeSpan.Zero)),
            ],
            [
                V(VehicleStatus.Available), V(VehicleStatus.Available), V(VehicleStatus.Available),
                V(VehicleStatus.Available), V(VehicleStatus.Available), V(VehicleStatus.Available),
                V(VehicleStatus.Maintenance), V(VehicleStatus.Archived),
            ],
            customers: 2);

        Assert.Equal(3, stats.PendingRequests);
        Assert.Equal(3, stats.NeedsClosing);
        Assert.Equal(0, stats.ActiveRentals);
        Assert.Equal(6, stats.VansAvailable);
        Assert.Equal(1, stats.VansInMaintenance);
        Assert.Equal(1, stats.VansArchived);
        Assert.Equal(2, stats.Customers);
        Assert.Equal(28, stats.OldestPendingDays);
    }
}

public class AdminStatsTextTests
{
    [Theory]
    [InlineData(null, "Nothing is waiting")]
    [InlineData(0, "The oldest request came in today")]
    [InlineData(1, "The oldest request is 1 day old")]
    [InlineData(5, "The oldest request is 5 days old")]
    public void The_oldest_pending_wording(int? days, string expected) =>
        Assert.Equal(expected, AdminStatsText.OldestPending(days));

    [Fact]
    public void The_van_breakdown_names_maintenance_and_archived()
    {
        var stats = new AdminStats(new DateOnly(2026, 11, 24), 0, null, 0, 0, 0, 0, 0, 6, 1, 2, 0);
        Assert.Equal("1 in maintenance, 2 archived", AdminStatsText.VanBreakdown(stats));
    }
}

public class AdminMenuTests
{
    private static readonly AdminMenuItem[] Items =
    [
        new("Dashboard", "admin", true, ExactMatch: true),
        new("Vehicles", "admin/vehicles", true),
        new("Customers", "admin/customers", false),
    ];

    [Fact]
    public void An_available_page_gives_its_address() =>
        Assert.Equal("admin/vehicles", AdminMenu.LinkIfAvailable(Items, "admin/vehicles"));

    [Fact]
    public void A_query_is_added_to_the_address() =>
        Assert.Equal("admin/vehicles?status=archived", AdminMenu.LinkIfAvailable(Items, "admin/vehicles", "?status=archived"));

    [Fact]
    public void A_page_that_is_not_built_yet_gives_null() =>
        Assert.Null(AdminMenu.LinkIfAvailable(Items, "admin/customers"));

    [Fact]
    public void An_unknown_page_gives_null() =>
        Assert.Null(AdminMenu.LinkIfAvailable(Items, "admin/nothing"));

    [Fact]
    public void The_match_ignores_upper_and_lower_case() =>
        Assert.Equal("admin/vehicles", AdminMenu.LinkIfAvailable(Items, "ADMIN/Vehicles"));

    [Fact]
    public void The_real_menu_starts_with_the_dashboard_and_lists_every_planned_area()
    {
        Assert.Equal("Dashboard", AdminMenu.Items[0].Label);
        Assert.True(AdminMenu.Items[0].Available);
        Assert.True(AdminMenu.Items[0].ExactMatch);
        Assert.Equal(
            new[] { "Dashboard", "Vehicles", "Customers", "Reservations", "Payments", "Reports" },
            AdminMenu.Items.Select(i => i.Label).ToArray());
    }

    [Fact]
    public void Menu_paths_are_unique_and_relative()
    {
        var paths = AdminMenu.Items.Select(i => i.Path).ToList();
        Assert.Equal(paths.Count, paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(paths, p => Assert.False(p.StartsWith('/')));
        Assert.All(paths, p => Assert.StartsWith("admin", p));
    }
}
