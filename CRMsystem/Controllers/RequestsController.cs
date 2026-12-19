using System.ComponentModel.DataAnnotations;
using CRMsystem.Models;
using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMsystem.Controllers;

[ApiController]
[Route("api/requests")]
[Authorize(Roles = "Owner,Manager,ServiceAdvisor,Technician")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RequestsController(RequestService requests) : ControllerBase
{
    public sealed class ListQuery
    {
        [Range(1, int.MaxValue)] public int Page { get; init; } = 1;
        [Range(1, 100)] public int PageSize { get; init; } = 20;
        [StringLength(200)] public string? Search { get; init; }
        [EnumDataType(typeof(ServiceRequestStatus))] public ServiceRequestStatus? Status { get; init; }
        public Guid? BranchId { get; init; }
    }

    private bool TryGetCompany(out Guid companyId) =>
        Guid.TryParse(User.FindFirst("CompanyId")?.Value, out companyId) && companyId != Guid.Empty;

    [HttpGet]
    public async Task<ActionResult<RequestsPage>> List([FromQuery] ListQuery query, CancellationToken ct)
    {
        if (!TryGetCompany(out var companyId)) return Forbid();
        if ((long)(query.Page - 1) * query.PageSize > int.MaxValue)
            return BadRequest("Слишком большой номер страницы.");
        return await requests.ListAsync(companyId, query.Search, query.Status, query.BranchId, query.Page, query.PageSize, ct);
    }

    [HttpGet("branches")]
    public async Task<ActionResult<List<RequestBranch>>> Branches(CancellationToken ct)
    {
        if (!TryGetCompany(out var companyId)) return Forbid();
        return await requests.BranchesAsync(companyId, ct);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RequestDetails>> Get(Guid id, CancellationToken ct)
    {
        if (!TryGetCompany(out var companyId)) return Forbid();
        var request = await requests.GetAsync(companyId, id, ct);
        return request is null ? NotFound() : Ok(request);
    }

    public sealed record ReissueLinkRequest([Required, StringLength(43, MinimumLength = 43)] string Version);

    [Authorize(Roles = "Owner,Manager")]
    [HttpPost("{id:guid}/client-link/reissue")]
    public async Task<IActionResult> ReissueClientLink(Guid id, ReissueLinkRequest body, CancellationToken ct)
    {
        if (!TryGetCompany(out var companyId)) return Forbid();
        try
        {
            var result = await requests.ReissueClientLinkAsync(companyId, id, body.Version, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (WorkflowError error) { return Problem(detail: error.Message, statusCode: error.Conflict ? 409 : 400); }
    }
}
