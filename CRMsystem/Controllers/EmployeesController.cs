using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CRMsystem.Models;
using CRMsystem.Repositories;
using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMsystem.Controllers;

[ApiController]
[Route("api/employees")]
[Authorize(Roles = nameof(UserRole.Owner) + "," + nameof(UserRole.Manager))]
public sealed class EmployeesController(IEmployeeService employees) : ControllerBase
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record CreateEmployeeRequest(
        [Required] string FullName,
        [Required, EmailAddress] string Email,
        [Required, NewPassword] string Password,
        [Required] string Role);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record UpdateEmployeeRequest(
        [Required] string FullName,
        [Required, EmailAddress] string Email,
        [Required] string Role);

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(EmployeeAccount), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst("CompanyId")?.Value, out var companyId) || companyId == Guid.Empty)
            return Forbid();
        if (!Enum.GetNames<UserRole>().Any(name => string.Equals(name, request.Role, StringComparison.OrdinalIgnoreCase)))
            return BadRequest("Unknown role.");

        var callerRole = User.IsInRole(nameof(UserRole.Owner)) ? UserRole.Owner : UserRole.Manager;
        var result = await employees.UpdateEmployeeAsync(companyId, callerRole, id,
            request.FullName, request.Email, Enum.Parse<UserRole>(request.Role, true), cancellationToken);
        return result switch
        {
            EmployeeUpdateStatus.Updated => Ok(new EmployeeAccount(id, request.FullName, request.Email.Trim(' '),
                Enum.Parse<UserRole>(request.Role, true), true)),
            EmployeeUpdateStatus.DuplicateEmail => Conflict("An account with this email already exists."),
            _ => NotFound()
        };
    }

    [HttpPost]
    [ProducesResponseType(typeof(EmployeeAccount), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst("CompanyId")?.Value, out var companyId) || companyId == Guid.Empty)
            return Forbid();

        if (!Enum.GetNames<UserRole>().Any(name => string.Equals(name, request.Role, StringComparison.OrdinalIgnoreCase)))
            return BadRequest("Unknown role.");

        var role = Enum.Parse<UserRole>(request.Role, ignoreCase: true);
        var callerRole = User.IsInRole(nameof(UserRole.Owner)) ? UserRole.Owner : UserRole.Manager;
        var result = await employees.CreateEmployeeAsync(
            companyId, callerRole, request.FullName, request.Email, request.Password, role, cancellationToken);

        return result.Status switch
        {
            CreateEmployeeStatus.Created => StatusCode(StatusCodes.Status201Created, result.Employee),
            CreateEmployeeStatus.DuplicateEmail => Conflict("An account with this email already exists."),
            _ => Forbid()
        };
    }

    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst("CompanyId")?.Value, out var companyId) || companyId == Guid.Empty)
            return Forbid();

        var callerRole = User.IsInRole(nameof(UserRole.Owner)) ? UserRole.Owner : UserRole.Manager;
        var activated = await employees.ActivateEmployeeAsync(companyId, callerRole, id, cancellationToken);
        return activated ? NoContent() : NotFound();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst("CompanyId")?.Value, out var companyId))
            return Forbid();

        var callerRole = User.IsInRole(nameof(UserRole.Owner)) ? UserRole.Owner : UserRole.Manager;
        var deactivated = await employees.DeactivateEmployeeAsync(companyId, callerRole, id, cancellationToken);
        return deactivated ? NoContent() : NotFound();
    }

    [HttpGet]
    [ProducesResponseType(typeof(EmployeesPage), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(
        [FromQuery] string? page, [FromQuery] string? pageSize,
        [FromQuery] string? search, [FromQuery] string? role,
        CancellationToken cancellationToken)
    {
        var parsedPage = 1;
        var parsedPageSize = 10;
        if (page is not null && (!int.TryParse(page, out parsedPage) || parsedPage < 1))
            return BadRequest("page must be a positive integer.");
        if (pageSize is not null && (!int.TryParse(pageSize, out parsedPageSize) || parsedPageSize is < 1 or > 30))
            return BadRequest("pageSize must be an integer from 1 to 30.");

        UserRole? selectedRole = null;
        if (role is not null)
        {
            if (!Enum.GetNames<UserRole>().Any(name => string.Equals(name, role, StringComparison.OrdinalIgnoreCase)))
                return BadRequest("Unknown role.");
            selectedRole = Enum.Parse<UserRole>(role, ignoreCase: true);
        }

        if (!Guid.TryParse(User.FindFirst("CompanyId")?.Value, out var companyId))
            return Forbid();

        var callerRole = User.IsInRole(nameof(UserRole.Owner)) ? UserRole.Owner : UserRole.Manager;
        var result = await employees.GetEmployeesAsync(
            companyId, callerRole, search, selectedRole, parsedPage, parsedPageSize, cancellationToken);
        return Ok(result);
    }
}
