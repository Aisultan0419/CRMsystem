using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CRMsystem.Models;
using Microsoft.IdentityModel.Tokens;

namespace CRMsystem.ExternalServices;

public sealed class JwtAccessTokenGenerator(IConfiguration configuration) : IAccessTokenGenerator
{
    private readonly string _issuer = configuration["Jwt_Issuer"]!;
    private readonly string _audience = configuration["Jwt_Audience"]!;
    private readonly SymmetricSecurityKey _signingKey =
        new(Encoding.UTF8.GetBytes(configuration["Jwt_Secret"]!));

    public GeneratedAccessToken Generate(User user)
    {
        var expiresAt = DateTime.UtcNow.AddHours(1);
        var token = new JwtSecurityToken(_issuer, _audience,
            [new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
             new Claim("CompanyId", user.CompanyId.ToString()),
             new Claim("SessionVersion", user.SessionVersion.ToString()),
             new Claim("Role", user.Role.ToString())],
            expires: expiresAt,
            signingCredentials: new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256));

        return new GeneratedAccessToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
