using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed class ProfileRepository(CRMsystemDbContext db)
{
    private IQueryable<User> Own(Guid company, Guid id) =>
        db.Users.Where(u => u.CompanyId == company && u.Id == id && u.IsActive);

    public Task<User?> ReadAsync(Guid company, Guid id, CancellationToken ct) =>
        Own(company, id).AsNoTracking().SingleOrDefaultAsync(ct);

    public async Task<bool> SetAvatarAsync(User user, string? key, CancellationToken ct) =>
        await Own(user.CompanyId, user.Id).Where(u => u.AvatarObjectKey == user.AvatarObjectKey)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.AvatarObjectKey, key), ct) == 1;

    public async Task<bool> SetPasswordAsync(User user, string hash, CancellationToken ct) =>
        await Own(user.CompanyId, user.Id).Where(u => u.PasswordHash == user.PasswordHash)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.PasswordHash, hash), ct) == 1;
}
