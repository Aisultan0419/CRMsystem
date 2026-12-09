using CRMsystem.Models;
using CRMsystem.Repositories;

namespace CRMsystem.Services;

public sealed record EmployeesPage(
    IReadOnlyList<EmployeeAccount> Items, int Page, int PageSize, int TotalCount, int TotalPages);

public interface IEmployeeService
{
    Task<EmployeesPage> GetEmployeesAsync(
        Guid companyId, UserRole callerRole, string? search, UserRole? role, int page, int pageSize,
        CancellationToken cancellationToken);

    Task<bool> DeactivateEmployeeAsync(
        Guid companyId, UserRole callerRole, Guid employeeId, CancellationToken cancellationToken);
}

public sealed class EmployeeService(IUserRepository users) : IEmployeeService
{
    public Task<bool> DeactivateEmployeeAsync(
        Guid companyId, UserRole callerRole, Guid employeeId, CancellationToken cancellationToken) =>
        users.DeactivateEmployeeAsync(companyId, employeeId, GetManagedRoles(callerRole), cancellationToken);

    public async Task<EmployeesPage> GetEmployeesAsync(
        Guid companyId, UserRole callerRole, string? search, UserRole? role, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var (items, totalCount) = await users.FindEmployeesAsync(
            companyId, GetManagedRoles(callerRole), search, role, page, pageSize, cancellationToken);
        var totalPages = (int)(((long)totalCount + pageSize - 1) / pageSize);
        return new EmployeesPage(items, page, pageSize, totalCount, totalPages);
    }

    private static UserRole[] GetManagedRoles(UserRole callerRole) => callerRole switch
    {
        UserRole.Owner => [UserRole.Manager, UserRole.ServiceAdvisor, UserRole.Technician],
        UserRole.Manager => [UserRole.ServiceAdvisor, UserRole.Technician],
        _ => []
    };
}
