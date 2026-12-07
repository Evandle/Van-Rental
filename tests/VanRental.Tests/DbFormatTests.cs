using System.Globalization;
using System.Text.Json;
using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class DbFormatTests
{
    [Fact]
    public void Dates_are_year_month_day() =>
        Assert.Equal("2026-11-01", new DateOnly(2026, 11, 1).ToDb());

    [Theory]
    [InlineData(1234.5, "1234.50")]
    [InlineData(0, "0.00")]
    [InlineData(-5, "-5.00")]
    [InlineData(2200, "2200.00")]
    public void Money_always_has_a_dot_and_two_decimals(double amount, string expected) =>
        Assert.Equal(expected, ((decimal)amount).ToDb());

    [Fact]
    public void Formatting_ignores_the_browser_language()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
            Assert.Equal("1234.50", 1234.5m.ToDb());
            Assert.Equal("2026-11-01", new DateOnly(2026, 11, 1).ToDb());
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Every_enum_maps_to_exactly_the_postgres_labels()
    {
        AssertLabels<UserRole>("customer", "admin");
        AssertLabels<VehicleStatus>("available", "maintenance", "archived");
        AssertLabels<TransmissionType>("manual", "automatic");
        AssertLabels<FuelType>("gasoline", "diesel", "hybrid", "electric");
        AssertLabels<ReservationStatus>("pending", "confirmed", "completed", "cancelled", "rejected");
        AssertLabels<PaymentKind>("deposit", "rental_payment", "refund");
        AssertLabels<PaymentMethod>("cash", "bank_transfer", "e_wallet", "other");
        AssertLabels<PaymentStatus>("recorded", "voided");
    }

    [Fact]
    public void Labels_with_underscores_are_written_as_the_database_expects()
    {
        Assert.Equal("rental_payment", PaymentKind.RentalPayment.ToDb());
        Assert.Equal("bank_transfer", PaymentMethod.BankTransfer.ToDb());
        Assert.Equal("e_wallet", PaymentMethod.EWallet.ToDb());
    }

    [Fact]
    public void Enums_are_written_as_their_database_labels_in_json()
    {
        Assert.Equal("\"rental_payment\"", JsonSerializer.Serialize(PaymentKind.RentalPayment));
        Assert.Equal("\"e_wallet\"", JsonSerializer.Serialize(PaymentMethod.EWallet));
        Assert.Equal("\"pending\"", JsonSerializer.Serialize(ReservationStatus.Pending));
    }

    [Fact]
    public void Database_labels_are_read_back_into_the_enums()
    {
        Assert.Equal(PaymentMethod.BankTransfer, JsonSerializer.Deserialize<PaymentMethod>("\"bank_transfer\""));
        Assert.Equal(VehicleStatus.Maintenance, JsonSerializer.Deserialize<VehicleStatus>("\"maintenance\""));
        Assert.Equal(TransmissionType.Automatic, JsonSerializer.Deserialize<TransmissionType>("\"automatic\""));
    }

    [Fact]
    public void An_unknown_label_is_refused_not_silently_mapped()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ReservationStatus>("\"on_hold\""));
    }

    private static void AssertLabels<TEnum>(params string[] expected) where TEnum : struct, Enum
    {
        var labels = Enum.GetValues<TEnum>().Select(v => v.ToDb()).ToArray();
        Assert.Equal(expected, labels);
    }
}
