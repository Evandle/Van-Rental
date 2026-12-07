namespace VanRental.Web.Models;

/// <summary>One row of the admin customer list.</summary>
public sealed record CustomerSummary(Profile Profile, int Bookings, int ActiveBookings, DateOnly? LastTripStart);

/// <summary>A customer with their rental history, for the admin detail page.</summary>
public sealed record CustomerDetailData(Profile Profile, IReadOnlyList<AdminBooking> History);
