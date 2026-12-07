using System.ComponentModel.DataAnnotations;

namespace VanRental.Web.Models;

public sealed class SignUpForm
{
    [Required(ErrorMessage = "Please enter your full name.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Your name must be 2 to 120 characters.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your mobile number.")]
    [RegularExpression(@"^[0-9+()\-\s]{7,30}$", ErrorMessage = "Use digits, spaces, + ( ) or -, 7 to 30 characters.")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your email.")]
    [EmailAddress(ErrorMessage = "That does not look like an email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please choose a password.")]
    [StringLength(72, MinimumLength = 8, ErrorMessage = "Your password must be 8 to 72 characters.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please repeat your password.")]
    [Compare(nameof(Password), ErrorMessage = "The two passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
