namespace CRMsystem;

public sealed class ApiSecurityMiddleware(RequestDelegate next, IConfiguration configuration, IWebHostEnvironment environment)
{
    private readonly string? frontendOrigin = configuration["Frontend:Origin"]
        ?? (environment.IsDevelopment() ? "http://localhost:5173" : null);

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["X-Frame-Options"] = "DENY";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";

            // Browsers supply Origin on cross-origin writes. Validate it even when the marker
            // is present. Accept the exact trusted frontend without the marker so an older
            // deployed frontend remains usable. Clients without Origin must send the marker.
            var method = context.Request.Method;
            if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method)
                && !context.Request.Path.StartsWithSegments("/api/public"))
            {
                var origins = context.Request.Headers.Origin;
                var ownOrigin = context.Request.Scheme + "://" + context.Request.Host;
                var trustedOrigin = origins.Count == 1 &&
                    (string.Equals(origins[0], frontendOrigin, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(origins[0], ownOrigin, StringComparison.OrdinalIgnoreCase));
                var marker = context.Request.Headers["X-CRM-Request"];
                if (origins.Count > 0 ? !trustedOrigin : marker.Count != 1 || marker[0] != "1")
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await context.Response.WriteAsJsonAsync(new { detail = "Источник запроса не разрешён. Обновите страницу или проверьте адрес frontend в настройках сервера." });
                    return;
                }
            }
        }
        await next(context);
    }
}
