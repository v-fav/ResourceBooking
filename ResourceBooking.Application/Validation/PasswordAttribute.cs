using System.ComponentModel.DataAnnotations;

namespace ResourceBooking.Application.Validation;

public sealed class PasswordAttribute : ValidationAttribute
{
    public PasswordAttribute() : base("Password must contain 8 to 72 ASCII letters/digits, including uppercase, lowercase and a digit.") { }

    public override bool IsValid(object? value) => value is string password &&
        password.Length is >= 8 and <= 72 && password.All(char.IsAsciiLetterOrDigit) &&
        password.Any(char.IsAsciiLetterUpper) && password.Any(char.IsAsciiLetterLower) &&
        password.Any(char.IsAsciiDigit);
}
