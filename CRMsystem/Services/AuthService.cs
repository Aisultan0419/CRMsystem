using CRMsystem.Models;
using CRMsystem.Repositories;
using CRMsystem.ExternalServices;
using Microsoft.AspNetCore.Identity;

namespace CRMsystem.Services;

public sealed record LoginResult(string AccessToken, DateTime ExpiresAt);

public interface IAuthService
{
    Task<LoginResult?> LoginAsync(string? email, string? password, CancellationToken cancellationToken);
}

public sealed class AuthService(
    IUserRepository users,
    PasswordHasher<User> passwordHasher,
    IAccessTokenGenerator accessTokenGenerator) : IAuthService
{
    public async Task<LoginResult?> LoginAsync(string? email, string? password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return null;

        User? authenticatedUser = null;
        foreach (var user in await users.FindActiveByEmailAsync(email, cancellationToken))
        {
            if (passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
                continue;
            if (authenticatedUser is not null)
                return null;
            authenticatedUser = user;
        }

        if (authenticatedUser is null)
            return null;

        var accessToken = accessTokenGenerator.Generate(authenticatedUser);
        return new LoginResult(accessToken.Token, accessToken.ExpiresAt);
    }
}
