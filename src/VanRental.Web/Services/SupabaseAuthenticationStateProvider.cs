using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using VanRental.Web.Helpers;
using VanRental.Web.Models;

namespace VanRental.Web.Services;

/// <summary>
/// Tells Blazor who is signed in and what role they have. The user comes from the Supabase
/// session; the role is read from the profiles table (never from the token or user metadata).
/// This only drives navigation and page guards. Row Level Security is the real protection.
/// </summary>
public sealed class SupabaseAuthenticationStateProvider : AuthenticationStateProvider, IDisposable
{
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    private readonly IAuthService _auth;
    private readonly IProfileService _profiles;

    public SupabaseAuthenticationStateProvider(IAuthService auth, IProfileService profiles)
    {
        _auth = auth;
        _profiles = profiles;
        _auth.Changed += OnAuthChanged;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!_auth.IsSignedIn)
        {
            return Anonymous;
        }

        // Least privilege if the profile cannot be read: a customer, never an admin.
        var role = Roles.Customer;
        var name = _auth.CurrentEmail ?? "Signed-in user";

        try
        {
            var profile = await _profiles.GetMineAsync();
            if (profile is not null)
            {
                role = profile.Role == UserRole.Admin ? Roles.Admin : Roles.Customer;
                if (!string.IsNullOrWhiteSpace(profile.FullName))
                {
                    name = profile.FullName;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not read the profile to find the role ({ex.GetType().Name}). Treating the user as a customer.");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, name),
            new(ClaimTypes.Role, role),
        };
        if (!string.IsNullOrEmpty(_auth.CurrentEmail))
        {
            claims.Add(new Claim(ClaimTypes.Email, _auth.CurrentEmail));
        }
        if (!string.IsNullOrEmpty(_auth.CurrentUserId))
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, _auth.CurrentUserId));
        }

        return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "supabase")));
    }

    /// <summary>Re-reads the session and the role, for example after a profile read failed.</summary>
    public Task RefreshAsync()
    {
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
        return Task.CompletedTask;
    }

    private void OnAuthChanged() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());

    public void Dispose() => _auth.Changed -= OnAuthChanged;
}
