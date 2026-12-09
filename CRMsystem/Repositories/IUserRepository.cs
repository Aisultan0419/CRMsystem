using System.Text.Json.Serialization;
using CRMsystem.Models;

namespace CRMsystem.Repositories;

public interface IUserRepository
{
    Task<List<User>> FindActiveByEmailAsync(string email, CancellationToken cancellationToken);

    Task<(IReadOnlyList<EmployeeAccount> Items, int TotalCount)> FindEmployeesAsync(
        Guid companyId, string? search, UserRole? role, int page, int pageSize,
        CancellationToken cancellationToken);
}

public sealed record EmployeeAccount(
    Guid Id, string FullName, string Email,
    [property: JsonConverter(typeof(JsonStringEnumConverter<UserRole>))] UserRole Role,
    bool IsActive);
