using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class AvailabilitySearchTests
{
    private static Vehicle Van(string name, decimal rate, VehicleStatus status = VehicleStatus.Available) =>
        new() { Id = Guid.NewGuid(), Name = name, DailyRate = rate, Status = status, Seats = 8 };

    private readonly Vehicle _apv = Van("Suzuki APV GLX", 2200);
    private readonly Vehicle _starex = Van("Hyundai Starex Gold", 3200);
    private readonly Vehicle _staria = Van("Hyundai Staria", 6500, VehicleStatus.Maintenance);
    private readonly Vehicle _alphard = Van("Toyota Alphard", 8500);

    private static readonly DateRange ThreeDays = new(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3));

    private IReadOnlyList<Vehicle> Catalog => [_apv, _starex, _staria, _alphard];

    private static IReadOnlySet<Guid> Ids(params Vehicle[] vans) => vans.Select(v => v.Id).ToHashSet();

    private static string[] Names(AvailabilityResult result) => result.Available.Select(a => a.Van.Name).ToArray();

    // ---- Build ----

    [Fact]
    public void Only_the_vans_the_database_says_are_free_are_listed()
    {
        var result = AvailabilitySearch.Build(Catalog, Ids(_apv, _alphard), ThreeDays);
        Assert.Equal(new[] { "Suzuki APV GLX", "Toyota Alphard" }, Names(result));
    }

    [Fact]
    public void Each_van_gets_days_times_its_rate()
    {
        var result = AvailabilitySearch.Build(Catalog, Ids(_apv, _starex, _alphard), ThreeDays);

        Assert.Equal(3, result.Days);
        Assert.Equal(new[] { 6600m, 9600m, 25500m }, result.Available.Select(a => a.Total).ToArray());
        Assert.All(result.Available, a => Assert.Equal(3, a.Days));
    }

    [Fact]
    public void A_single_day_costs_exactly_one_daily_rate()
    {
        var day = new DateRange(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1));
        var result = AvailabilitySearch.Build(Catalog, Ids(_starex), day);

        Assert.Equal(1, result.Days);
        Assert.Equal(3200m, result.Available.Single().Total);
    }

    [Fact]
    public void The_unavailable_count_is_the_other_listed_vans()
    {
        var result = AvailabilitySearch.Build(Catalog, Ids(_apv), ThreeDays);
        Assert.Equal(3, result.UnavailableCount);
    }

    [Fact]
    public void A_van_in_maintenance_is_never_free_even_if_its_id_is_in_the_answer()
    {
        var result = AvailabilitySearch.Build(Catalog, Ids(_apv, _staria), ThreeDays);

        Assert.DoesNotContain("Hyundai Staria", Names(result));
        Assert.Equal(3, result.UnavailableCount);
    }

    [Fact]
    public void An_archived_van_is_not_counted_at_all()
    {
        var archived = Van("Mitsubishi L300", 3500, VehicleStatus.Archived);
        var result = AvailabilitySearch.Build([_apv, archived], Ids(_apv, archived), ThreeDays);

        Assert.Equal(new[] { "Suzuki APV GLX" }, Names(result));
        Assert.Equal(0, result.UnavailableCount);
    }

    [Fact]
    public void The_catalog_order_is_kept()
    {
        var result = AvailabilitySearch.Build(Catalog, Ids(_alphard, _apv, _starex), ThreeDays);
        Assert.Equal(new[] { "Suzuki APV GLX", "Hyundai Starex Gold", "Toyota Alphard" }, Names(result));
    }

    [Fact]
    public void No_free_vans_gives_an_empty_list_and_everything_unavailable()
    {
        var result = AvailabilitySearch.Build(Catalog, Ids(), ThreeDays);

        Assert.Empty(result.Available);
        Assert.Equal(4, result.UnavailableCount);
    }

    [Fact]
    public void Ids_that_are_not_in_the_catalog_are_ignored()
    {
        var result = AvailabilitySearch.Build(Catalog, new HashSet<Guid> { Guid.NewGuid(), _apv.Id }, ThreeDays);
        Assert.Equal(new[] { "Suzuki APV GLX" }, Names(result));
    }

    [Fact]
    public void The_result_remembers_the_range()
    {
        var result = AvailabilitySearch.Build(Catalog, Ids(_apv), ThreeDays);
        Assert.Equal(ThreeDays, result.Range);
    }

    // ---- ParseIds ----

    [Fact]
    public void Ids_are_read_from_a_list_of_van_objects()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var json = $$"""[{"id":"{{a}}","name":"One","daily_rate":2200},{"id":"{{b}}","name":"Two"}]""";

        var ids = AvailabilitySearch.ParseIds(json);

        Assert.Equal(2, ids.Count);
        Assert.Contains(a, ids);
        Assert.Contains(b, ids);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[]")]
    public void An_empty_answer_means_no_vans(string? json) =>
        Assert.Empty(AvailabilitySearch.ParseIds(json));

    [Fact]
    public void Items_without_a_usable_id_are_skipped()
    {
        var good = Guid.NewGuid();
        var json = $$"""[{"name":"no id"},{"id":123},{"id":"not-a-guid"},"text",{"id":"{{good}}"}]""";

        var ids = AvailabilitySearch.ParseIds(json);

        Assert.Single(ids);
        Assert.Contains(good, ids);
    }

    [Fact]
    public void The_same_id_twice_counts_once()
    {
        var id = Guid.NewGuid();
        Assert.Single(AvailabilitySearch.ParseIds($$"""[{"id":"{{id}}"},{"id":"{{id}}"}]"""));
    }

    [Theory]
    [InlineData("{\"id\":\"x\"}")]   // an object, not a list
    [InlineData("not json at all")]
    [InlineData("[{\"id\":")]        // cut off
    public void An_answer_that_is_not_a_list_is_an_error_not_an_empty_result(string json) =>
        Assert.Throws<FormatException>(() => AvailabilitySearch.ParseIds(json));
}
