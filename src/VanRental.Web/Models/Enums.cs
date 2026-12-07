using System.Text.Json.Serialization;

namespace VanRental.Web.Models;

// The ONE place where C# enums are tied to the Postgres enum labels.
// The Supabase SDK (version 8 and later) uses System.Text.Json. [JsonConverter] on each type makes every
// model that uses it read and write the database text (for example "rental_payment") instead of a number,
// and [JsonStringEnumMemberName] holds the exact database label.

[JsonConverter(typeof(JsonStringEnumConverter<UserRole>))]
public enum UserRole
{
    [JsonStringEnumMemberName("customer")] Customer,
    [JsonStringEnumMemberName("admin")] Admin,
}

[JsonConverter(typeof(JsonStringEnumConverter<VehicleStatus>))]
public enum VehicleStatus
{
    [JsonStringEnumMemberName("available")] Available,
    [JsonStringEnumMemberName("maintenance")] Maintenance,
    [JsonStringEnumMemberName("archived")] Archived,
}

[JsonConverter(typeof(JsonStringEnumConverter<TransmissionType>))]
public enum TransmissionType
{
    [JsonStringEnumMemberName("manual")] Manual,
    [JsonStringEnumMemberName("automatic")] Automatic,
}

[JsonConverter(typeof(JsonStringEnumConverter<FuelType>))]
public enum FuelType
{
    [JsonStringEnumMemberName("gasoline")] Gasoline,
    [JsonStringEnumMemberName("diesel")] Diesel,
    [JsonStringEnumMemberName("hybrid")] Hybrid,
    [JsonStringEnumMemberName("electric")] Electric,
}

[JsonConverter(typeof(JsonStringEnumConverter<ReservationStatus>))]
public enum ReservationStatus
{
    [JsonStringEnumMemberName("pending")] Pending,
    [JsonStringEnumMemberName("confirmed")] Confirmed,
    [JsonStringEnumMemberName("completed")] Completed,
    [JsonStringEnumMemberName("cancelled")] Cancelled,
    [JsonStringEnumMemberName("rejected")] Rejected,
}

[JsonConverter(typeof(JsonStringEnumConverter<PaymentKind>))]
public enum PaymentKind
{
    [JsonStringEnumMemberName("deposit")] Deposit,
    [JsonStringEnumMemberName("rental_payment")] RentalPayment,
    [JsonStringEnumMemberName("refund")] Refund,
}

[JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))]
public enum PaymentMethod
{
    [JsonStringEnumMemberName("cash")] Cash,
    [JsonStringEnumMemberName("bank_transfer")] BankTransfer,
    [JsonStringEnumMemberName("e_wallet")] EWallet,
    [JsonStringEnumMemberName("other")] Other,
}

[JsonConverter(typeof(JsonStringEnumConverter<PaymentStatus>))]
public enum PaymentStatus
{
    [JsonStringEnumMemberName("recorded")] Recorded,
    [JsonStringEnumMemberName("voided")] Voided,
}
