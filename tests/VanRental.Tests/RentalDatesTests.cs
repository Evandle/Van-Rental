using VanRental.Web.Helpers;
using Xunit;

namespace VanRental.Tests;

public class RentalDatesTests
{
    private static readonly DateOnly Today = new(2026, 11, 21);

    [Fact]
    public void Good_dates_give_no_error() =>
        Assert.Null(RentalDates.Validate(Today, Today.AddDays(2), Today));

    [Fact]
    public void A_one_day_rental_starting_today_is_fine() =>
        Assert.Null(RentalDates.Validate(Today, Today, Today));

    [Fact]
    public void A_return_date_before_pick_up_uses_the_database_sentence() =>
        Assert.Equal("The return date must be on or after the pick-up date.",
            RentalDates.Validate(Today.AddDays(5), Today.AddDays(4), Today));

    [Fact]
    public void A_past_pick_up_uses_the_database_sentence() =>
        Assert.Equal("The pick-up date cannot be in the past.",
            RentalDates.Validate(Today.AddDays(-1), Today.AddDays(1), Today));

    [Fact]
    public void The_return_rule_comes_before_the_past_rule() =>
        Assert.Equal("The return date must be on or after the pick-up date.",
            RentalDates.Validate(Today.AddDays(-2), Today.AddDays(-3), Today));

    [Fact]
    public void Three_hundred_sixty_five_days_is_the_limit()
    {
        Assert.Null(RentalDates.Validate(Today, Today.AddDays(364), Today));
        Assert.Equal("A rental can be at most 365 days.",
            RentalDates.Validate(Today, Today.AddDays(365), Today));
    }

    [Fact]
    public void The_minimum_date_skips_the_past_rule() =>
        Assert.Null(RentalDates.Validate(new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 3), DateOnly.MinValue));

    [Fact]
    public void Quote_and_the_date_rules_agree()
    {
        // The price quote must refuse exactly what the date rules refuse, with the same sentence.
        var cases = new (DateOnly Start, DateOnly End)[]
        {
            (Today, Today.AddDays(2)),
            (Today.AddDays(5), Today.AddDays(4)),
            (Today.AddDays(-1), Today.AddDays(1)),
            (Today, Today.AddDays(365)),
        };

        foreach (var (start, end) in cases)
        {
            var rule = RentalDates.Validate(start, end, Today);
            var quote = RentalPricing.Quote(start, end, 1000m, Today);

            Assert.Equal(rule is null, quote.IsValid);
            Assert.Equal(rule, quote.Error);
        }
    }
}

public class RentalDatesCheckTests
{
    private static readonly DateOnly Today = new(2026, 11, 21);

    [Fact]
    public void Good_dates_have_no_problem() =>
        Assert.Null(RentalDates.Check(Today, Today.AddDays(2), Today));

    [Theory]
    [InlineData(-1, 1, "start")]     // past start
    [InlineData(5, 4, "end")]        // end before start
    [InlineData(0, 365, "end")]      // 366 days
    public void The_problem_names_the_field(int startOffset, int endOffset, string field)
    {
        var problem = RentalDates.Check(Today.AddDays(startOffset), Today.AddDays(endOffset), Today);
        Assert.Equal(field, problem?.Field);
    }

    [Fact]
    public void Validate_and_check_give_the_same_sentence()
    {
        var start = Today.AddDays(-3);
        var end = Today.AddDays(1);
        Assert.Equal(RentalDates.Check(start, end, Today)?.Message, RentalDates.Validate(start, end, Today));
    }
}

public class DateTextTests
{
    [Fact]
    public void A_short_date_has_the_weekday_day_month_and_year() =>
        Assert.Equal("Fri 20 Nov 2026", DateText.Short(new DateOnly(2026, 11, 20)));

    [Fact]
    public void A_range_names_both_ends() =>
        Assert.Equal("Fri 20 Nov 2026 to Sun 22 Nov 2026",
            DateText.Range(new DateRange(new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 22))));

    [Fact]
    public void A_one_day_range_shows_a_single_date() =>
        Assert.Equal("Fri 20 Nov 2026",
            DateText.Range(new DateRange(new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 20))));

    [Theory]
    [InlineData(1, "1 day")]
    [InlineData(2, "2 days")]
    [InlineData(30, "30 days")]
    public void Day_counts(int days, string expected) =>
        Assert.Equal(expected, DateText.Days(days));

    [Fact]
    public void Dates_ignore_the_browser_language()
    {
        var original = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
            Assert.Equal("Fri 20 Nov 2026", DateText.Short(new DateOnly(2026, 11, 20)));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = original;
        }
    }
}
