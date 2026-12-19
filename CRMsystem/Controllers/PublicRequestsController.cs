using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CRMsystem.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ApiController, AllowAnonymous, Route("api/public/services/{companyId:guid}")]
public sealed class PublicRequestsController(PublicRequestService service, PhotoLimits limits,
    IConfiguration configuration, IWebHostEnvironment environment) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting("publicRead")]
    public async Task<IActionResult> Get(Guid companyId, CancellationToken ct)
    {
        var info = await service.GetAsync(companyId, ct);
        return info == null ? NotFound() : Ok(new { info.Name, info.Branches, limits.MaxPhotos, limits.MaxPhotoBytes });
    }

    [HttpGet("client.webmanifest")]
    [EnableRateLimiting("publicRead")]
    public async Task<IActionResult> ClientManifest(Guid companyId, CancellationToken ct)
    {
        if (await service.GetAsync(companyId, ct) is null) return NotFound();
        // Absolute frontend URLs also work when the manifest is fetched through a dev proxy
        // or a separately hosted API. Only the public company ID crosses the install boundary.
        var origin = configuration["Frontend:Origin"]
            ?? (environment.IsDevelopment() ? "http://localhost:5173" : $"{Request.Scheme}://{Request.Host}");
        return new JsonResult(new
        {
            id = origin + "/client/", name = "Boxlane · Клиент", short_name = "Boxlane Клиент", lang = "ru",
            start_url = origin + "/client/?service=" + companyId, scope = origin + "/client/",
            display = "standalone", background_color = "#ffffff", theme_color = "#ffffff",
            icons = new[]
            {
                new { src = origin + "/boxlane-192.png", sizes = "192x192", type = "image/png", purpose = "any" },
                new { src = origin + "/boxlane-512.png", sizes = "512x512", type = "image/png", purpose = "any maskable" }
            }
        }) { ContentType = "application/manifest+json" };
    }

    [HttpPost("requests"), Consumes("multipart/form-data"), EnableRateLimiting("publicRequests")]
    public async Task<IActionResult> Create(Guid companyId, [FromForm] RequestForm form, CancellationToken ct)
    {
        try
        {
            var request = await service.CreateAsync(companyId, form, ct);
            return StatusCode(201, request);
        }
        catch (RequestFieldException error)
        {
            ModelState.AddModelError(error.Field, error.Message);
            return ValidationProblem(ModelState);
        }
    }
}
