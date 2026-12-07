using System.Globalization;
using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class MoneyFormatTests
{
    private readonly AppSettings _php = new();

    [Theory]
    [InlineData(1234.5, "₱1,234.50")]
    [InlineData(0, "₱0.00")]
    [InlineData(1000000, "₱1,000,000.00")]
    [InlineData(-50, "-₱50.00")]
    [InlineData(2200, "₱2,200.00")]
    public void Money_uses_the_peso_sign_commas_and_two_decimals(double amount, string expected) =>
        Assert.Equal(expected, MoneyFormat.Format((decimal)amount, _php));

    [Fact]
    public void The_symbol_comes_from_the_one_app_setting() =>
        Assert.Equal("$10.00", MoneyFormat.Format(10m, new AppSettings("USD", "$")));

    [Fact]
    public void The_defaults_are_philippine_pesos()
    {
        Assert.Equal("PHP", _php.CurrencyCode);
        Assert.Equal("₱", _php.CurrencySymbol);
    }

    [Fact]
    public void Formatting_ignores_the_browser_language()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
            Assert.Equal("₱1,234.50", MoneyFormat.Format(1234.5m, _php));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}

public class PhilippineTimeTests
{
    [Fact]
    public void Late_evening_utc_is_already_the_next_day_in_the_philippines() =>
        Assert.Equal(new DateOnly(2026, 10, 29),
            PhilippineTime.Today(new DateTimeOffset(2026, 10, 28, 16, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void One_second_before_midnight_in_manila_is_still_the_same_day() =>
        Assert.Equal(new DateOnly(2026, 10, 28),
            PhilippineTime.Today(new DateTimeOffset(2026, 10, 28, 15, 59, 59, TimeSpan.Zero)));

    [Fact]
    public void Midday_utc_is_the_same_day_in_the_philippines() =>
        Assert.Equal(new DateOnly(2026, 10, 28),
            PhilippineTime.Today(new DateTimeOffset(2026, 10, 28, 4, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void An_input_with_a_different_offset_is_converted_correctly()
    {
        // 01:00 on 29 Oct in Manila (+8) is 17:00 UTC on 28 Oct.
        var manila = new DateTimeOffset(2026, 10, 29, 1, 0, 0, TimeSpan.FromHours(8));
        Assert.Equal(new DateOnly(2026, 10, 29), PhilippineTime.Today(manila));

        // 23:00 on 28 Oct in New York (-4) is 03:00 UTC on 29 Oct, which is 11:00 on 29 Oct in Manila.
        var newYork = new DateTimeOffset(2026, 10, 28, 23, 0, 0, TimeSpan.FromHours(-4));
        Assert.Equal(new DateOnly(2026, 10, 29), PhilippineTime.Today(newYork));
    }
}
