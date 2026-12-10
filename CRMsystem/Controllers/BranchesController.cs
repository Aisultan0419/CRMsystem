using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CRMsystem.Models;
using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMsystem.Controllers;

[ApiController]
[Route("api/branches")]
[Authorize(Roles = nameof(UserRole.Owner))]
public sealed class BranchesController(BranchService branches) : ControllerBase
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record BranchRequest([Required] string Name, [Required] string Address, string? Phone);

    private bool TryGetCompany(out Guid companyId) =>
        Guid.TryParse(User.FindFirst("CompanyId")?.Value, out companyId) && companyId != Guid.Empty;

    [HttpGet]
    public async Task<ActionResult<List<Branch>>> List(CancellationToken ct)
    {
        if (!TryGetCompany(out var companyId)) return Forbid();
        return await branches.ListAsync(companyId, ct);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Branch>> Get(Guid id, CancellationToken ct)
    {
        if (!TryGetCompany(out var companyId)) return Forbid();
        var branch = await branches.GetAsync(companyId, id, ct);
        return branch is null ? NotFound() : Ok(branch);
    }

    [HttpPost]
    public async Task<ActionResult<Branch>> Create(BranchRequest request, CancellationToken ct)
    {
        if (!TryGetCompany(out var companyId)) return Forbid();
        var branch = await branches.CreateAsync(companyId, request.Name, request.Address, request.Phone, ct);
        return CreatedAtAction(nameof(Get), new { id = branch.Id }, branch);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, BranchRequest request, CancellationToken ct)
    {
        if (!TryGetCompany(out var companyId)) return Forbid();
        var updated = await branches.UpdateAsync(companyId, id, request.Name, request.Address, request.Phone, ct);
        return updated ? NoContent() : NotFound();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (!TryGetCompany(out var companyId)) return Forbid();
        return await branches.DeleteAsync(companyId, id, ct) ? NoContent() : NotFound();
    }
}
