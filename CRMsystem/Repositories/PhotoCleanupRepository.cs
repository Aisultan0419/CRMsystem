using CRMsystem.Data;
using CRMsystem.Models;
using CRMsystem.Services;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed record PhotoCleanupCandidate(Guid CompanyId, Guid Id, Guid? RequestId);

public sealed class PhotoCleanupRepository(CRMsystemDbContext db)
{
    // A session lock spans short per-photo transactions. It is released on process/connection loss.
    private const long RunLock = 0x4649584150484F54;

    public async Task<bool> TryStartRunAsync(CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            var acquired = await db.Database.SqlQuery<bool>($"SELECT pg_try_advisory_lock({RunLock}) AS \"Value\"").SingleAsync(ct);
            if (!acquired) await db.Database.CloseConnectionAsync();
            return acquired;
        }
        catch { await db.Database.CloseConnectionAsync(); throw; }
    }

    public async Task EndRunAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try { await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_unlock({RunLock})", timeout.Token); }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    private IQueryable<ServiceRequestMedia> Eligible(PhotoCleanupCutoffs cutoffs) =>
        db.ServiceRequestMedia.AsNoTracking().Where(m =>
            (m.ServiceRequestId == null && m.CreatedAt <= cutoffs.OrphanBefore)
            || (m.ServiceRequestId != null && m.ServiceRequest != null && m.ServiceRequest.CompanyId == m.CompanyId
                && m.ServiceRequest.TerminalStatusAt != null
                && (((m.ServiceRequest.Status == ServiceRequestStatus.Closed || m.ServiceRequest.Status == ServiceRequestStatus.RemotelySolved)
                        && m.ServiceRequest.TerminalStatusAt <= cutoffs.CompletedBefore)
                    || (m.ServiceRequest.Status == ServiceRequestStatus.Rejected && m.ServiceRequest.TerminalStatusAt <= cutoffs.RejectedBefore))));

    public Task<List<Guid>> CompaniesAsync(PhotoCleanupCutoffs cutoffs, Guid? after, int batchSize, CancellationToken ct)
    {
        var query = Eligible(cutoffs).Select(m => m.CompanyId).Distinct();
        if (after.HasValue) query = query.Where(id => id.CompareTo(after.Value) > 0);
        return query.OrderBy(id => id).Take(batchSize).ToListAsync(ct);
    }

    public Task<List<PhotoCleanupCandidate>> CandidatesAsync(Guid company, PhotoCleanupCutoffs cutoffs, Guid? after, int batchSize, CancellationToken ct)
    {
        var query = Eligible(cutoffs).Where(m => m.CompanyId == company);
        if (after.HasValue) query = query.Where(m => m.Id.CompareTo(after.Value) > 0);
        return query.OrderBy(m => m.Id).Take(batchSize)
            .Select(m => new PhotoCleanupCandidate(m.CompanyId, m.Id, m.ServiceRequestId)).ToListAsync(ct);
    }

    public async Task<bool> DeleteEligibleAsync(PhotoCleanupCandidate candidate, PhotoCleanupCutoffs cutoffs,
        Func<ServiceRequestMedia, CancellationToken, Task<bool>> deleteObject, CancellationToken ct)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (candidate.RequestId is Guid requestId)
            {
                // Workflow uses the same parent lock. Reopening either wins first (skip) or
                // waits until the eligible deletion commits; status cannot change during DELETE.
                var request = (await db.ServiceRequests.FromSql($"""
                    SELECT * FROM "ServiceRequests" WHERE "CompanyId"={candidate.CompanyId} AND "Id"={requestId}
                        FOR UPDATE SKIP LOCKED
                    """).ToListAsync(ct)).SingleOrDefault();
                if (request == null || !IsEligible(request, cutoffs)) return false;
            }

            var query = candidate.RequestId is Guid parent ? db.ServiceRequestMedia.FromSql($"""
                SELECT * FROM "ServiceRequestMedia" WHERE "CompanyId"={candidate.CompanyId} AND "Id"={candidate.Id}
                    AND "ServiceRequestId"={parent} FOR UPDATE SKIP LOCKED
                """) : db.ServiceRequestMedia.FromSql($"""
                SELECT * FROM "ServiceRequestMedia" WHERE "CompanyId"={candidate.CompanyId} AND "Id"={candidate.Id}
                    AND "ServiceRequestId" IS NULL FOR UPDATE SKIP LOCKED
                """);
            var media = (await query.ToListAsync(ct)).SingleOrDefault();
            if (media == null || (media.ServiceRequestId == null && media.CreatedAt > cutoffs.OrphanBefore)) return false;
            if (!await deleteObject(media, ct)) return false;
            db.ServiceRequestMedia.Remove(media);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        }
        finally { db.ChangeTracker.Clear(); }
    }

    private static bool IsEligible(ServiceRequest request, PhotoCleanupCutoffs cutoffs) =>
        request.TerminalStatusAt.HasValue && (request.Status switch
        {
            ServiceRequestStatus.Closed or ServiceRequestStatus.RemotelySolved => request.TerminalStatusAt <= cutoffs.CompletedBefore,
            ServiceRequestStatus.Rejected => request.TerminalStatusAt <= cutoffs.RejectedBefore,
            _ => false
        });
}
