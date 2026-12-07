namespace VanRental.Web.Helpers;

/// <summary>An inclusive range of calendar days: the first and the last day both count.</summary>
public readonly record struct DateRange(DateOnly Start, DateOnly End)
{
    public bool IsValid => End >= Start;

    /// <summary>Days counting both ends: Start == End is 1 day. Zero or negative when the range is invalid.</summary>
    public int Days => End.DayNumber - Start.DayNumber + 1;

    public bool Contains(DateOnly day) => day >= Start && day <= End;

    /// <summary>True when the two ranges share at least one day. Back-to-back ranges (one ends, the next starts the following day) do not overlap.</summary>
    public bool Overlaps(DateRange other) => Start <= other.End && other.Start <= End;

    /// <summary>The days both ranges share, or null when they share none.</summary>
    public DateRange? Intersect(DateRange other)
    {
        var start = Start >= other.Start ? Start : other.Start;
        var end = End <= other.End ? End : other.End;
        return start <= end ? new DateRange(start, end) : null;
    }
}
