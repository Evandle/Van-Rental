using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class VanCatalogTests
{
    private static Vehicle Van(string name, int seats, TransmissionType transmission, decimal rate,
        VehicleStatus status = VehicleStatus.Available) =>
        new() { Name = name, Seats = seats, Transmission = transmission, DailyRate = rate, Status = status };

    // Mirrors the sample fleet in the database.
    private static readonly Vehicle[] Fleet =
    [
        Van("Suzuki APV GLX", 8, TransmissionType.Manual, 2200),
        Van("Hyundai Starex Gold", 9, TransmissionType.Automatic, 3200),
        Van("Hyundai Staria", 9, TransmissionType.Automatic, 6500, VehicleStatus.Maintenance),
        Van("Toyota Alphard", 7, TransmissionType.Automatic, 8500),
        Van("Toyota HiAce GL Grandia", 12, TransmissionType.Automatic, 5000),
        Van("Nissan NV350 Urvan Premium", 15, TransmissionType.Manual, 4000),
        Van("Toyota HiAce Commuter Deluxe", 15, TransmissionType.Manual, 4500),
        Van("Mitsubishi L300 FB Exceed", 16, TransmissionType.Manual, 3500, VehicleStatus.Archived),
    ];

    private static IReadOnlyList<Vehicle> Listed => VanCatalog.Visible(Fleet);

    private static string[] Names(IEnumerable<Vehicle> vans) => vans.Select(v => v.Name).ToArray();

    // ---- which vans are listed ----

    [Fact]
    public void Archived_vans_are_never_listed() =>
        Assert.DoesNotContain(Listed, v => v.Status == VehicleStatus.Archived);

    [Fact]
    public void Vans_in_maintenance_are_still_listed() =>
        Assert.Contains(Listed, v => v.Name == "Hyundai Staria");

    [Fact]
    public void Seven_of_the_eight_sample_vans_are_listed() =>
        Assert.Equal(7, Listed.Count);

    [Fact]
    public void The_list_is_cheapest_first() =>
        Assert.Equal(
            new[]
            {
                "Suzuki APV GLX", "Hyundai Starex Gold", "Nissan NV350 Urvan Premium",
                "Toyota HiAce Commuter Deluxe", "Toyota HiAce GL Grandia", "Hyundai Staria", "Toyota Alphard",
            },
            Names(Listed));

    [Fact]
    public void Equal_prices_are_ordered_by_name()
    {
        var vans = new[]
        {
            Van("Zeta", 8, TransmissionType.Manual, 1000),
            Van("alpha", 8, TransmissionType.Manual, 1000),
            Van("Beta", 8, TransmissionType.Manual, 1000),
        };
        Assert.Equal(new[] { "alpha", "Beta", "Zeta" }, Names(VanCatalog.Visible(vans)));
    }

    // ---- search ----

    [Fact]
    public void An_empty_filter_keeps_everything()
    {
        Assert.True(new VanFilter().IsEmpty);
        Assert.Equal(7, VanCatalog.Apply(Listed, new VanFilter()).Count);
    }

    [Fact]
    public void Search_ignores_upper_and_lower_case() =>
        Assert.Equal(new[] { "Hyundai Starex Gold" }, Names(VanCatalog.Apply(Listed, new VanFilter(SearchText: "STAREX"))));

    [Fact]
    public void Search_finds_a_word_anywhere_in_the_name() =>
        Assert.Equal(3, VanCatalog.Apply(Listed, new VanFilter(SearchText: "toyota")).Count);

    [Fact]
    public void Search_words_must_all_appear_in_any_order() =>
        Assert.Equal(new[] { "Toyota HiAce GL Grandia" },
            Names(VanCatalog.Apply(Listed, new VanFilter(SearchText: "grandia  toyota"))));

    [Fact]
    public void Search_ignores_spaces_at_the_ends() =>
        Assert.Single(VanCatalog.Apply(Listed, new VanFilter(SearchText: "  alphard  ")));

    [Fact]
    public void Search_with_no_match_returns_nothing() =>
        Assert.Empty(VanCatalog.Apply(Listed, new VanFilter(SearchText: "tricycle")));

    [Fact]
    public void A_search_of_only_spaces_counts_as_empty()
    {
        Assert.True(new VanFilter(SearchText: "   ").IsEmpty);
        Assert.Equal(7, VanCatalog.Apply(Listed, new VanFilter(SearchText: "   ")).Count);
    }

    // ---- seats, transmission, price ----

    [Fact]
    public void Minimum_seats_includes_the_boundary() =>
        Assert.Equal(
            new[] { "Nissan NV350 Urvan Premium", "Toyota HiAce Commuter Deluxe", "Toyota HiAce GL Grandia" },
            Names(VanCatalog.Apply(Listed, new VanFilter(MinSeats: 12))));

    [Fact]
    public void Transmission_filter_manual() =>
        Assert.Equal(3, VanCatalog.Apply(Listed, new VanFilter(Transmission: TransmissionType.Manual)).Count);

    [Fact]
    public void Transmission_filter_automatic() =>
        Assert.Equal(4, VanCatalog.Apply(Listed, new VanFilter(Transmission: TransmissionType.Automatic)).Count);

    [Fact]
    public void The_maximum_price_includes_the_boundary() =>
        Assert.Equal(4, VanCatalog.Apply(Listed, new VanFilter(MaxDailyRate: 4500)).Count);

    [Fact]
    public void The_minimum_price_includes_the_boundary() =>
        Assert.Equal(new[] { "Hyundai Staria", "Toyota Alphard" },
            Names(VanCatalog.Apply(Listed, new VanFilter(MinDailyRate: 6500))));

    [Fact]
    public void A_price_range_includes_both_ends() =>
        Assert.Equal(new[] { "Toyota HiAce Commuter Deluxe", "Toyota HiAce GL Grandia" },
            Names(VanCatalog.Apply(Listed, new VanFilter(MinDailyRate: 4500, MaxDailyRate: 5000))));

    [Fact]
    public void Filters_combine()
    {
        var result = VanCatalog.Apply(Listed,
            new VanFilter(Transmission: TransmissionType.Automatic, MaxDailyRate: 5000));
        Assert.Equal(new[] { "Hyundai Starex Gold", "Toyota HiAce GL Grandia" }, Names(result));
    }

    [Fact]
    public void Search_and_seats_combine() =>
        Assert.Equal(new[] { "Toyota HiAce Commuter Deluxe", "Toyota HiAce GL Grandia" },
            Names(VanCatalog.Apply(Listed, new VanFilter(SearchText: "hiace", MinSeats: 12))));

    [Fact]
    public void Conflicting_prices_match_nothing_and_are_detected()
    {
        var filter = new VanFilter(MinDailyRate: 9000, MaxDailyRate: 1000);
        Assert.True(filter.HasConflictingPrices);
        Assert.Empty(VanCatalog.Apply(Listed, filter));
    }

    [Fact]
    public void Equal_minimum_and_maximum_prices_are_not_a_conflict() =>
        Assert.False(new VanFilter(MinDailyRate: 3200, MaxDailyRate: 3200).HasConflictingPrices);

    [Fact]
    public void The_incoming_order_is_kept() =>
        Assert.Equal(new[] { "Suzuki APV GLX", "Hyundai Starex Gold" },
            Names(VanCatalog.Apply(Listed, new VanFilter(MaxDailyRate: 3200))));

    // ---- seat choices ----

    [Fact]
    public void Seat_choices_are_the_distinct_seat_counts_smallest_first() =>
        Assert.Equal(new[] { 7, 8, 9, 12, 15 }, VanCatalog.SeatChoices(Listed));
}

public class DisplayTextTests
{
    [Theory]
    [InlineData(TransmissionType.Manual, "Manual")]
    [InlineData(TransmissionType.Automatic, "Automatic")]
    public void Transmission_words(TransmissionType value, string expected) =>
        Assert.Equal(expected, VanRental.Web.Helpers.DisplayText.Of(value));

    [Theory]
    [InlineData(FuelType.Gasoline, "Gasoline")]
    [InlineData(FuelType.Diesel, "Diesel")]
    [InlineData(FuelType.Hybrid, "Hybrid")]
    [InlineData(FuelType.Electric, "Electric")]
    public void Fuel_words(FuelType value, string expected) =>
        Assert.Equal(expected, VanRental.Web.Helpers.DisplayText.Of(value));
}
