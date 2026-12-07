using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class ContactRulesTests
{
    [Theory]
    [InlineData("0917 555 0111")]
    [InlineData("+63 917 555 0111")]
    [InlineData("(02) 8123-4567")]
    [InlineData("1234567")]                              // 7 characters, the shortest allowed
    [InlineData("  0917 555 0111  ")]                    // spaces at the ends are ignored
    public void Real_phone_numbers_are_accepted(string phone) =>
        Assert.True(ContactRules.IsValidPhone(phone));

    [Fact]
    public void Thirty_characters_is_the_longest_allowed()
    {
        Assert.True(ContactRules.IsValidPhone(new string('1', 30)));
        Assert.False(ContactRules.IsValidPhone(new string('1', 31)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456")]                               // too short
    [InlineData("0917-ABC-1234")]                        // letters
    [InlineData("call me")]
    [InlineData("0917 555 0111 ext 5")]
    public void Anything_else_is_refused(string? phone) =>
        Assert.False(ContactRules.IsValidPhone(phone));

    [Fact]
    public void Normalizing_trims_and_turns_blank_into_null()
    {
        Assert.Equal("0917 555 0111", ContactRules.NormalizePhone("  0917 555 0111 "));
        Assert.Null(ContactRules.NormalizePhone("   "));
        Assert.Null(ContactRules.NormalizePhone(null));
    }
}

public class ReservationRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 21);
    private const string GoodPhone = "0917 555 0111";

    private static IReadOnlyList<FieldError> Check(
        DateOnly? start, DateOnly? end, string? phone = GoodPhone, string? notes = null) =>
        ReservationRules.Validate(start, end, phone, notes, Today);

    private static string[] Fields(IReadOnlyList<FieldError> errors) => errors.Select(e => e.Field).ToArray();

    [Fact]
    public void A_good_request_has_no_errors() =>
        Assert.Empty(Check(Today.AddDays(5), Today.AddDays(7), notes: "Six passengers"));

    [Fact]
    public void Notes_are_optional() =>
        Assert.Empty(Check(Today, Today, notes: null));

    [Fact]
    public void Missing_dates_name_their_fields()
    {
        var errors = Check(null, null);
        Assert.Equal(new[] { "start", "end" }, Fields(errors));
        Assert.Equal("Please choose a pick-up date.", errors[0].Message);
        Assert.Equal("Please choose a return date.", errors[1].Message);
    }

    [Fact]
    public void One_missing_date_reports_only_that_one() =>
        Assert.Equal(new[] { "end" }, Fields(Check(Today, null)));

    [Fact]
    public void A_past_start_belongs_to_the_start_field()
    {
        var errors = Check(Today.AddDays(-1), Today.AddDays(1));
        var error = Assert.Single(errors);
        Assert.Equal("start", error.Field);
        Assert.Equal("The pick-up date cannot be in the past.", error.Message);
    }

    [Fact]
    public void An_end_before_the_start_belongs_to_the_end_field()
    {
        var error = Assert.Single(Check(Today.AddDays(5), Today.AddDays(4)));
        Assert.Equal("end", error.Field);
        Assert.Equal("The return date must be on or after the pick-up date.", error.Message);
    }

    [Fact]
    public void Too_long_a_rental_belongs_to_the_end_field()
    {
        var error = Assert.Single(Check(Today, Today.AddDays(365)));
        Assert.Equal("end", error.Field);
        Assert.Equal("A rental can be at most 365 days.", error.Message);
    }

    [Fact]
    public void A_blank_phone_asks_for_one()
    {
        var error = Assert.Single(Check(Today, Today, phone: "   "));
        Assert.Equal("phone", error.Field);
        Assert.Equal("Please enter a contact phone number.", error.Message);
    }

    [Fact]
    public void A_badly_formed_phone_explains_the_format()
    {
        var error = Assert.Single(Check(Today, Today, phone: "call me"));
        Assert.Equal("phone", error.Field);
        Assert.Equal(ContactRules.PhoneMessage, error.Message);
    }

    [Fact]
    public void One_thousand_characters_of_notes_is_allowed_and_one_more_is_not()
    {
        Assert.Empty(Check(Today, Today, notes: new string('a', 1000)));

        var error = Assert.Single(Check(Today, Today, notes: new string('a', 1001)));
        Assert.Equal("notes", error.Field);
    }

    [Fact]
    public void Spaces_around_the_notes_do_not_count_toward_the_limit() =>
        Assert.Empty(Check(Today, Today, notes: "  " + new string('a', 1000) + "  "));

    [Fact]
    public void Every_problem_is_reported_at_once()
    {
        var errors = Check(Today.AddDays(-1), Today.AddDays(1), phone: "", notes: new string('a', 1001));
        Assert.Equal(new[] { "start", "phone", "notes" }, Fields(errors));
    }

    [Fact]
    public void Normalized_notes_are_trimmed_or_null()
    {
        Assert.Equal("Hello", ReservationRules.NormalizeNotes("  Hello  "));
        Assert.Null(ReservationRules.NormalizeNotes("   "));
        Assert.Null(ReservationRules.NormalizeNotes(null));
    }
}

public class ReservationLookupTests
{
    private static readonly Guid VanA = Guid.NewGuid();
    private static readonly Guid VanB = Guid.NewGuid();
    private static readonly DateOnly Start = new(2026, 12, 1);
    private static readonly DateOnly End = new(2026, 12, 3);

    private static Reservation R(Guid van, DateOnly start, DateOnly end, DateTimeOffset created) =>
        new() { Id = Guid.NewGuid(), VehicleId = van, StartDate = start, EndDate = end, CreatedAt = created };

    [Fact]
    public void The_newest_matching_reservation_is_found()
    {
        var older = R(VanA, Start, End, new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero));
        var newer = R(VanA, Start, End, new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero));

        Assert.Same(newer, ReservationLookup.FindNewest([older, newer], VanA, Start, End));
    }

    [Fact]
    public void Other_vans_and_other_dates_are_ignored()
    {
        var created = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
        var otherVan = R(VanB, Start, End, created.AddDays(5));
        var otherDates = R(VanA, Start, End.AddDays(1), created.AddDays(5));
        var match = R(VanA, Start, End, created);

        Assert.Same(match, ReservationLookup.FindNewest([otherVan, otherDates, match], VanA, Start, End));
    }

    [Fact]
    public void No_match_gives_null()
    {
        var other = R(VanB, Start, End, DateTimeOffset.UtcNow);
        Assert.Null(ReservationLookup.FindNewest([other], VanA, Start, End));
        Assert.Null(ReservationLookup.FindNewest([], VanA, Start, End));
    }
}

public class BookingReferenceTests
{
    [Fact]
    public void The_reference_is_the_first_eight_characters_in_capitals() =>
        Assert.Equal("3F2A9C1B", BookingReference.Of(Guid.Parse("3f2a9c1b-0000-4000-8000-000000000000")));

    [Fact]
    public void The_same_booking_always_gives_the_same_reference()
    {
        var id = Guid.NewGuid();
        Assert.Equal(BookingReference.Of(id), BookingReference.Of(id));
    }

    [Fact]
    public void A_reference_is_eight_letters_or_digits()
    {
        var reference = BookingReference.Of(Guid.NewGuid());
        Assert.Equal(8, reference.Length);
        Assert.Matches("^[0-9A-F]{8}$", reference);
    }
}
