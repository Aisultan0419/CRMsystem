namespace CRMsystem.Models;

public class User
{
    public Guid Id { get; set; }

    public Guid CompanyId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public int SessionVersion { get; set; }
    public string? ResetHash { get; set; }
    public DateTime? ResetExpiresAt { get; set; }
    public int ResetAttempts { get; set; }

    public string? AvatarObjectKey { get; set; }

    public UserRole Role { get; set; }

    public bool IsActive { get; set; }
}
