using VanRental.Web.Helpers;
using Xunit;

namespace VanRental.Tests;

public class DbErrorMessagesTests
{
    private static string Json(string code, string message) =>
        $$"""{"code":"{{code}}","details":null,"hint":null,"message":"{{message}}"}""";

    [Fact]
    public void Our_own_rules_show_their_own_plain_sentence()
    {
        var error = DbErrorMessages.Classify(Json("P0001", "The pick-up date cannot be in the past."));

        Assert.Equal(DbErrorKind.Validation, error.Kind);
        Assert.Equal("The pick-up date cannot be in the past.", error.Message);
        Assert.Equal("P0001", error.Code);
    }

    [Theory]
    [InlineData("23P01", DbErrorKind.Conflict, "Those dates are already booked for this van.")]
    [InlineData("23505", DbErrorKind.Conflict, "Something with the same details already exists.")]
    [InlineData("42501", DbErrorKind.Permission, "You do not have permission to do that.")]
    [InlineData("PGRST116", DbErrorKind.NotFound, "We could not find that record.")]
    [InlineData("22007", DbErrorKind.Validation, "One of the values is not valid. Please check what you entered.")]
    [InlineData("22P02", DbErrorKind.Validation, "One of the values is not valid. Please check what you entered.")]
    [InlineData("23502", DbErrorKind.Validation, "A required value is missing.")]
    [InlineData("23514", DbErrorKind.Validation, "One of the values is outside the allowed range.")]
    public void Known_database_codes_become_plain_sentences(string code, DbErrorKind kind, string message)
    {
        var error = DbErrorMessages.Classify(Json(code, "technical text the user should never see"));

        Assert.Equal(kind, error.Kind);
        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void Deleting_a_van_that_has_reservations_says_to_archive_it()
    {
        var error = DbErrorMessages.Classify(Json("23503", "violates foreign key constraint"));

        Assert.Equal(DbErrorKind.Conflict, error.Kind);
        Assert.Contains("archived instead", error.Message);
    }

    [Theory]
    [InlineData("PGRST301")]
    [InlineData("PGRST303")]
    public void Token_codes_mean_the_session_expired(string code) =>
        Assert.Equal(DbErrorKind.SessionExpired, DbErrorMessages.Classify(Json(code, "whatever")).Kind);

    [Theory]
    [InlineData("JWT expired")]
    [InlineData("invalid JWT: unable to parse")]
    [InlineData("Invalid Refresh Token: Already Used")]
    public void Token_text_means_the_session_expired(string text) =>
        Assert.Equal(DbErrorKind.SessionExpired, DbErrorMessages.Classify(text).Kind);

    [Fact]
    public void A_permission_error_is_not_mistaken_for_an_expired_session() =>
        Assert.Equal(DbErrorKind.Permission,
            DbErrorMessages.Classify(Json("42501", "permission denied for table payments")).Kind);

    [Fact]
    public void A_json_error_after_other_text_is_still_understood()
    {
        var error = DbErrorMessages.Classify("Request failed: " + Json("23P01", "conflicting key value"));
        Assert.Equal("23P01", error.Code);
        Assert.Equal(DbErrorKind.Conflict, error.Kind);
    }

    [Fact]
    public void A_cut_off_json_error_still_gives_the_code()
    {
        var error = DbErrorMessages.Classify("{\"code\":\"23505\",\"message\":\"duplicate key va");
        Assert.Equal("23505", error.Code);
        Assert.Equal(DbErrorKind.Conflict, error.Kind);
    }

    [Fact]
    public void A_network_exception_is_described_as_a_connection_problem()
    {
        var error = DbErrorMessages.Classify(new HttpRequestException("anything"));
        Assert.Equal(DbErrorKind.Network, error.Kind);
        Assert.Contains("could not reach the server", error.Message);
    }

    [Fact]
    public void Failed_to_fetch_text_is_a_network_problem() =>
        Assert.Equal(DbErrorKind.Network, DbErrorMessages.Classify(new Exception("TypeError: Failed to fetch")).Kind);

    [Fact]
    public void Too_many_requests() =>
        Assert.Equal(DbErrorKind.TooManyRequests, DbErrorMessages.Classify("429 Too Many Requests").Kind);

    [Fact]
    public void A_server_status_without_a_database_code_is_a_server_problem() =>
        Assert.Equal(DbErrorKind.Server, DbErrorMessages.Classify("Service Unavailable 503").Kind);

    [Fact]
    public void Anything_else_gets_the_generic_message()
    {
        var error = DbErrorMessages.Classify(new Exception("The cat sat on the keyboard."));
        Assert.Equal(DbErrorKind.Unknown, error.Kind);
        Assert.Equal(DbErrorMessages.GenericMessage, error.Message);
    }

    [Fact]
    public void An_already_described_error_passes_through_unchanged()
    {
        var original = new UserFacingError(DbErrorKind.Conflict, "Already described.", "23505");
        var error = DbErrorMessages.Classify(new UserFacingException(original));
        Assert.Equal(original, error);
    }
}

public class AuthErrorMessagesTests
{
    [Theory]
    [InlineData("Invalid login credentials", "The email or password is incorrect.")]
    [InlineData("invalid_credentials", "The email or password is incorrect.")]
    [InlineData("Email not confirmed", "Please confirm your email address first. Check your inbox for our message.")]
    [InlineData("User already registered", "An account with this email already exists. Try signing in instead.")]
    [InlineData("Password should be at least 6 characters", "That password is too weak. Use at least 8 characters with letters and numbers.")]
    [InlineData("email rate limit exceeded", "Too many attempts. Please wait a few minutes and try again.")]
    [InlineData("over_email_send_rate_limit", "Too many attempts. Please wait a few minutes and try again.")]
    [InlineData("Signups not allowed for this instance", "Sign-up is turned off right now.")]
    [InlineData("TypeError: Failed to fetch", "We could not reach the server. Check your internet connection and try again.")]
    [InlineData("something nobody expected", "Something went wrong. Please try again.")]
    public void Sign_in_and_sign_up_failures_become_plain_sentences(string raw, string expected) =>
        Assert.Equal(expected, AuthErrorMessages.Describe(new Exception(raw)));

    [Fact]
    public void A_network_exception_is_a_connection_message() =>
        Assert.Equal("We could not reach the server. Check your internet connection and try again.",
            AuthErrorMessages.Describe(new HttpRequestException("boom")));
}
