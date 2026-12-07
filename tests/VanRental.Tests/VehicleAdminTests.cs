using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class VehicleRulesTests
{
    private static VehicleDraft Good(
        string? name = "Toyota HiAce", string? plate = "ABC 1234", int? seats = 12,
        string? description = "Roomy", string? image = "https://example.com/van.jpg",
        decimal? rate = 5000m, decimal? deposit = 6000m) =>
        new(name, plate, seats, TransmissionType.Automatic, FuelType.Diesel, description, image, rate, deposit, VehicleStatus.Available);

    private static string[] Fields(VehicleDraft draft) => VehicleRules.Validate(draft).Select(e => e.Field).ToArray();

    [Fact]
    public void A_good_van_has_no_errors() =>
        Assert.Empty(VehicleRules.Validate(Good()));

    [Fact]
    public void Description_and_photo_are_optional() =>
        Assert.Empty(VehicleRules.Validate(Good(description: null, image: null)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_name_is_refused(string? name)
    {
        var error = Assert.Single(VehicleRules.Validate(Good(name: name)));
        Assert.Equal("name", error.Field);
        Assert.Equal("Please enter the van's name.", error.Message);
    }

    [Fact]
    public void A_name_of_one_hundred_characters_is_fine_and_one_more_is_not()
    {
        Assert.Empty(VehicleRules.Validate(Good(name: new string('a', 100))));
        Assert.Equal(new[] { "name" }, Fields(Good(name: new string('a', 101))));
    }

    [Fact]
    public void Spaces_around_the_name_do_not_count()
    {
        Assert.Empty(VehicleRules.Validate(Good(name: "  " + new string('a', 100) + "  ")));
    }

    [Fact]
    public void A_blank_plate_is_refused_and_twenty_characters_is_the_limit()
    {
        Assert.Equal(new[] { "plate" }, Fields(Good(plate: " ")));
        Assert.Empty(VehicleRules.Validate(Good(plate: new string('A', 20))));
        Assert.Equal(new[] { "plate" }, Fields(Good(plate: new string('A', 21))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(31)]
    public void Seats_must_be_from_one_to_thirty(int? seats) =>
        Assert.Equal(new[] { "seats" }, Fields(Good(seats: seats)));

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    public void The_seat_limits_themselves_are_allowed(int seats) =>
        Assert.Empty(VehicleRules.Validate(Good(seats: seats)));

    [Theory]
    [InlineData(null, "Please enter the daily rate.")]
    [InlineData(0, "The daily rate must be more than 0.")]
    [InlineData(-5, "The daily rate must be more than 0.")]
    public void The_daily_rate_must_be_more_than_zero(double? rate, string message)
    {
        var error = Assert.Single(VehicleRules.Validate(Good(rate: (decimal?)rate)));
        Assert.Equal("rate", error.Field);
        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void A_deposit_of_zero_is_allowed_but_not_a_negative_one()
    {
        Assert.Empty(VehicleRules.Validate(Good(deposit: 0m)));

        var error = Assert.Single(VehicleRules.Validate(Good(deposit: -1m)));
        Assert.Equal("deposit", error.Field);
        Assert.Equal("The deposit cannot be negative.", error.Message);
    }

    [Fact]
    public void A_missing_deposit_is_refused()
    {
        var error = Assert.Single(VehicleRules.Validate(Good(deposit: null)));
        Assert.Equal("Please enter the deposit.", error.Message);
    }

    [Fact]
    public void Money_can_have_two_decimals_but_not_three()
    {
        Assert.Empty(VehicleRules.Validate(Good(rate: 2200.50m)));
        Assert.Equal(new[] { "rate" }, Fields(Good(rate: 2200.505m)));
    }

    [Fact]
    public void Money_has_a_ceiling_that_matches_the_database_column()
    {
        Assert.Empty(VehicleRules.Validate(Good(rate: 99_999_999.99m)));
        Assert.Equal(new[] { "rate" }, Fields(Good(rate: 100_000_000m)));
    }

    [Fact]
    public void The_description_limit_is_two_thousand_characters()
    {
        Assert.Empty(VehicleRules.Validate(Good(description: new string('d', 2000))));
        Assert.Equal(new[] { "description" }, Fields(Good(description: new string('d', 2001))));
    }

    [Theory]
    [InlineData("https://example.com/van.png", true)]
    [InlineData("http://example.com/van.png", true)]
    [InlineData("example.com/van.png", false)]
    [InlineData("ftp://example.com/van.png", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("not a web address", false)]
    public void The_photo_address_must_be_a_web_address(string url, bool valid)
    {
        var errors = VehicleRules.Validate(Good(image: url));
        Assert.Equal(valid, errors.Count == 0);
        if (!valid) Assert.Equal("image", errors[0].Field);
    }

    [Fact]
    public void A_photo_address_over_five_hundred_characters_is_refused()
    {
        var longUrl = "https://example.com/" + new string('a', 481);   // 501 characters
        Assert.Equal(new[] { "image" }, Fields(Good(image: longUrl)));
    }

    [Fact]
    public void Every_problem_is_reported_at_once()
    {
        var bad = new VehicleDraft("", "", 0, TransmissionType.Manual, FuelType.Diesel, null, "nope", 0m, -1m, VehicleStatus.Available);
        Assert.Equal(new[] { "name", "plate", "seats", "rate", "deposit", "image" },
            VehicleRules.Validate(bad).Select(e => e.Field).ToArray());
    }

    [Theory]
    [InlineData("  hello  ", "hello")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Cleaning_trims_and_turns_blank_into_null(string? input, string? expected) =>
        Assert.Equal(expected, VehicleRules.Clean(input));
}

public class VanAdminListTests
{
    private static Vehicle V(string name, string plate, VehicleStatus status) =>
        new() { Id = Guid.NewGuid(), Name = name, PlateNumber = plate, Status = status };

    private static readonly Vehicle[] Fleet =
    [
        V("Suzuki APV GLX", "NCB 4821", VehicleStatus.Available),
        V("Hyundai Staria", "DEA 7716", VehicleStatus.Maintenance),
        V("Toyota Alphard", "NGT 3350", VehicleStatus.Available),
        V("Mitsubishi L300", "ABL 8839", VehicleStatus.Archived),
        V("Hyundai Starex Gold", "VAC 2093", VehicleStatus.Available),
    ];

    private static string[] Names(IEnumerable<Vehicle> vans) => vans.Select(v => v.Name).ToArray();

    [Fact]
    public void Everything_is_listed_by_default_including_archived_vans() =>
        Assert.Equal(5, VanAdminList.Apply(Fleet, null, null).Count);

    [Fact]
    public void The_order_is_available_then_maintenance_then_archived_and_a_to_z_within_each() =>
        Assert.Equal(
            new[] { "Hyundai Starex Gold", "Suzuki APV GLX", "Toyota Alphard", "Hyundai Staria", "Mitsubishi L300" },
            Names(VanAdminList.Apply(Fleet, null, null)));

    [Theory]
    [InlineData(VehicleStatus.Available, 3)]
    [InlineData(VehicleStatus.Maintenance, 1)]
    [InlineData(VehicleStatus.Archived, 1)]
    public void A_status_filter_narrows_the_list(VehicleStatus status, int expected)
    {
        Assert.Equal(expected, VanAdminList.Apply(Fleet, status, null).Count);
        Assert.Equal(expected, VanAdminList.Count(Fleet, status));
    }

    [Fact]
    public void The_count_for_all_is_every_van() =>
        Assert.Equal(5, VanAdminList.Count(Fleet, null));

    [Fact]
    public void Search_finds_a_van_by_name_ignoring_case() =>
        Assert.Equal(new[] { "Hyundai Starex Gold", "Hyundai Staria" }, Names(VanAdminList.Apply(Fleet, null, "HYUNDAI")));

    [Fact]
    public void Search_finds_a_van_by_plate_number() =>
        Assert.Equal(new[] { "Toyota Alphard" }, Names(VanAdminList.Apply(Fleet, null, "ngt")));

    [Fact]
    public void Search_words_must_all_match_the_name_or_plate() =>
        Assert.Equal(new[] { "Hyundai Staria" }, Names(VanAdminList.Apply(Fleet, null, "hyundai dea")));

    [Fact]
    public void Status_and_search_combine() =>
        Assert.Equal(new[] { "Hyundai Starex Gold" }, Names(VanAdminList.Apply(Fleet, VehicleStatus.Available, "hyundai")));

    [Fact]
    public void A_search_with_no_match_gives_an_empty_list() =>
        Assert.Empty(VanAdminList.Apply(Fleet, null, "tricycle"));
}
