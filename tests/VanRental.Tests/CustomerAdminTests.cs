using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Xunit;

namespace VanRental.Tests;

public class CustomerRulesTests
{
    private static string[] Fields(CustomerDraft draft) =>
        CustomerRules.Validate(draft).Select(e => e.Field).ToArray();

    [Fact]
    public void A_good_customer_has_no_errors() =>
        Assert.Empty(CustomerRules.Validate(new CustomerDraft("Maria Santos", "0917 555 0111", "12 Mabini St.")));

    [Fact]
    public void Phone_and_address_are_optional() =>
        Assert.Empty(CustomerRules.Validate(new CustomerDraft("Maria Santos", null, null)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_name_is_refused(string? name)
    {
        var error = Assert.Single(CustomerRules.Validate(new CustomerDraft(name, null, null)));
        Assert.Equal("name", error.Field);
        Assert.Equal("Please enter the customer's name.", error.Message);
    }

    [Fact]
    public void The_name_must_be_two_to_one_hundred_twenty_characters()
    {
        Assert.Equal(new[] { "name" }, Fields(new CustomerDraft("A", null, null)));
        Assert.Empty(CustomerRules.Validate(new CustomerDraft("Al", null, null)));
        Assert.Empty(CustomerRules.Validate(new CustomerDraft(new string('a', 120), null, null)));
        Assert.Equal(new[] { "name" }, Fields(new CustomerDraft(new string('a', 121), null, null)));
    }

    [Fact]
    public void A_phone_that_is_given_must_look_like_a_phone_number()
    {
        Assert.Equal(new[] { "phone" }, Fields(new CustomerDraft("Maria", "call me", null)));
        Assert.Empty(CustomerRules.Validate(new CustomerDraft("Maria", "  ", null)));   // blank means none
    }

    [Fact]
    public void The_address_limit_is_three_hundred_characters()
    {
        Assert.Empty(CustomerRules.Validate(new CustomerDraft("Maria", null, new string('a', 300))));
        Assert.Equal(new[] { "address" }, Fields(new CustomerDraft("Maria", null, new string('a', 301))));
    }
}

public class CustomerAdminListTests
{
    private static readonly Guid MariaId = Guid.NewGuid();
    private static readonly Guid JuanId = Guid.NewGuid();
    private static readonly Guid NewId = Guid.NewGuid();

    private static Profile Prof(Guid id, string name, string email, string? phone = null) =>
        new() { Id = id, FullName = name, Email = email, Phone = phone, Role = UserRole.Customer };

    private static Reservation Res(Guid customer, ReservationStatus status, int startDay) =>
        new() { Id = Guid.NewGuid(), CustomerId = customer, Status = status, StartDate = new DateOnly(2026, 12, startDay), EndDate = new DateOnly(2026, 12, startDay + 1) };

    private static readonly Profile[] People =
    [
        Prof(JuanId, "Juan Dela Cruz", "juan.delacruz@example.com", "0918 555 0122"),
        Prof(MariaId, "Maria Santos", "maria.santos@example.com", "0917 555 0111"),
        Prof(NewId, "", "new.person@example.com"),
    ];

    private static readonly Reservation[] Bookings =
    [
        Res(MariaId, ReservationStatus.Pending, 5),
        Res(MariaId, ReservationStatus.Confirmed, 10),
        Res(MariaId, ReservationStatus.Completed, 1),
        Res(JuanId, ReservationStatus.Cancelled, 3),
    ];

    private static string[] Emails(IEnumerable<CustomerSummary> items) => items.Select(c => c.Profile.Email).ToArray();

    [Fact]
    public void Booking_counts_come_from_the_reservations()
    {
        var rows = CustomerAdminList.Build(People, Bookings);

        var maria = rows.Single(r => r.Profile.Id == MariaId);
        Assert.Equal(3, maria.Bookings);
        Assert.Equal(2, maria.ActiveBookings);                       // pending and confirmed
        Assert.Equal(new DateOnly(2026, 12, 10), maria.LastTripStart);

        var juan = rows.Single(r => r.Profile.Id == JuanId);
        Assert.Equal(1, juan.Bookings);
        Assert.Equal(0, juan.ActiveBookings);                        // cancelled is not active
    }

    [Fact]
    public void A_customer_with_no_bookings_has_zeros_and_no_last_trip()
    {
        var row = CustomerAdminList.Build(People, Bookings).Single(r => r.Profile.Id == NewId);

        Assert.Equal(0, row.Bookings);
        Assert.Equal(0, row.ActiveBookings);
        Assert.Null(row.LastTripStart);
    }

    [Fact]
    public void Reservations_of_people_not_in_the_list_are_ignored() =>
        Assert.Equal(0, CustomerAdminList.Build([People[0]], [Res(Guid.NewGuid(), ReservationStatus.Pending, 2)])[0].Bookings);

    [Fact]
    public void The_list_is_a_to_z_by_name_with_nameless_accounts_placed_by_email()
    {
        var rows = CustomerAdminList.Build(People, Bookings);
        Assert.Equal(
            new[] { "juan.delacruz@example.com", "maria.santos@example.com", "new.person@example.com" },
            Emails(CustomerAdminList.Apply(rows, null)));
    }

    [Fact]
    public void Search_finds_by_name_ignoring_case()
    {
        var rows = CustomerAdminList.Build(People, Bookings);
        Assert.Equal(new[] { "maria.santos@example.com" }, Emails(CustomerAdminList.Apply(rows, "MARIA")));
    }

    [Fact]
    public void Search_finds_by_email_and_by_phone()
    {
        var rows = CustomerAdminList.Build(People, Bookings);
        Assert.Equal(new[] { "new.person@example.com" }, Emails(CustomerAdminList.Apply(rows, "new.person")));
        Assert.Equal(new[] { "juan.delacruz@example.com" }, Emails(CustomerAdminList.Apply(rows, "555 0122")));
    }

    [Fact]
    public void Search_words_must_all_match()
    {
        var rows = CustomerAdminList.Build(People, Bookings);
        Assert.Equal(new[] { "juan.delacruz@example.com" }, Emails(CustomerAdminList.Apply(rows, "juan example")));
        Assert.Empty(CustomerAdminList.Apply(rows, "juan maria"));
    }

    [Fact]
    public void A_customer_without_a_phone_does_not_break_the_search()
    {
        var rows = CustomerAdminList.Build(People, Bookings);
        Assert.Single(CustomerAdminList.Apply(rows, "0917"));
    }

    // ---- the numbers on a customer's page ----

    private static AdminBooking B(ReservationStatus status, decimal total) =>
        new(new Reservation { Status = status, TotalAmount = total }, null, null);

    [Fact]
    public void The_totals_count_all_bookings_finished_rentals_and_the_value_of_agreed_ones()
    {
        var totals = CustomerAdminList.Totals([
            B(ReservationStatus.Completed, 4000m),
            B(ReservationStatus.Confirmed, 6000m),
            B(ReservationStatus.Pending, 9000m),
            B(ReservationStatus.Cancelled, 2000m),
            B(ReservationStatus.Rejected, 1000m),
        ]);

        Assert.Equal(5, totals.Bookings);
        Assert.Equal(1, totals.Completed);
        Assert.Equal(10000m, totals.AgreedValue);   // confirmed + completed only
    }

    [Fact]
    public void The_totals_of_no_history_are_zero()
    {
        var totals = CustomerAdminList.Totals([]);
        Assert.Equal(new CustomerTotals(0, 0, 0m), totals);
    }
}
