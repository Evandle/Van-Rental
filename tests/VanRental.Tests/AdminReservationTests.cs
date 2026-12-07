using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class AdminReservationListTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);
    private static DateTimeOffset At(int month, int day) => new(2026, month, day, 9, 0, 0, TimeSpan.Zero);

    private static AdminBooking B(string label, ReservationStatus status, DateOnly start, DateOnly end, DateTimeOffset created,
        string customer = "Customer", string van = "Van") =>
        new(new Reservation { Id = Guid.NewGuid(), Status = status, StartDate = start, EndDate = end, CreatedAt = created, ContactPhone = label },
            new Profile { FullName = customer, Email = customer.ToLowerInvariant() + "@example.com" },
            new Vehicle { Name = van, PlateNumber = "PLT 000" });

    private static readonly AdminBooking[] Data =
    [
        B("p-new", ReservationStatus.Pending, D(12, 5), D(12, 6), At(11, 20), "Maria Santos", "Toyota Alphard"),
        B("p-old", ReservationStatus.Pending, D(12, 1), D(12, 2), At(11, 2), "Juan Dela Cruz", "Suzuki APV"),
        B("c-late", ReservationStatus.Confirmed, D(12, 20), D(12, 22), At(11, 5), "Maria Santos", "Hyundai Staria"),
        B("c-soon", ReservationStatus.Confirmed, D(12, 3), D(12, 4), At(11, 6), "Juan Dela Cruz", "Toyota Alphard"),
        B("done", ReservationStatus.Completed, D(10, 1), D(10, 3), At(9, 1)),
        B("cancelled", ReservationStatus.Cancelled, D(11, 1), D(11, 2), At(10, 1)),
        B("rejected", ReservationStatus.Rejected, D(11, 3), D(11, 4), At(10, 5)),
    ];

    private static string[] Labels(IEnumerable<AdminBooking> items) => items.Select(b => b.Reservation.ContactPhone).ToArray();

    [Theory]
    [InlineData(null, ReservationFilter.Pending)]
    [InlineData("", ReservationFilter.Pending)]
    [InlineData("nonsense", ReservationFilter.Pending)]
    [InlineData("pending", ReservationFilter.Pending)]
    [InlineData("confirmed", ReservationFilter.Confirmed)]
    [InlineData("COMPLETED", ReservationFilter.Completed)]
    [InlineData(" cancelled ", ReservationFilter.Cancelled)]
    [InlineData("rejected", ReservationFilter.Rejected)]
    [InlineData("all", ReservationFilter.All)]
    public void The_status_in_the_address_is_understood(string? text, ReservationFilter expected) =>
        Assert.Equal(expected, AdminReservationList.ParseFilter(text));

    [Fact]
    public void Every_filter_round_trips_through_the_address()
    {
        foreach (var filter in Enum.GetValues<ReservationFilter>())
        {
            Assert.Equal(filter, AdminReservationList.ParseFilter(AdminReservationList.ToQuery(filter)));
        }
    }

    [Fact]
    public void The_pending_queue_is_oldest_request_first() =>
        Assert.Equal(new[] { "p-old", "p-new" }, Labels(AdminReservationList.Apply(Data, ReservationFilter.Pending, null)));

    [Fact]
    public void Confirmed_bookings_are_soonest_trip_first() =>
        Assert.Equal(new[] { "c-soon", "c-late" }, Labels(AdminReservationList.Apply(Data, ReservationFilter.Confirmed, null)));

    [Fact]
    public void All_is_newest_request_first() =>
        Assert.Equal(
            new[] { "p-new", "c-soon", "c-late", "p-old", "rejected", "cancelled", "done" },
            Labels(AdminReservationList.Apply(Data, ReservationFilter.All, null)));

    [Theory]
    [InlineData(ReservationFilter.Pending, 2)]
    [InlineData(ReservationFilter.Confirmed, 2)]
    [InlineData(ReservationFilter.Completed, 1)]
    [InlineData(ReservationFilter.Cancelled, 1)]
    [InlineData(ReservationFilter.Rejected, 1)]
    [InlineData(ReservationFilter.All, 7)]
    public void Each_tab_has_the_right_count(ReservationFilter filter, int expected) =>
        Assert.Equal(expected, AdminReservationList.Count(Data, filter));

    [Fact]
    public void Search_finds_a_customer_by_name_ignoring_case() =>
        Assert.Equal(new[] { "p-new" }, Labels(AdminReservationList.Apply(Data, ReservationFilter.Pending, "MARIA")));

    [Fact]
    public void Search_finds_a_customer_by_email() =>
        Assert.Equal(new[] { "p-old" }, Labels(AdminReservationList.Apply(Data, ReservationFilter.Pending, "juan dela cruz@")));

    [Fact]
    public void Search_finds_a_van_by_name() =>
        Assert.Equal(new[] { "p-new" }, Labels(AdminReservationList.Apply(Data, ReservationFilter.Pending, "alphard")));

    [Fact]
    public void Search_finds_a_booking_by_its_reference()
    {
        var target = Data[2];
        var reference = BookingReference.Of(target.Reservation.Id);
        Assert.Equal(new[] { "c-late" }, Labels(AdminReservationList.Apply(Data, ReservationFilter.All, reference.ToLowerInvariant())));
    }

    [Fact]
    public void Search_finds_a_booking_by_the_contact_phone()
    {
        var item = B("0917 555 0111", ReservationStatus.Pending, D(12, 1), D(12, 2), At(11, 1));
        Assert.Single(AdminReservationList.Apply([item], ReservationFilter.Pending, "555 0111"));
    }

    [Fact]
    public void Search_applies_inside_the_chosen_tab() =>
        Assert.Empty(AdminReservationList.Apply(Data, ReservationFilter.Completed, "alphard"));

    [Fact]
    public void A_booking_whose_customer_or_van_cannot_be_read_still_appears_and_is_named()
    {
        var item = new AdminBooking(new Reservation { Status = ReservationStatus.Pending, CreatedAt = At(11, 1) }, null, null);

        Assert.Single(AdminReservationList.Apply([item], ReservationFilter.Pending, null));
        Assert.Equal("Unknown customer", item.CustomerName);
        Assert.Equal("Unknown van", item.VanName);
    }

    [Fact]
    public void A_customer_without_a_name_is_shown_by_email()
    {
        var item = new AdminBooking(new Reservation(), new Profile { FullName = " ", Email = "x@example.com" }, null);
        Assert.Equal("x@example.com", item.CustomerName);
    }
}

public class ReservationActionsTests
{
    [Fact]
    public void A_pending_request_can_be_approved_rejected_or_cancelled() =>
        Assert.Equal(
            new[] { ReservationActionKind.Approve, ReservationActionKind.Reject, ReservationActionKind.Cancel },
            ReservationActions.For(ReservationStatus.Pending).Select(a => a.Kind).ToArray());

    [Fact]
    public void A_confirmed_booking_can_be_completed_or_cancelled() =>
        Assert.Equal(
            new[] { ReservationActionKind.Complete, ReservationActionKind.Cancel },
            ReservationActions.For(ReservationStatus.Confirmed).Select(a => a.Kind).ToArray());

    [Theory]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    public void Finished_reservations_have_no_actions(ReservationStatus status) =>
        Assert.Empty(ReservationActions.For(status));

    [Fact]
    public void The_actions_always_match_the_status_flow()
    {
        foreach (var from in Enum.GetValues<ReservationStatus>())
        {
            var offered = ReservationActions.For(from).Select(a => a.To).ToArray();
            Assert.Equal(StatusFlow.NextStatuses(from).ToArray(), offered);
            Assert.All(offered, to => Assert.True(StatusFlow.CanChange(from, to)));
        }
    }

    [Fact]
    public void Each_action_leads_to_the_status_its_label_says()
    {
        Assert.Equal(ReservationStatus.Confirmed, ReservationActions.Describe(ReservationStatus.Confirmed).To);
        Assert.Equal("Approve request", ReservationActions.Describe(ReservationStatus.Confirmed).Label);
        Assert.Equal("Reject request", ReservationActions.Describe(ReservationStatus.Rejected).Label);
        Assert.Equal("Mark as completed", ReservationActions.Describe(ReservationStatus.Completed).Label);
        Assert.Equal("Cancel booking", ReservationActions.Describe(ReservationStatus.Cancelled).Label);
    }

    [Fact]
    public void Only_rejecting_needs_a_reason()
    {
        foreach (var status in Enum.GetValues<ReservationStatus>())
        {
            Assert.Equal(StatusFlow.RequiresReason(status), ReservationActions.Describe(status).NeedsReason);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejecting_without_a_reason_is_refused_with_the_database_sentence(string? note) =>
        Assert.Equal("Please give a reason before rejecting a request.",
            ReservationActions.ValidateNote(ReservationActions.Describe(ReservationStatus.Rejected), note));

    [Fact]
    public void Rejecting_with_a_reason_is_fine() =>
        Assert.Null(ReservationActions.ValidateNote(ReservationActions.Describe(ReservationStatus.Rejected), "Van is booked."));

    [Fact]
    public void Approving_without_a_note_is_fine() =>
        Assert.Null(ReservationActions.ValidateNote(ReservationActions.Describe(ReservationStatus.Confirmed), null));

    [Fact]
    public void A_note_over_one_thousand_characters_is_refused()
    {
        var action = ReservationActions.Describe(ReservationStatus.Cancelled);
        Assert.Null(ReservationActions.ValidateNote(action, new string('n', 1000)));
        Assert.NotNull(ReservationActions.ValidateNote(action, new string('n', 1001)));
    }
}

public class ReservationOverlapTests
{
    private static readonly Guid VanA = Guid.NewGuid();
    private static readonly Guid VanB = Guid.NewGuid();

    private static DateOnly D(int day) => new(2026, 12, day);

    private static Reservation R(Guid van, ReservationStatus status, int startDay, int endDay) =>
        new() { Id = Guid.NewGuid(), VehicleId = van, Status = status, StartDate = D(startDay), EndDate = D(endDay), CreatedAt = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero) };

    [Fact]
    public void Overlapping_pending_and_confirmed_bookings_for_the_same_van_compete()
    {
        var target = R(VanA, ReservationStatus.Pending, 10, 12);
        var others = new[]
        {
            R(VanA, ReservationStatus.Pending, 11, 13),
            R(VanA, ReservationStatus.Confirmed, 12, 14),
        };

        Assert.Equal(2, ReservationOverlap.Competing(target, others).Count);
    }

    [Fact]
    public void Other_vans_other_days_and_the_booking_itself_are_ignored()
    {
        var target = R(VanA, ReservationStatus.Pending, 10, 12);
        var others = new[]
        {
            target,                                              // itself
            R(VanB, ReservationStatus.Confirmed, 10, 12),         // another van
            R(VanA, ReservationStatus.Confirmed, 13, 15),         // starts the day after
            R(VanA, ReservationStatus.Confirmed, 7, 9),           // ends the day before
        };

        Assert.Empty(ReservationOverlap.Competing(target, others));
    }

    [Fact]
    public void Sharing_a_single_day_counts_as_competing()
    {
        var target = R(VanA, ReservationStatus.Pending, 10, 12);
        Assert.Single(ReservationOverlap.Competing(target, [R(VanA, ReservationStatus.Pending, 12, 14)]));
    }

    [Theory]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    public void Cancelled_and_rejected_bookings_do_not_compete(ReservationStatus status)
    {
        var target = R(VanA, ReservationStatus.Pending, 10, 12);
        Assert.Empty(ReservationOverlap.Competing(target, [R(VanA, status, 10, 12)]));
    }

    [Fact]
    public void A_completed_booking_competes_because_the_database_treats_it_as_holding_the_van()
    {
        var target = R(VanA, ReservationStatus.Pending, 10, 12);
        Assert.Single(ReservationOverlap.Competing(target, [R(VanA, ReservationStatus.Completed, 11, 11)]));
    }

    [Fact]
    public void A_confirmed_or_completed_overlap_blocks_approval_but_a_pending_one_does_not()
    {
        var target = R(VanA, ReservationStatus.Pending, 10, 12);

        Assert.True(ReservationOverlap.HasBlockingConflict(target, [R(VanA, ReservationStatus.Confirmed, 11, 13)]));
        Assert.True(ReservationOverlap.HasBlockingConflict(target, [R(VanA, ReservationStatus.Completed, 11, 13)]));
        Assert.False(ReservationOverlap.HasBlockingConflict(target, [R(VanA, ReservationStatus.Pending, 11, 13)]));
        Assert.False(ReservationOverlap.HasBlockingConflict(target, []));
    }

    [Fact]
    public void The_competing_list_is_in_date_order()
    {
        var target = R(VanA, ReservationStatus.Pending, 10, 20);
        var later = R(VanA, ReservationStatus.Pending, 15, 16);
        var earlier = R(VanA, ReservationStatus.Pending, 11, 12);

        Assert.Equal(new[] { earlier.Id, later.Id },
            ReservationOverlap.Competing(target, [later, earlier]).Select(r => r.Id).ToArray());
    }
}
