using System.ComponentModel.DataAnnotations;

namespace CRMsystem;

// Shared by every operation that sets a new password. Existing passwords still work at login.
public sealed class NewPasswordAttribute : ValidationAttribute
{
    private static readonly HashSet<string> CommonPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "password1234", "password12345", "password123456", "qwerty123456", "qwertyuiop123",
        "123456789012", "1234567890123", "12345678901234", "123456789012345", "1234567890123456",
        "changeme12345", "letmein123456", "administrator", "adminadminadmin"
    };

    public NewPasswordAttribute() => ErrorMessage = "Используйте пароль от 12 до 128 символов, без очевидных последовательностей и повторения одного символа.";

    public override bool IsValid(object? value) => value is string password
        && password.Length is >= 12 and <= 128 && !string.IsNullOrWhiteSpace(password)
        && !CommonPasswords.Contains(password) && password.Any(c => c != password[0]);
}
