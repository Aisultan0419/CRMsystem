using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;

namespace CRMsystem.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService, IConfiguration configuration, IWebHostEnvironment environment) : ControllerBase
{
    public sealed record LoginRequest([Required, StringLength(254)] string? Email,
        [Required, StringLength(1024)] string? Password);
    public sealed record LoginResponse(DateTime ExpiresAt);

    [Authorize]
    [HttpGet("me")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Me() => Ok(new
    {
        userId = User.FindFirst("sub")?.Value,
        companyId = User.FindFirst("CompanyId")?.Value,
        role = User.FindFirst("Role")?.Value
    });

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        var result = await authService.LoginAsync(request.Email, request.Password, cancellationToken);
        if (result is null)
            return Unauthorized();

        Response.Cookies.Append(AuthCookie.Name, result.AccessToken,
            AuthCookie.CreateOptions(Request, result.ExpiresAt,
                configuration.GetValue<bool>("Authentication:CrossSiteCookie"), environment.IsDevelopment()));
        return Ok(new LoginResponse(result.ExpiresAt));
    }
}
