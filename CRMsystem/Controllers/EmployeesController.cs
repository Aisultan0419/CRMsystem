using CRMsystem.Models;
using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMsystem.Controllers;

[ApiController]
[Route("api/employees")]
[Authorize(Roles = nameof(UserRole.Owner) + "," + nameof(UserRole.Manager))]
public sealed class EmployeesController(IEmployeeService employees) : ControllerBase
{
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
        if (page is not null && (!int.TryParse(page, out var parsedPage) || parsedPage < 1))
            return BadRequest("page must be a positive integer.");
        if (pageSize is not null && (!int.TryParse(pageSize, out var parsedPageSize) || parsedPageSize is < 1 or > 30))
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
            companyId, callerRole, search, selectedRole, page is null ? 1 : int.Parse(page),
            pageSize is null ? 10 : int.Parse(pageSize), cancellationToken);
        return Ok(result);
    }
}
