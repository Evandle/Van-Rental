using VanRental.Web.Helpers;
using VanRental.Web.Models;
using Operator = Supabase.Postgrest.Constants.Operator;

namespace VanRental.Web.Services;

public interface ICustomerAdminService
{
    /// <summary>Every customer account with their booking counts.</summary>
    Task<IReadOnlyList<CustomerSummary>> GetAllAsync();

    /// <summary>One customer with their rental history, or null if they do not exist.</summary>
    Task<CustomerDetailData?> GetAsync(Guid id);

    /// <summary>Changes the customer's name, phone and address (the only profile columns an admin can edit).</summary>
    Task UpdateAsync(Guid id, CustomerDraft draft);
}

public sealed class CustomerAdminService(Supabase.Client client, IDbCall db) : ICustomerAdminService
{
    public async Task<IReadOnlyList<CustomerSummary>> GetAllAsync()
    {
        var customers = await db.ExecuteAsync<IReadOnlyList<Profile>>(async () =>
            (await client.From<Profile>()
                .Filter("role", Operator.Equals, UserRole.Customer.ToDb())
                .Get()).Models);

        var reservations = await db.ExecuteAsync<IReadOnlyList<Reservation>>(async () =>
            (await client.From<Reservation>().Get()).Models);

        return CustomerAdminList.Build(customers, reservations);
    }

    public async Task<CustomerDetailData?> GetAsync(Guid id)
    {
        var profile = await db.ExecuteAsync<Profile?>(async () =>
            (await client.From<Profile>()
                .Filter("id", Operator.Equals, id.ToString())
                .Get()).Models.FirstOrDefault());
        if (profile is null) return null;

        var reservations = await db.ExecuteAsync<IReadOnlyList<Reservation>>(async () =>
            (await client.From<Reservation>()
                .Filter("customer_id", Operator.Equals, id.ToString())
                .Get()).Models);

        var vans = (await db.ExecuteAsync<IReadOnlyList<Vehicle>>(async () =>
            (await client.From<Vehicle>().Get()).Models)).ToDictionary(v => v.Id);

        var history = reservations
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new AdminBooking(r, profile, vans.GetValueOrDefault(r.VehicleId)))
            .ToList();

        return new CustomerDetailData(profile, history);
    }

    public async Task UpdateAsync(Guid id, CustomerDraft draft)
    {
        var errors = CustomerRules.Validate(draft);
        if (errors.Count > 0)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.Validation, errors[0].Message));
        }

        var name = draft.FullName!.Trim();
        var phone = ContactRules.NormalizePhone(draft.Phone);
        var address = string.IsNullOrWhiteSpace(draft.Address) ? null : draft.Address.Trim();

        var rows = await db.ExecuteAsync<int>(async () =>
            (await client.From<Profile>()
                .Filter("id", Operator.Equals, id.ToString())
                .Set(x => x.FullName, name)
                .Set(x => x.Phone!, phone)
                .Set(x => x.Address!, address)
                .Update()).Models.Count);

        if (rows == 0)
        {
            throw new UserFacingException(new UserFacingError(DbErrorKind.NotFound,
                "Nothing was changed. The customer may not exist, or you may not have permission."));
        }
    }
}
