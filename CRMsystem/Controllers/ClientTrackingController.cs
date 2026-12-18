using System.ComponentModel.DataAnnotations;
using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CRMsystem.Controllers;

[ApiController, AllowAnonymous, Route("api/public/services/{companyId:guid}/requests/{id:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[EnableRateLimiting("publicRead")]
public sealed class ClientTrackingController(ClientTrackingService service) : ControllerBase
{
    public sealed record Reply([Required] Guid? ProposalId, [Required] bool? Accepted, [StringLength(5000)] string? Message);

    [HttpGet]
    public async Task<IActionResult> Get(Guid companyId, Guid id, CancellationToken ct)
    {
        var hash = ClientTrackingService.TokenHash(Request.Headers.Authorization.ToString());
        if (hash == null) return NotFound();
        var result = await service.ReadAsync(companyId, id, hash, ct);
        return result == null ? NotFound() : Ok(result);
    }

    [HttpPost("proposal/respond")]
    [EnableRateLimiting("clientReply")]
    public async Task<IActionResult> Respond(Guid companyId, Guid id, Reply body, CancellationToken ct)
    {
        var hash = ClientTrackingService.TokenHash(Request.Headers.Authorization.ToString());
        if (hash == null) return NotFound();
        try
        {
            return await service.RespondAsync(companyId, id, hash, body.ProposalId!.Value, body.Accepted!.Value, body.Message, ct)
                ? NoContent() : NotFound();
        }
        catch (InvalidClientLinkException) { return NotFound(); }
        catch (WorkflowError error) { return Problem(detail: error.Message, statusCode: error.Conflict ? 409 : 400); }
    }
}
