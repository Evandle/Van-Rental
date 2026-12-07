using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class StatusFlowTests
{
    private static readonly HashSet<(ReservationStatus From, ReservationStatus To)> Allowed =
    [
        (ReservationStatus.Pending, ReservationStatus.Confirmed),
        (ReservationStatus.Pending, ReservationStatus.Rejected),
        (ReservationStatus.Pending, ReservationStatus.Cancelled),
        (ReservationStatus.Confirmed, ReservationStatus.Completed),
        (ReservationStatus.Confirmed, ReservationStatus.Cancelled),
    ];

    [Fact]
    public void Exactly_the_five_moves_from_the_brief_are_allowed()
    {
        foreach (var from in Enum.GetValues<ReservationStatus>())
        {
            foreach (var to in Enum.GetValues<ReservationStatus>())
            {
                Assert.Equal(Allowed.Contains((from, to)), StatusFlow.CanChange(from, to));
            }
        }
    }

    [Fact]
    public void Next_statuses_from_pending() =>
        Assert.Equal(
            new[] { ReservationStatus.Confirmed, ReservationStatus.Rejected, ReservationStatus.Cancelled },
            StatusFlow.NextStatuses(ReservationStatus.Pending));

    [Fact]
    public void Next_statuses_from_confirmed() =>
        Assert.Equal(
            new[] { ReservationStatus.Completed, ReservationStatus.Cancelled },
            StatusFlow.NextStatuses(ReservationStatus.Confirmed));

    [Theory]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    public void Finished_statuses_have_no_next_status(ReservationStatus status)
    {
        Assert.True(StatusFlow.IsFinal(status));
        Assert.Empty(StatusFlow.NextStatuses(status));
    }

    [Fact]
    public void A_customer_can_only_cancel_a_pending_reservation()
    {
        foreach (var status in Enum.GetValues<ReservationStatus>())
        {
            Assert.Equal(status == ReservationStatus.Pending, StatusFlow.CustomerCanCancel(status));
        }
    }

    [Fact]
    public void Only_rejecting_needs_a_reason()
    {
        foreach (var status in Enum.GetValues<ReservationStatus>())
        {
            Assert.Equal(status == ReservationStatus.Rejected, StatusFlow.RequiresReason(status));
        }
    }

    [Theory]
    [InlineData(ReservationStatus.Pending, true)]
    [InlineData(ReservationStatus.Confirmed, true)]
    [InlineData(ReservationStatus.Completed, false)]
    [InlineData(ReservationStatus.Cancelled, false)]
    [InlineData(ReservationStatus.Rejected, false)]
    public void Van_and_dates_can_only_change_while_pending_or_confirmed(ReservationStatus status, bool allowed) =>
        Assert.Equal(allowed, StatusFlow.CanChangeVanOrDates(status));
}
