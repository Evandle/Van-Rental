using VanRental.Web.Models;

namespace VanRental.Web.Helpers;

/// <summary>What an admin typed when editing a customer. Only these three profile columns can be changed.</summary>
public sealed record CustomerDraft(string? FullName, string? Phone, string? Address);

/// <summary>Rules for editing a customer, mirroring the database limits. Field names: name, phone, address.</summary>
public static class CustomerRules
{
    public const int MinName = 2;
    public const int MaxName = 120;
    public const int MaxAddress = 300;

    public static IReadOnlyList<FieldError> Validate(CustomerDraft draft)
    {
        var errors = new List<FieldError>();

        var name = draft.FullName?.Trim();
        if (string.IsNullOrEmpty(name)) errors.Add(new("name", "Please enter the customer's name."));
        else if (name.Length < MinName || name.Length > MaxName)
            errors.Add(new("name", $"The name must be {MinName} to {MaxName} characters."));

        if (ContactRules.NormalizePhone(draft.Phone) is not null && !ContactRules.IsValidPhone(draft.Phone))
            errors.Add(new("phone", ContactRules.PhoneMessage));

        if (draft.Address?.Trim() is { Length: > MaxAddress })
            errors.Add(new("address", $"The address can be at most {MaxAddress} characters."));

        return errors;
    }
}

/// <summary>Builds the customer list and the numbers on a customer's page. Pure logic.</summary>
public static class CustomerAdminList
{
    public static IReadOnlyList<CustomerSummary> Build(IEnumerable<Profile> customers, IEnumerable<Reservation> reservations)
    {
        var byCustomer = reservations.ToLookup(r => r.CustomerId);

        return customers.Select(c =>
        {
            var mine = byCustomer[c.Id].ToList();
            return new CustomerSummary(
                c,
                Bookings: mine.Count,
                ActiveBookings: mine.Count(r => BookingList.IsActive(r.Status)),
                LastTripStart: mine.Count == 0 ? null : mine.Max(r => r.StartDate));
        }).ToList();
    }

    /// <summary>Customers matching the search words (name, email or phone), A to Z.</summary>
    public static IReadOnlyList<CustomerSummary> Apply(IEnumerable<CustomerSummary> items, string? search)
    {
        var terms = string.IsNullOrWhiteSpace(search)
            ? []
            : search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return items
            .Where(c => terms.All(t =>
                c.Profile.FullName.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                c.Profile.Email.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                (c.Profile.Phone ?? string.Empty).Contains(t, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(c => string.IsNullOrWhiteSpace(c.Profile.FullName) ? c.Profile.Email : c.Profile.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>The numbers on a customer's page: all bookings, finished rentals, and the value of bookings that were agreed (confirmed or completed).</summary>
    public static CustomerTotals Totals(IEnumerable<AdminBooking> history)
    {
        var list = history.ToList();
        return new CustomerTotals(
            Bookings: list.Count,
            Completed: list.Count(b => b.Reservation.Status == ReservationStatus.Completed),
            AgreedValue: list.Where(b => AvailabilityRules.Blocks(b.Reservation.Status)).Sum(b => b.Reservation.TotalAmount));
    }
}

public sealed record CustomerTotals(int Bookings, int Completed, decimal AgreedValue);
