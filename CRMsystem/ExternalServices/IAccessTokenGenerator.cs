using CRMsystem.Models;

namespace CRMsystem.ExternalServices;

public sealed record GeneratedAccessToken(string Token, DateTime ExpiresAt);

public interface IAccessTokenGenerator
{
    GeneratedAccessToken Generate(User user);
}
