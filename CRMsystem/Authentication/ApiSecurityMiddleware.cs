namespace CRMsystem;

public sealed class ApiSecurityMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["X-Frame-Options"] = "DENY";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";

            // A cross-origin HTML form cannot set this header. Cross-origin scripts must pass
            // the exact-origin CORS preflight. Apply to login too, preventing login CSRF.
            var method = context.Request.Method;
            if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method)
                && !context.Request.Path.StartsWithSegments("/api/public")
                && context.Request.Headers["X-CRM-Request"] != "1")
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { detail = "Требуется заголовок X-CRM-Request." });
                return;
            }
        }
        await next(context);
    }
}
