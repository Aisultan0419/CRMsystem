using System.ComponentModel.DataAnnotations;
using CRMsystem.Models;
using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMsystem.Controllers;

[ApiController, Route("api/requests/{id:guid}"), Authorize(Roles = "Owner,Manager,ServiceAdvisor,Technician")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RequestWorkflowController(RequestWorkflowService s) : ControllerBase
{
    public record TextBody([Required, StringLength(5000)] string? Message);
    public record RejectBody([Required, StringLength(5000)] string? Reason);
    public record ProposalBody([Required] ServiceProposalType? ProposalType, [StringLength(5000)] string? Message,
        DateTimeOffset? PlannedStartAt, DateTimeOffset? PlannedEndAt);
    public record ResponseBody([Required] Guid? ProposalId, [Required] bool? Accepted, [StringLength(5000)] string? Message);
    public record AssignmentBody([Required, MaxLength(100)] Guid[]? EmployeeIds, Guid? ServiceBayId);

    [HttpGet("workflow")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("CompanyId")?.Value, out var company)) return Forbid();
        var view = await s.ReadAsync(company, id, ct);
        return view == null ? NotFound() : Ok(view);
    }

    async Task<IActionResult> Change(Guid id, Func<ServiceRequest, Guid, Task> action, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("CompanyId")?.Value, out var company)
            || !Guid.TryParse(User.FindFirst("sub")?.Value, out var actor)) return Forbid();
        try { return await s.ChangeAsync(company, id, r => action(r, actor), ct) ? NoContent() : NotFound(); }
        catch (WorkflowError e) { return Problem(detail: e.Message, statusCode: e.Conflict ? 409 : 400); }
    }

    [HttpPost("review")]
    public Task<IActionResult> Review(Guid id, CancellationToken ct) =>
        Change(id, (r, actor) => { s.Review(r, actor); return Task.CompletedTask; }, ct);

    [HttpPost("proposal")]
    public Task<IActionResult> Propose(Guid id, ProposalBody body, CancellationToken ct) =>
        Change(id, (r, actor) => { s.Propose(r, actor, body.ProposalType!.Value, body.Message, body.PlannedStartAt, body.PlannedEndAt); return Task.CompletedTask; }, ct);

    [HttpPost("proposal/respond")]
    public Task<IActionResult> Respond(Guid id, ResponseBody body, CancellationToken ct) =>
        Change(id, (r, actor) => s.Respond(r, actor, body.ProposalId!.Value, body.Accepted!.Value, body.Message, ct), ct);

    [HttpPut("assignment")]
    public Task<IActionResult> Assign(Guid id, AssignmentBody body, CancellationToken ct) =>
        Change(id, (r, actor) => s.Assign(r, actor, body.EmployeeIds!, body.ServiceBayId, ct), ct);

    [HttpPost("start")]
    public Task<IActionResult> Start(Guid id, CancellationToken ct) =>
        Change(id, (r, actor) => s.Start(r, actor, ct), ct);

    [HttpPost("complete")]
    public Task<IActionResult> Complete(Guid id, TextBody body, CancellationToken ct) =>
        Change(id, (r, actor) => { s.Complete(r, actor, body.Message); return Task.CompletedTask; }, ct);

    [HttpPost("release-bay")]
    public Task<IActionResult> Release(Guid id, CancellationToken ct) =>
        Change(id, (r, actor) => s.Release(r, actor, ct), ct);

    [HttpPost("reject")]
    public Task<IActionResult> Reject(Guid id, RejectBody body, CancellationToken ct) =>
        Change(id, (r, actor) => { s.Reject(r, actor, body.Reason); return Task.CompletedTask; }, ct);
}
