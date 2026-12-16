using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed class PasswordRecoveryRepository(CRMsystemDbContext db)
{
    // Transaction-scoped PostgreSQL locks serialize issuance and redemption across instances.
    public async Task<T> WithUserAsync<T>(string email, Func<User?, Task<T>> action, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({email}, 0))", ct);
        var user = await db.Users.SingleOrDefaultAsync(u => EF.Property<string>(u, "NormalizedEmail") == email, ct);
        if (user is not null)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Users\" WHERE \"CompanyId\" = {user.CompanyId} AND \"Id\" = {user.Id} FOR UPDATE", ct);
            await db.Entry(user).ReloadAsync(ct);
        }
        var result = await action(user);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task<bool> AllowAsync(string key, int limit, int cooldownSeconds, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 1))", ct);
        var now = DateTime.UtcNow;
        var bucket = await db.RecoveryRateBuckets.FindAsync([key], ct);
        if (bucket is null)
        {
            bucket = new RecoveryRateBucket { Key = key, WindowStart = now, LastRequest = DateTime.MinValue };
            db.RecoveryRateBuckets.Add(bucket);
        }
        if (bucket.WindowStart <= now.AddHours(-1)) { bucket.WindowStart = now; bucket.Count = 0; }
        if (bucket.Count >= limit || bucket.LastRequest > now.AddSeconds(-cooldownSeconds)) return false;
        bucket.Count++; bucket.LastRequest = now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
