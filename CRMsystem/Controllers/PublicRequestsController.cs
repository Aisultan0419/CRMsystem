using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CRMsystem.Controllers;

[ApiController, AllowAnonymous, Route("api/public/services/{companyId:guid}")]
public sealed class PublicRequestsController(PublicRequestService service, PhotoLimits limits) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid companyId, CancellationToken ct)
    {
        var info = await service.GetAsync(companyId, ct);
        return info == null ? NotFound() : Ok(new { info.Name, info.Branches, limits.MaxPhotos, limits.MaxPhotoBytes });
    }

    [HttpPost("requests"), Consumes("multipart/form-data"), EnableRateLimiting("publicRequests")]
    public async Task<IActionResult> Create(Guid companyId, [FromForm] RequestForm form, CancellationToken ct)
    {
        try
        {
            var id = await service.CreateAsync(companyId, form, ct);
            return StatusCode(201, new { id });
        }
        catch (RequestFieldException error)
        {
            ModelState.AddModelError(error.Field, error.Message);
            return ValidationProblem(ModelState);
        }
    }
}
