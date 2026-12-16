using CRMsystem.Models;
using CRMsystem.ExternalServices;
using CRMsystem.Repositories;
using Microsoft.AspNetCore.Identity;

namespace CRMsystem.Services;

public sealed record EmployeesPage(
    IReadOnlyList<EmployeeAccount> Items, int Page, int PageSize, int TotalCount, int TotalPages);

public enum CreateEmployeeStatus { Created, Forbidden, DuplicateEmail }

public sealed record CreateEmployeeResult(CreateEmployeeStatus Status, EmployeeAccount? Employee = null);

public interface IEmployeeService
{
    Task<bool> ActivateEmployeeAsync(
        Guid companyId, UserRole callerRole, Guid employeeId, CancellationToken cancellationToken);

    Task<EmployeeUpdateStatus> UpdateEmployeeAsync(
        Guid companyId, UserRole callerRole, Guid employeeId, string fullName, string email,
        UserRole role, CancellationToken cancellationToken);

    Task<CreateEmployeeResult> CreateEmployeeAsync(
        Guid companyId, UserRole callerRole, string fullName, string email, string password, UserRole role,
        CancellationToken cancellationToken);

    Task<EmployeesPage> GetEmployeesAsync(
        Guid companyId, UserRole callerRole, string? search, UserRole? role, int page, int pageSize,
        CancellationToken cancellationToken);

    Task<bool> DeactivateEmployeeAsync(
        Guid companyId, UserRole callerRole, Guid employeeId, CancellationToken cancellationToken);
}

public sealed class EmployeeService(IUserRepository users, PasswordHasher<User> passwordHasher, Func<RequestPhotoStorage> storage) : IEmployeeService
{
    public Task<bool> ActivateEmployeeAsync(
        Guid companyId, UserRole callerRole, Guid employeeId, CancellationToken cancellationToken) =>
        users.ActivateEmployeeAsync(companyId, employeeId, GetManagedRoles(callerRole), cancellationToken);

    public Task<EmployeeUpdateStatus> UpdateEmployeeAsync(
        Guid companyId, UserRole callerRole, Guid employeeId, string fullName, string email,
        UserRole role, CancellationToken cancellationToken)
    {
        var managedRoles = GetManagedRoles(callerRole);
        if (companyId == Guid.Empty || !managedRoles.Contains(role))
            return Task.FromResult(EmployeeUpdateStatus.NotFound);
        return users.UpdateEmployeeAsync(companyId, employeeId, managedRoles, fullName, email, role, cancellationToken);
    }

    public async Task<CreateEmployeeResult> CreateEmployeeAsync(
        Guid companyId, UserRole callerRole, string fullName, string email, string password, UserRole role,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty || !GetManagedRoles(callerRole).Contains(role))
            return new(CreateEmployeeStatus.Forbidden);

        var user = new User
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            FullName = fullName,
            Email = email,
            Role = role,
            IsActive = true
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        if (!await users.TryCreateAsync(user, cancellationToken))
            return new(CreateEmployeeStatus.DuplicateEmail);

        return new(CreateEmployeeStatus.Created,
            new EmployeeAccount(user.Id, user.FullName, user.Email, user.Role, user.IsActive));
    }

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
        var expires = DateTimeOffset.UtcNow.AddMinutes(30);
        var pageItems = await Task.WhenAll(items.Select(async item => item.AvatarObjectKey is null ? item :
            item with { AvatarUrl = await storage().GetReadUrlAsync(item.AvatarObjectKey, expires) }));
        return new EmployeesPage(pageItems, page, pageSize, totalCount, totalPages);
    }

    private static UserRole[] GetManagedRoles(UserRole callerRole) => callerRole switch
    {
        UserRole.Owner => [UserRole.Manager, UserRole.ServiceAdvisor, UserRole.Technician],
        UserRole.Manager => [UserRole.ServiceAdvisor, UserRole.Technician],
        _ => []
    };
}
