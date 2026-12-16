using System.ComponentModel.DataAnnotations;
using CRMsystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CRMsystem.Controllers;

[ApiController, AllowAnonymous, Route("api/auth/password-recovery"), EnableRateLimiting("passwordRecovery")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PasswordRecoveryController(PasswordRecoveryService service) : ControllerBase
{
    public sealed record CodeRequest([Required, EmailAddress, StringLength(254)] string Email);
    public sealed record ResetRequest([Required, EmailAddress, StringLength(254)] string Email,
        [Required, RegularExpression("^[0-9]{6}$")] string Code,
        [Required, StringLength(1024)] string Password);

    [HttpPost("request")]
    public async Task<IActionResult> RequestCode(CodeRequest request, CancellationToken ct)
    {
        if (!await service.RequestAsync(request.Email, HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown", ct))
            return StatusCode(429, new { detail = "Слишком много запросов. Попробуйте позже." });
        return Ok(new { message = "Если аккаунт доступен, код будет отправлен на почту. Если письмо не пришло, попробуйте позже.", retryAfter = 60 });
    }
    [HttpPost("reset")]
    public async Task<IActionResult> Reset(ResetRequest request, CancellationToken ct)
    {
        if (!await service.ResetAsync(request.Email, request.Code, request.Password, ct))
            return BadRequest(new { detail = "Код недействителен, истёк или исчерпаны попытки. Запросите новый код." });
        return Ok(new { message = "Пароль изменён. Войдите с новым паролем." });
    }
}
