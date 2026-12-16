using System.Text.Json.Serialization;
using CRMsystem.Models;

namespace CRMsystem.Repositories;

public interface IUserRepository
{
    Task<bool> ActivateEmployeeAsync(
        Guid companyId, Guid employeeId, UserRole[] managedRoles, CancellationToken cancellationToken);

    Task<EmployeeUpdateStatus> UpdateEmployeeAsync(
        Guid companyId, Guid employeeId, UserRole[] managedRoles, string fullName, string email,
        UserRole role, CancellationToken cancellationToken);

    Task<bool> TryCreateAsync(User user, CancellationToken cancellationToken);

    Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    Task<(IReadOnlyList<EmployeeAccount> Items, int TotalCount)> FindEmployeesAsync(
        Guid companyId, UserRole[] managedRoles, string? search, UserRole? role, int page, int pageSize,
        CancellationToken cancellationToken);

    Task<bool> DeactivateEmployeeAsync(
        Guid companyId, Guid employeeId, UserRole[] managedRoles, CancellationToken cancellationToken);
}

public enum EmployeeUpdateStatus { Updated, NotFound, DuplicateEmail }

public sealed record EmployeeAccount(
    Guid Id, string FullName, string Email,
    [property: JsonConverter(typeof(JsonStringEnumConverter<UserRole>))] UserRole Role,
    bool IsActive, string? AvatarUrl = null)
{
    [JsonIgnore] public string? AvatarObjectKey { get; init; }
}
