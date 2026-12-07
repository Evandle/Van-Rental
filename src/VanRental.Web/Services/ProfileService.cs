using VanRental.Web.Models;
using Operator = Supabase.Postgrest.Constants.Operator;

namespace VanRental.Web.Services;

public interface IProfileService
{
    /// <summary>The signed-in user's own profile, or null if nobody is signed in or no profile exists.</summary>
    Task<Profile?> GetMineAsync();
}

public sealed class ProfileService(Supabase.Client client, IDbCall db) : IProfileService
{
    public Task<Profile?> GetMineAsync()
    {
        var userId = client.Auth.CurrentUser?.Id;
        if (string.IsNullOrEmpty(userId))
        {
            return Task.FromResult<Profile?>(null);
        }

        return db.ExecuteAsync<Profile?>(async () =>
            (await client.From<Profile>()
                .Filter("id", Operator.Equals, userId)
                .Get()).Models.FirstOrDefault());
    }
}
