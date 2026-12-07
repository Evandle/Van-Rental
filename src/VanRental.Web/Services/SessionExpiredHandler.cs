using Microsoft.AspNetCore.Components;
using VanRental.Web.Helpers;

namespace VanRental.Web.Services;

public interface ISessionExpiredHandler
{
    /// <summary>Signs the user out locally and sends them to sign-in with a notice, remembering where they were.</summary>
    Task HandleAsync();
}

public sealed class SessionExpiredHandler(IAuthService auth, NavigationManager nav) : ISessionExpiredHandler
{
    private int _handling;

    public async Task HandleAsync()
    {
        // Several calls can fail at once; only the first one should redirect.
        if (Interlocked.Exchange(ref _handling, 1) == 1) return;

        await auth.HandleSessionLostAsync();

        var path = "/" + nav.ToBaseRelativePath(nav.Uri);
        var onAuthPage = path.StartsWith("/signin", StringComparison.OrdinalIgnoreCase) ||
                         path.StartsWith("/signup", StringComparison.OrdinalIgnoreCase);
        if (onAuthPage)
        {
            Interlocked.Exchange(ref _handling, 0);   // already where we want them: no redirect loop
            return;
        }

        // forceLoad restarts the app from a clean, signed-out state.
        nav.NavigateTo($"signin?expired=1&returnUrl={Uri.EscapeDataString(SafeRedirect.Normalize(path))}", forceLoad: true);
    }
}
