using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class BookingListTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static DateTimeOffset At(int month, int day) => new(2026, month, day, 9, 0, 0, TimeSpan.Zero);

    private static BookingView B(string name, ReservationStatus status, DateOnly start, DateOnly end, DateTimeOffset created) =>
        new(new Reservation
        {
            Id = Guid.NewGuid(),
            Status = status,
            StartDate = start,
            EndDate = end,
            CreatedAt = created,
        }, new Vehicle { Name = name });

    // Mirrors Maria's sample bookings: 2 completed, 2 confirmed, 1 cancelled, 1 pending.
    private static readonly BookingView[] Maria =
    [
        B("completed-old", ReservationStatus.Completed, D(9, 13), D(9, 16), At(9, 8)),
        B("completed-new", ReservationStatus.Completed, D(10, 8), D(10, 10), At(10, 4)),
        B("confirmed-now", ReservationStatus.Confirmed, D(10, 27), D(10, 30), At(10, 22)),
        B("confirmed-later", ReservationStatus.Confirmed, D(11, 11), D(11, 13), At(10, 25)),
        B("cancelled", ReservationStatus.Cancelled, D(11, 10), D(11, 11), At(10, 26)),
        B("pending", ReservationStatus.Pending, D(11, 22), D(11, 25), At(10, 27)),
    ];

    private static string[] Names(IEnumerable<BookingView> list) => list.Select(b => b.Van!.Name).ToArray();

    [Theory]
    [InlineData(ReservationStatus.Pending, true)]
    [InlineData(ReservationStatus.Confirmed, true)]
    [InlineData(ReservationStatus.Completed, false)]
    [InlineData(ReservationStatus.Cancelled, false)]
    [InlineData(ReservationStatus.Rejected, false)]
    public void Only_pending_and_confirmed_are_active(ReservationStatus status, bool active) =>
        Assert.Equal(active, BookingList.IsActive(status));

    [Fact]
    public void All_shows_everything_newest_request_first() =>
        Assert.Equal(
            new[] { "pending", "cancelled", "confirmed-later", "confirmed-now", "completed-new", "completed-old" },
            Names(BookingList.Apply(Maria, BookingTab.All)));

    [Fact]
    public void Active_shows_pending_and_confirmed_with_the_soonest_trip_first() =>
        Assert.Equal(
            new[] { "confirmed-now", "confirmed-later", "pending" },
            Names(BookingList.Apply(Maria, BookingTab.Active)));

    [Fact]
    public void Past_shows_the_rest_with_the_most_recent_first() =>
        Assert.Equal(
            new[] { "cancelled", "completed-new", "completed-old" },
            Names(BookingList.Apply(Maria, BookingTab.Past)));

    [Fact]
    public void The_tab_counts_add_up()
    {
        Assert.Equal(6, BookingList.Count(Maria, BookingTab.All));
        Assert.Equal(3, BookingList.Count(Maria, BookingTab.Active));
        Assert.Equal(3, BookingList.Count(Maria, BookingTab.Past));
        Assert.Equal(
            BookingList.Count(Maria, BookingTab.All),
            BookingList.Count(Maria, BookingTab.Active) + BookingList.Count(Maria, BookingTab.Past));
    }

    [Fact]
    public void Rejected_bookings_are_history()
    {
        var rejected = B("rejected", ReservationStatus.Rejected, D(11, 14), D(11, 15), At(10, 26));
        Assert.Single(BookingList.Apply([rejected], BookingTab.Past));
        Assert.Empty(BookingList.Apply([rejected], BookingTab.Active));
    }

    [Fact]
    public void Two_active_bookings_starting_the_same_day_keep_the_older_request_first()
    {
        var first = B("first", ReservationStatus.Pending, D(12, 1), D(12, 2), At(11, 1));
        var second = B("second", ReservationStatus.Pending, D(12, 1), D(12, 2), At(11, 2));
        Assert.Equal(new[] { "first", "second" }, Names(BookingList.Apply([second, first], BookingTab.Active)));
    }

    [Fact]
    public void An_empty_list_gives_empty_tabs()
    {
        Assert.Empty(BookingList.Apply([], BookingTab.All));
        Assert.Equal(0, BookingList.Count([], BookingTab.Active));
    }
}

public class BookingTextTests
{
    [Theory]
    [InlineData(ReservationStatus.Pending, "Pending")]
    [InlineData(ReservationStatus.Confirmed, "Confirmed")]
    [InlineData(ReservationStatus.Completed, "Completed")]
    [InlineData(ReservationStatus.Cancelled, "Cancelled")]
    [InlineData(ReservationStatus.Rejected, "Rejected")]
    public void Every_status_has_a_label(ReservationStatus status, string expected) =>
        Assert.Equal(expected, BookingText.Label(status));

    [Fact]
    public void Every_status_has_its_own_explanation()
    {
        var explanations = Enum.GetValues<ReservationStatus>().Select(BookingText.Explain).ToList();

        Assert.All(explanations, text => Assert.False(string.IsNullOrWhiteSpace(text)));
        Assert.Equal(explanations.Count, explanations.Distinct().Count());
    }

    [Fact]
    public void A_pending_explanation_says_the_van_is_not_held() =>
        Assert.Contains("does not hold the van", BookingText.Explain(ReservationStatus.Pending));

    [Fact]
    public void Only_a_pending_booking_can_be_cancelled_by_the_customer()
    {
        foreach (var status in Enum.GetValues<ReservationStatus>())
        {
            Assert.Equal(status == ReservationStatus.Pending, BookingText.CanCancel(status));
        }
    }

    [Fact]
    public void A_booking_without_a_van_has_a_fallback_name()
    {
        var booking = new BookingView(new Reservation(), null);
        Assert.Equal("Van no longer available", booking.VanName);
    }

    [Fact]
    public void A_booking_with_a_van_uses_its_name()
    {
        var booking = new BookingView(new Reservation(), new Vehicle { Name = "Toyota Alphard" });
        Assert.Equal("Toyota Alphard", booking.VanName);
    }
}

public class BookingTimingTests
{
    private static readonly DateOnly Today = new(2026, 11, 21);

    [Fact]
    public void A_booking_starting_today_says_so() =>
        Assert.Equal("Starts today", BookingTiming.Upcoming(ReservationStatus.Confirmed, Today, Today));

    [Fact]
    public void A_booking_starting_tomorrow_says_so() =>
        Assert.Equal("Starts tomorrow", BookingTiming.Upcoming(ReservationStatus.Pending, Today.AddDays(1), Today));

    [Theory]
    [InlineData(2, "Starts in 2 days")]
    [InlineData(30, "Starts in 30 days")]
    public void Later_bookings_count_the_days(int days, string expected) =>
        Assert.Equal(expected, BookingTiming.Upcoming(ReservationStatus.Confirmed, Today.AddDays(days), Today));

    [Fact]
    public void A_booking_that_has_already_started_has_no_hint() =>
        Assert.Null(BookingTiming.Upcoming(ReservationStatus.Confirmed, Today.AddDays(-1), Today));

    [Theory]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    public void Finished_bookings_never_have_a_hint(ReservationStatus status) =>
        Assert.Null(BookingTiming.Upcoming(status, Today.AddDays(5), Today));
}

public class DateTextStampTests
{
    [Fact]
    public void A_moment_is_shown_in_philippine_time() =>
        // 07:45 UTC is 15:45 in Manila.
        Assert.Equal("21 Nov 2026, 3:45 PM (Philippine time)",
            DateText.Stamp(new DateTimeOffset(2026, 11, 21, 7, 45, 0, TimeSpan.Zero)));

    [Fact]
    public void Late_evening_utc_is_already_the_next_morning_in_the_philippines() =>
        Assert.Equal("22 Nov 2026, 1:00 AM (Philippine time)",
            DateText.Stamp(new DateTimeOffset(2026, 11, 21, 17, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void An_input_with_another_offset_is_converted() =>
        // 23:00 on 20 Nov in New York (-5) is 04:00 UTC on 21 Nov, which is 12:00 noon in Manila.
        Assert.Equal("21 Nov 2026, 12:00 PM (Philippine time)",
            DateText.Stamp(new DateTimeOffset(2026, 11, 20, 23, 0, 0, TimeSpan.FromHours(-5))));

    [Fact]
    public void The_stamp_ignores_the_browser_language()
    {
        var original = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
            Assert.Equal("21 Nov 2026, 3:45 PM (Philippine time)",
                DateText.Stamp(new DateTimeOffset(2026, 11, 21, 7, 45, 0, TimeSpan.Zero)));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = original;
        }
    }
}
