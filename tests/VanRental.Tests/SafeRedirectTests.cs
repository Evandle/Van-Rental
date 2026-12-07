using VanRental.Web.Helpers;
using Xunit;

namespace VanRental.Tests;

public class SafeRedirectTests
{
    [Theory]
    [InlineData("/account")]
    [InlineData("/admin")]
    [InlineData("/admin?tab=1")]
    [InlineData("/")]
    [InlineData("/reservations/42")]
    public void A_path_on_this_site_is_kept(string url) =>
        Assert.Equal(url, SafeRedirect.Normalize(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("account")]                       // no leading slash
    [InlineData("//evil.example")]                // protocol-relative
    [InlineData("/\\evil.example")]               // slash-backslash trick
    [InlineData("https://evil.example")]
    [InlineData("http://evil.example/path")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/ok\r\nSet-Cookie: x=1")]        // header-injection attempt
    public void Anything_else_falls_back_to_the_home_page(string? url) =>
        Assert.Equal("/", SafeRedirect.Normalize(url));

    [Fact]
    public void A_custom_fallback_is_used() =>
        Assert.Equal("/signin", SafeRedirect.Normalize("//evil.example", "/signin"));

    [Fact]
    public void Surrounding_spaces_are_trimmed() =>
        Assert.Equal("/account", SafeRedirect.Normalize("  /account  "));
}
