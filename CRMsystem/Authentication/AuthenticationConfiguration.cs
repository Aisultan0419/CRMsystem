using Microsoft.EntityFrameworkCore;
using CRMsystem.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace CRMsystem;

public static class AuthenticationConfiguration
{
    public static IServiceCollection AddAuthenticationConfiguration(
        this IServiceCollection services, IConfiguration configuration)
    {
        var issuer = configuration["Jwt_Issuer"]
            ?? throw new InvalidOperationException("Jwt:Issuer is required.");
        var audience = configuration["Jwt_Audience"]
            ?? throw new InvalidOperationException("Jwt:Audience is required.");
        var secret = configuration["Jwt_Secret"]
            ?? throw new InvalidOperationException("Jwt:Secret is required.");
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience)
            || Encoding.UTF8.GetByteCount(secret) < 32)
            throw new InvalidOperationException("JWT issuer and audience must be set, and secret must be at least 32 bytes.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var principal = context.Principal!;
                    if (!Guid.TryParse(principal.FindFirst("sub")?.Value, out var id)
                        || !Guid.TryParse(principal.FindFirst("CompanyId")?.Value, out var companyId))
                    { context.Fail("Invalid session"); return; }
                    var version = principal.FindFirst("SessionVersion")?.Value ?? "0";
                    var db = context.HttpContext.RequestServices.GetRequiredService<CRMsystemDbContext>();
                    var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.CompanyId == companyId,
                        context.HttpContext.RequestAborted);
                    if (user is null || !user.IsActive || user.SessionVersion.ToString() != version
                        || principal.FindFirst("Role")?.Value != user.Role.ToString())
                        context.Fail("Session revoked");
                },
                OnMessageReceived = context =>
                {
                    if (context.Request.Path.StartsWithSegments("/api/public"))
                    {
                        context.NoResult();
                        return Task.CompletedTask;
                    }
                    if (context.Request.Cookies.TryGetValue(AuthCookie.Name, out var token))
                        context.Token = token;
                    return Task.CompletedTask;
                }
            };
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                ClockSkew = TimeSpan.Zero,
                NameClaimType = JwtRegisteredClaimNames.Sub,
                RoleClaimType = "Role"
            };
        });
        services.AddAuthorization();
        return services;
    }
}
