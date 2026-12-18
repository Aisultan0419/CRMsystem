using System.ComponentModel.DataAnnotations;
using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMsystem.Controllers;

[ApiController, Authorize, Route("api/profile")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileController(ProfileService profiles, IConfiguration config, IWebHostEnvironment environment) : ControllerBase
{
    private bool Session(out Guid company, out Guid id)
    {
        var hasCompany = Guid.TryParse(User.FindFirst("CompanyId")?.Value, out company);
        return Guid.TryParse(User.FindFirst("sub")?.Value, out id) && hasCompany && id != Guid.Empty && company != Guid.Empty;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        if (!Session(out var company, out var id)) return Unauthorized();
        var profile = await profiles.ReadAsync(company, id, ct);
        return profile is null ? Unauthorized() : Ok(profile);
    }

    [HttpPut("avatar")]
    public Task<IActionResult> Upload([Required] IFormFile avatar, CancellationToken ct) => Avatar(avatar, ct);

    [HttpDelete("avatar")]
    public Task<IActionResult> Remove(CancellationToken ct) => Avatar(null, ct);

    private async Task<IActionResult> Avatar(IFormFile? avatar, CancellationToken ct)
    {
        if (!Session(out var company, out var id)) return Unauthorized();
        try { return await profiles.SetAvatarAsync(company, id, avatar, ct) ? NoContent() : Conflict(); }
        catch (RequestFieldException e) { return Problem(detail: e.Message, statusCode: 400); }
    }

    public sealed class PasswordChange
    {
        [Required, StringLength(1024)] public string CurrentPassword { get; init; } = "";
        [Required, NewPassword] public string NewPassword { get; init; } = "";
        [Required, StringLength(128), Compare(nameof(NewPassword), ErrorMessage = "Пароли не совпадают.")]
        public string ConfirmPassword { get; init; } = "";
    }

    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword(PasswordChange body, CancellationToken ct)
    {
        if (!Session(out var company, out var id)) return Unauthorized();
        if (!await profiles.ChangePasswordAsync(company, id, body.CurrentPassword, body.NewPassword, ct))
            return Problem(detail: "Не удалось подтвердить текущий пароль.", statusCode: 400);
        Response.Cookies.Delete(AuthCookie.Name, AuthCookie.CreateOptions(Request, DateTime.UtcNow,
            config.GetValue<bool>("Authentication:CrossSiteCookie"), environment.IsDevelopment()));
        return NoContent();
    }
}
