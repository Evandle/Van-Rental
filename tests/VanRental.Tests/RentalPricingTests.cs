using VanRental.Web.Helpers;
using Xunit;

namespace VanRental.Tests;

public class RentalPricingTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Theory]
    [InlineData(2026, 11, 1, 2026, 11, 1, 1)]    // same day
    [InlineData(2026, 11, 1, 2026, 11, 3, 3)]    // both days count
    [InlineData(2026, 10, 30, 2026, 11, 2, 4)]   // across a month end
    [InlineData(2028, 2, 28, 2028, 3, 1, 3)]     // leap year: 28, 29, 1
    [InlineData(2027, 2, 28, 2027, 3, 1, 2)]     // not a leap year: 28, 1
    public void Rental_days_count_both_ends(int sy, int sm, int sd, int ey, int em, int ed, int expected) =>
        Assert.Equal(expected, RentalPricing.RentalDays(D(sy, sm, sd), D(ey, em, ed)));

    [Fact]
    public void Total_is_days_times_the_daily_rate() =>
        Assert.Equal(6600.00m, RentalPricing.Total(3, 2200.00m));

    [Fact]
    public void Total_keeps_two_decimals() =>
        Assert.Equal(1234.50m, RentalPricing.Total(1, 1234.5m));

    [Fact]
    public void Total_rounds_halves_away_from_zero() =>
        Assert.Equal(1.01m, RentalPricing.Total(3, 0.335m));

    [Fact]
    public void A_valid_quote_has_days_rate_and_total()
    {
        var today = D(2026, 10, 29);
        var quote = RentalPricing.Quote(today, today.AddDays(2), 2200m, today);

        Assert.True(quote.IsValid);
        Assert.Null(quote.Error);
        Assert.Equal(3, quote.Days);
        Assert.Equal(2200m, quote.DailyRate);
        Assert.Equal(6600m, quote.Total);
    }

    [Fact]
    public void Starting_today_is_allowed()
    {
        var today = D(2026, 10, 29);
        Assert.True(RentalPricing.Quote(today, today, 1000m, today).IsValid);
    }

    [Fact]
    public void A_start_date_in_the_past_is_refused_with_the_database_sentence()
    {
        var today = D(2026, 10, 29);
        var quote = RentalPricing.Quote(today.AddDays(-1), today.AddDays(1), 1000m, today);

        Assert.False(quote.IsValid);
        Assert.Equal("The pick-up date cannot be in the past.", quote.Error);
    }

    [Fact]
    public void A_return_date_before_pick_up_is_refused_with_the_database_sentence()
    {
        var today = D(2026, 10, 29);
        var quote = RentalPricing.Quote(today.AddDays(5), today.AddDays(4), 1000m, today);

        Assert.False(quote.IsValid);
        Assert.Equal("The return date must be on or after the pick-up date.", quote.Error);
    }

    [Fact]
    public void The_return_date_rule_is_checked_before_the_past_date_rule()
    {
        var today = D(2026, 10, 29);
        var quote = RentalPricing.Quote(today.AddDays(-2), today.AddDays(-3), 1000m, today);

        Assert.Equal("The return date must be on or after the pick-up date.", quote.Error);
    }

    [Fact]
    public void Three_hundred_sixty_five_days_is_allowed_and_three_hundred_sixty_six_is_not()
    {
        var today = D(2026, 10, 29);
        Assert.True(RentalPricing.Quote(today, today.AddDays(364), 1000m, today).IsValid);

        var tooLong = RentalPricing.Quote(today, today.AddDays(365), 1000m, today);
        Assert.False(tooLong.IsValid);
        Assert.Equal("A rental can be at most 365 days.", tooLong.Error);
    }

    [Fact]
    public void A_zero_rate_is_refused() =>
        Assert.False(RentalPricing.Quote(D(2026, 11, 1), D(2026, 11, 2), 0m, D(2026, 10, 29)).IsValid);

    [Fact]
    public void Passing_the_minimum_date_as_today_skips_the_past_date_rule()
    {
        var quote = RentalPricing.Quote(D(2020, 1, 1), D(2020, 1, 3), 1000m, DateOnly.MinValue);
        Assert.True(quote.IsValid);
        Assert.Equal(3000m, quote.Total);
    }
}
