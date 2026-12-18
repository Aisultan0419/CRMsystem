namespace CRMsystem;

public static class AuthCookie
{
    public const string Name = "crm_access_token";

    public static CookieOptions CreateOptions(HttpRequest request, DateTime expiresAt, bool crossSite,
        bool allowInsecureDevelopment = false) => new()
    {
        HttpOnly = true,
        Secure = request.IsHttps || crossSite || !allowInsecureDevelopment,
        SameSite = crossSite ? SameSiteMode.None : SameSiteMode.Lax,
        Path = "/",
        Expires = new DateTimeOffset(expiresAt)
    };
}
