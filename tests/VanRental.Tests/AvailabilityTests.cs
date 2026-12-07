using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class AvailabilityTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);
    private static DateRange R(int fromDay, int toDay) => new(D(2026, 11, fromDay), D(2026, 11, toDay));

    [Theory]
    [InlineData(ReservationStatus.Confirmed, true)]
    [InlineData(ReservationStatus.Completed, true)]
    [InlineData(ReservationStatus.Pending, false)]
    [InlineData(ReservationStatus.Cancelled, false)]
    [InlineData(ReservationStatus.Rejected, false)]
    public void Only_confirmed_and_completed_reservations_block_a_van(ReservationStatus status, bool blocks) =>
        Assert.Equal(blocks, AvailabilityRules.Blocks(status));

    [Fact]
    public void A_confirmed_booking_blocks_an_overlapping_request()
    {
        var existing = new[] { new BookedPeriod(ReservationStatus.Confirmed, R(1, 3)) };
        Assert.True(AvailabilityRules.HasBlockingOverlap(existing, R(3, 5)));
    }

    [Fact]
    public void A_completed_booking_blocks_an_overlapping_request()
    {
        var existing = new[] { new BookedPeriod(ReservationStatus.Completed, R(1, 3)) };
        Assert.True(AvailabilityRules.HasBlockingOverlap(existing, R(2, 2)));
    }

    [Fact]
    public void A_request_starting_the_day_after_a_booking_ends_is_free()
    {
        var existing = new[] { new BookedPeriod(ReservationStatus.Confirmed, R(1, 3)) };
        Assert.False(AvailabilityRules.HasBlockingOverlap(existing, R(4, 5)));
    }

    [Fact]
    public void Pending_requests_never_block()
    {
        var existing = new[] { new BookedPeriod(ReservationStatus.Pending, R(1, 3)) };
        Assert.False(AvailabilityRules.HasBlockingOverlap(existing, R(1, 3)));
    }

    [Fact]
    public void Cancelled_and_rejected_reservations_never_block()
    {
        var existing = new[]
        {
            new BookedPeriod(ReservationStatus.Cancelled, R(1, 3)),
            new BookedPeriod(ReservationStatus.Rejected, R(1, 3)),
        };
        Assert.False(AvailabilityRules.HasBlockingOverlap(existing, R(1, 3)));
    }

    [Fact]
    public void No_bookings_means_no_overlap() =>
        Assert.False(AvailabilityRules.HasBlockingOverlap(Array.Empty<BookedPeriod>(), R(1, 3)));

    [Theory]
    [InlineData(VehicleStatus.Available, true)]
    [InlineData(VehicleStatus.Maintenance, false)]
    [InlineData(VehicleStatus.Archived, false)]
    public void Only_available_vans_can_be_booked(VehicleStatus status, bool bookable) =>
        Assert.Equal(bookable, AvailabilityRules.IsBookable(status));

    [Fact]
    public void A_van_in_maintenance_is_never_available_even_with_no_bookings() =>
        Assert.False(AvailabilityRules.IsAvailable(VehicleStatus.Maintenance, Array.Empty<BookedPeriod>(), R(1, 3)));

    [Fact]
    public void An_available_van_with_a_free_period_is_available()
    {
        var existing = new[] { new BookedPeriod(ReservationStatus.Confirmed, R(10, 12)) };
        Assert.True(AvailabilityRules.IsAvailable(VehicleStatus.Available, existing, R(1, 3)));
    }
}
