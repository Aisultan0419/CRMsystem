using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed class UserRepository(CRMsystemDbContext dbContext) : IUserRepository
{
    public Task<List<User>> FindActiveByEmailAsync(string email, CancellationToken cancellationToken) =>
        dbContext.Users.AsNoTracking()
            .Where(user => user.Email == email && user.IsActive)
            .ToListAsync(cancellationToken);

    public async Task<bool> DeactivateEmployeeAsync(
        Guid companyId, Guid employeeId, UserRole[] managedRoles, CancellationToken cancellationToken) =>
        await dbContext.Users
            .Where(user => user.CompanyId == companyId && user.Id == employeeId
                && managedRoles.Contains(user.Role) && user.IsActive)
            .ExecuteUpdateAsync(update => update.SetProperty(user => user.IsActive, false), cancellationToken) == 1;

    public async Task<(IReadOnlyList<EmployeeAccount> Items, int TotalCount)> FindEmployeesAsync(
        Guid companyId, UserRole[] managedRoles, string? search, UserRole? role, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Users.AsNoTracking()
            .Where(user => user.CompanyId == companyId && managedRoles.Contains(user.Role));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var escaped = search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = $"%{escaped}%";
            query = query.Where(user => EF.Functions.ILike(user.FullName, pattern, "\\")
                || EF.Functions.ILike(user.Email, pattern, "\\"));
        }

        if (role is not null)
            query = query.Where(user => user.Role == role);

        var totalCount = await query.CountAsync(cancellationToken);
        if ((long)(page - 1) * pageSize >= totalCount)
            return ([], totalCount);

        var items = await query.OrderBy(user => user.FullName).ThenBy(user => user.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(user => new EmployeeAccount(user.Id, user.FullName, user.Email, user.Role, user.IsActive))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
