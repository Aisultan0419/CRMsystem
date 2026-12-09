using CRMsystem.Models;
using CRMsystem.Repositories;

namespace CRMsystem.Services;

public sealed record EmployeesPage(
    IReadOnlyList<EmployeeAccount> Items, int Page, int PageSize, int TotalCount, int TotalPages);

public interface IEmployeeService
{
    Task<EmployeesPage> GetEmployeesAsync(
        Guid companyId, string? search, UserRole? role, int page, int pageSize,
        CancellationToken cancellationToken);
}

public sealed class EmployeeService(IUserRepository users) : IEmployeeService
{
    public async Task<EmployeesPage> GetEmployeesAsync(
        Guid companyId, string? search, UserRole? role, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var (items, totalCount) = await users.FindEmployeesAsync(
            companyId, search, role, page, pageSize, cancellationToken);
        var totalPages = (int)(((long)totalCount + pageSize - 1) / pageSize);
        return new EmployeesPage(items, page, pageSize, totalCount, totalPages);
    }
}
