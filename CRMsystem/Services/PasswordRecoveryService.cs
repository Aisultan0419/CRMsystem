using System.Security.Cryptography;
using System.Text;
using CRMsystem.ExternalServices;
using CRMsystem.Models;
using CRMsystem.Repositories;
using Microsoft.AspNetCore.Identity;

namespace CRMsystem.Services;

public sealed class PasswordRecoveryService(PasswordRecoveryRepository repository, IRecoveryEmailSender sender,
    PasswordHasher<User> hasher, IConfiguration config, ILogger<PasswordRecoveryService> logger)
{
    private readonly byte[] secret = GetSecret(config);
    private static byte[] GetSecret(IConfiguration config)
    {
        var value = config["PASSWORD_RESET_HMAC_SECRET"] ?? "";
        if (Encoding.UTF8.GetByteCount(value) < 32) throw new InvalidOperationException("PASSWORD_RESET_HMAC_SECRET must contain at least 32 bytes.");
        return Encoding.UTF8.GetBytes(value);
    }
    private string Digest(string value) => Convert.ToHexString(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(value)));
    private static string Normalize(string email) => email.Trim(' ').ToLowerInvariant();

    public async Task<bool> RequestAsync(string email, string ip, CancellationToken ct)
    {
        email = Normalize(email);
        if (!await repository.AllowAsync(Digest("ip:" + ip), 20, 0, ct)) return false;
        if (!await repository.AllowAsync(Digest("email:" + email), 5, 60, ct)) return true;
        await repository.WithUserAsync(email, async user =>
        {
            if (user is null || !user.IsActive) return false;
            string code;
            do { code = RandomNumberGenerator.GetInt32(0, 1000000).ToString("D6"); }
            while (user.ResetHash == Digest($"code:{user.CompanyId}:{user.Id}:{code}"));
            user.ResetHash = Digest($"code:{user.CompanyId}:{user.Id}:{code}");
            user.ResetExpiresAt = DateTime.UtcNow.AddMinutes(10);
            user.ResetAttempts = 0;
            try { await sender.SendAsync(user.Email, code, ct); }
            catch (Exception)
            {
                user.ResetHash = null;
                // Only a fixed event is logged; Google responses and credentials are never logged.
                logger.LogWarning("Password recovery email delivery failed.");
            }
            return true;
        }, ct);
        return true;
    }

    public Task<bool> ResetAsync(string email, string code, string password, CancellationToken ct) =>
        repository.WithUserAsync(Normalize(email), user =>
        {
            if (user is null || !user.IsActive || user.ResetHash is null || user.ResetExpiresAt <= DateTime.UtcNow || user.ResetAttempts >= 5)
                return Task.FromResult(false);
            user.ResetAttempts++;
            var expected = Digest($"code:{user.CompanyId}:{user.Id}:{code}");
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(user.ResetHash)))
                return Task.FromResult(false);
            user.PasswordHash = hasher.HashPassword(user, password);
            user.SessionVersion++;
            user.ResetHash = null;
            user.ResetExpiresAt = null;
            return Task.FromResult(true);
        }, ct);
}
