namespace VanRental.Web.Helpers;

/// <summary>Stops a crafted ?returnUrl= from sending someone to another website after sign-in.</summary>
public static class SafeRedirect
{
    /// <summary>Returns the URL only if it is a path on this site (starts with a single "/"); otherwise the fallback.</summary>
    public static string Normalize(string? returnUrl, string fallback = "/")
    {
        if (string.IsNullOrWhiteSpace(returnUrl)) return fallback;

        var url = returnUrl.Trim();
        if (!url.StartsWith('/')) return fallback;                 // no scheme, no host
        if (url.StartsWith("//") || url.StartsWith("/\\")) return fallback;   // protocol-relative tricks
        if (url.Contains('\r') || url.Contains('\n')) return fallback;

        return url;
    }
}
