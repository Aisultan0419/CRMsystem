using CRMsystem.ExternalServices;
using CRMsystem.Models;
using CRMsystem.Repositories;
using Microsoft.AspNetCore.Identity;

namespace CRMsystem.Services;

public sealed record PersonalProfile(string FullName, string Email, string Role, string? AvatarUrl);

public sealed class ProfileService(ProfileRepository profiles, PasswordHasher<User> hasher,
    Func<RequestPhotoStorage> storage, PhotoLimits limits, ILogger<ProfileService> logger)
{
    public async Task<PersonalProfile?> ReadAsync(Guid company, Guid id, CancellationToken ct)
    {
        var user = await profiles.ReadAsync(company, id, ct);
        if (user is null) return null;
        var url = user.AvatarObjectKey is null ? null :
            await storage().GetReadUrlAsync(user.AvatarObjectKey, DateTimeOffset.UtcNow.AddMinutes(30));
        return new(user.FullName, user.Email, user.Role.ToString(), url);
    }

    public async Task<bool> ChangePasswordAsync(Guid company, Guid id, string current, string password, CancellationToken ct)
    {
        var user = await profiles.ReadAsync(company, id, ct);
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, current) == PasswordVerificationResult.Failed)
            return false;
        return await profiles.SetPasswordAsync(user, hasher.HashPassword(user, password), ct);
    }

    public async Task<bool> SetAvatarAsync(Guid company, Guid id, IFormFile? file, CancellationToken ct)
    {
        var user = await profiles.ReadAsync(company, id, ct);
        if (user is null) return false;
        string? key = null;
        if (file is not null)
        {
            var format = await ImageValidation.ReadAsync(file, limits.MaxPhotoBytes, "avatar", ct);
            key = $"companies/{company}/users/{id}/avatars/{Guid.NewGuid()}.{format.Extension}";
            using var stream = file.OpenReadStream();
            await storage().PutAsync(key, format.ContentType, stream, ct);
        }
        bool saved = false;
        try { saved = await profiles.SetAvatarAsync(user, key, ct); }
        finally { if (!saved && key is not null) await DeleteObjectAsync(key); }
        if (saved && user.AvatarObjectKey is not null) await DeleteObjectAsync(user.AvatarObjectKey);
        return saved;
    }

    private async Task DeleteObjectAsync(string key)
    {
        try { await storage().DeleteAsync(key); }
        catch (Exception e) { logger.LogError(e, "Failed to remove obsolete avatar {ObjectKey}", key); }
    }
}
