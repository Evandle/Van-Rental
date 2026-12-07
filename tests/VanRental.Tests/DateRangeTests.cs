using VanRental.Web.Helpers;
using Xunit;

namespace VanRental.Tests;

public class DateRangeTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void A_single_day_counts_as_one_day() =>
        Assert.Equal(1, new DateRange(D(2026, 11, 1), D(2026, 11, 1)).Days);

    [Fact]
    public void Both_the_first_and_last_day_count() =>
        Assert.Equal(3, new DateRange(D(2026, 11, 1), D(2026, 11, 3)).Days);

    [Fact]
    public void A_range_with_the_end_before_the_start_is_not_valid()
    {
        Assert.False(new DateRange(D(2026, 11, 3), D(2026, 11, 1)).IsValid);
        Assert.True(new DateRange(D(2026, 11, 1), D(2026, 11, 1)).IsValid);
    }

    [Fact]
    public void Ranges_sharing_one_day_overlap_in_both_directions()
    {
        var a = new DateRange(D(2026, 11, 1), D(2026, 11, 3));
        var b = new DateRange(D(2026, 11, 3), D(2026, 11, 5));
        Assert.True(a.Overlaps(b));
        Assert.True(b.Overlaps(a));
    }

    [Fact]
    public void Back_to_back_ranges_do_not_overlap()
    {
        var a = new DateRange(D(2026, 11, 1), D(2026, 11, 3));
        var b = new DateRange(D(2026, 11, 4), D(2026, 11, 6));
        Assert.False(a.Overlaps(b));
        Assert.False(b.Overlaps(a));
    }

    [Fact]
    public void A_range_inside_another_overlaps()
    {
        var outer = new DateRange(D(2026, 11, 1), D(2026, 11, 30));
        var inner = new DateRange(D(2026, 11, 10), D(2026, 11, 12));
        Assert.True(outer.Overlaps(inner));
        Assert.True(inner.Overlaps(outer));
    }

    [Fact]
    public void Contains_includes_both_ends()
    {
        var range = new DateRange(D(2026, 11, 1), D(2026, 11, 3));
        Assert.True(range.Contains(D(2026, 11, 1)));
        Assert.True(range.Contains(D(2026, 11, 3)));
        Assert.False(range.Contains(D(2026, 10, 31)));
        Assert.False(range.Contains(D(2026, 11, 4)));
    }

    [Fact]
    public void Intersect_returns_the_shared_days()
    {
        var a = new DateRange(D(2026, 11, 1), D(2026, 11, 10));
        var b = new DateRange(D(2026, 11, 5), D(2026, 11, 20));
        Assert.Equal(new DateRange(D(2026, 11, 5), D(2026, 11, 10)), a.Intersect(b));
    }

    [Fact]
    public void Intersect_of_separate_ranges_is_null()
    {
        var a = new DateRange(D(2026, 11, 1), D(2026, 11, 3));
        var b = new DateRange(D(2026, 11, 4), D(2026, 11, 6));
        Assert.Null(a.Intersect(b));
    }
}
