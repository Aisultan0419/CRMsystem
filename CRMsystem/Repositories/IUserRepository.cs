using System.Text.Json.Serialization;
using CRMsystem.Models;

namespace CRMsystem.Repositories;

public interface IUserRepository
{
    Task<bool> TryCreateAsync(User user, CancellationToken cancellationToken);

    Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    Task<(IReadOnlyList<EmployeeAccount> Items, int TotalCount)> FindEmployeesAsync(
        Guid companyId, UserRole[] managedRoles, string? search, UserRole? role, int page, int pageSize,
        CancellationToken cancellationToken);

    Task<bool> DeactivateEmployeeAsync(
        Guid companyId, Guid employeeId, UserRole[] managedRoles, CancellationToken cancellationToken);
}

public sealed record EmployeeAccount(
    Guid Id, string FullName, string Email,
    [property: JsonConverter(typeof(JsonStringEnumConverter<UserRole>))] UserRole Role,
    bool IsActive);
