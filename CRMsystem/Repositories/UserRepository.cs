using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CRMsystem.Repositories;

public sealed class UserRepository(CRMsystemDbContext dbContext) : IUserRepository
{
    public async Task<EmployeeUpdateStatus> UpdateEmployeeAsync(
        Guid companyId, Guid employeeId, UserRole[] managedRoles, string fullName, string email,
        UserRole role, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.AsNoTracking().SingleOrDefaultAsync(
            candidate => candidate.CompanyId == companyId && candidate.Id == employeeId
                && managedRoles.Contains(candidate.Role), cancellationToken);
        if (user is null)
            return EmployeeUpdateStatus.NotFound;

        email = email.Trim(' ');
        var normalizedEmail = email.ToLowerInvariant();
        var currentNormalizedEmail = user.Email.Trim(' ').ToLowerInvariant();
        if (normalizedEmail != currentNormalizedEmail && await dbContext.Users.AnyAsync(candidate => candidate.Id != employeeId
            && EF.Property<string>(candidate, "NormalizedEmail") == normalizedEmail, cancellationToken))
            return EmployeeUpdateStatus.DuplicateEmail;

        try
        {
            var count = await dbContext.Users.Where(u => u.CompanyId == companyId && u.Id == employeeId
                    && managedRoles.Contains(u.Role) && u.SessionVersion == user.SessionVersion)
                .ExecuteUpdateAsync(update => update.SetProperty(u => u.FullName, fullName)
                    .SetProperty(u => u.Email, email).SetProperty(u => u.Role, role)
                    .SetProperty(u => u.SessionVersion, u => u.SessionVersion + 1)
                    .SetProperty(u => u.ResetHash, (string?)null)
                    .SetProperty(u => u.ResetExpiresAt, (DateTime?)null)
                    .SetProperty(u => u.ResetAttempts, 0), cancellationToken);
            return count == 1 ? EmployeeUpdateStatus.Updated : EmployeeUpdateStatus.NotFound;
        }
        catch (PostgresException exception) when (exception is
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_Users_NormalizedEmail"
        })
        {
            return EmployeeUpdateStatus.DuplicateEmail;
        }
    }

    public async Task<bool> TryCreateAsync(User user, CancellationToken cancellationToken)
    {
        user.Email = user.Email.Trim(' ');
        var normalizedEmail = user.Email.ToLowerInvariant();
        if (await dbContext.Users.AnyAsync(
            existing => EF.Property<string>(existing, "NormalizedEmail") == normalizedEmail, cancellationToken))
            return false;

        dbContext.Users.Add(user);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_Users_NormalizedEmail"
        })
        {
            // The unique index also protects concurrent requests that passed the check above.
            dbContext.Entry(user).State = EntityState.Detached;
            return false;
        }
    }

    public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => EF.Property<string>(user, "NormalizedEmail") == email.Trim(' ').ToLowerInvariant(),
                cancellationToken);

    public async Task<bool> ActivateEmployeeAsync(
        Guid companyId, Guid employeeId, UserRole[] managedRoles, CancellationToken cancellationToken) =>
        await dbContext.Users
            .Where(user => user.CompanyId == companyId && user.Id == employeeId
                && managedRoles.Contains(user.Role) && !user.IsActive)
            .ExecuteUpdateAsync(update => update.SetProperty(user => user.IsActive, true), cancellationToken) == 1;

    public async Task<bool> DeactivateEmployeeAsync(
        Guid companyId, Guid employeeId, UserRole[] managedRoles, CancellationToken cancellationToken) =>
        await dbContext.Users
            .Where(user => user.CompanyId == companyId && user.Id == employeeId
                && managedRoles.Contains(user.Role) && user.IsActive)
            .ExecuteUpdateAsync(update => update.SetProperty(user => user.IsActive, false)
                .SetProperty(user => user.SessionVersion, user => user.SessionVersion + 1)
                .SetProperty(user => user.ResetHash, (string?)null)
                .SetProperty(user => user.ResetExpiresAt, (DateTime?)null)
                .SetProperty(user => user.ResetAttempts, 0), cancellationToken) == 1;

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
            .Select(user => new EmployeeAccount(user.Id, user.FullName, user.Email, user.Role, user.IsActive, null) { AvatarObjectKey = user.AvatarObjectKey })
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
