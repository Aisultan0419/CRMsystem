using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public record BranchOption(Guid Id, string Name, string Address, string? Phone);
public record PublicService(string Name, List<BranchOption> Branches);

public sealed class PublicRequestRepository(CRMsystemDbContext db)
{
    public Task<PublicService?> GetAsync(Guid company, CancellationToken ct) =>
        db.Companies.Where(c => c.Id == company)
            .Select(c => new PublicService(c.Name, db.Branches.Where(b => b.CompanyId == c.Id && b.IsActive)
                .OrderBy(b => b.Name).Select(b => new BranchOption(b.Id, b.Name, b.Address, b.Phone)).ToList()))
            .SingleOrDefaultAsync(ct);

    public Task<bool> IsActiveAsync(Guid company, Guid branch, CancellationToken ct) =>
        db.Branches.AnyAsync(b => b.CompanyId == company && b.Id == branch && b.IsActive, ct);

    public async Task ReservePhotosAsync(ICollection<ServiceRequestMedia> photos, CancellationToken ct)
    {
        if (photos.Count == 0) return;
        db.ServiceRequestMedia.AddRange(photos);
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveAsync(ServiceRequest request, Func<Task> upload, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var ids = request.Media.Select(m => m.Id).ToArray();
            if (ids.Length > 0)
            {
                // Reservations already exist. Hold their locks until request creation and attachment
                // commit, so cleanup cannot delete a live upload even if it runs for over 24 hours.
                var locked = await db.ServiceRequestMedia.FromSql($"""
                    SELECT * FROM "ServiceRequestMedia" WHERE "CompanyId"={request.CompanyId}
                        AND "Id"=ANY({ids}) AND "ServiceRequestId" IS NULL ORDER BY "Id" FOR UPDATE
                    """).ToListAsync(ct);
                if (locked.Count != ids.Length) throw new InvalidOperationException("Photo upload reservations are no longer available.");
            }
            await upload();
            // The atomic update serializes number allocation within this company.
            // Roll back the counter too if saving the request fails.
            var numbers = await db.Database.SqlQuery<long>($"""
                UPDATE "Companies"
                SET "LastServiceRequestNumber" = "LastServiceRequestNumber" + 1
                WHERE "Id" = {request.CompanyId}
                RETURNING "LastServiceRequestNumber" AS "Value"
                """).ToListAsync(ct);
            request.Number = numbers.Single();
            request.Events.Add(new ServiceRequestEvent { CompanyId = request.CompanyId, ServiceRequestId = request.Id,
                Status = request.Status, CreatedAt = request.CreatedAt, Message = "Заявка создана.", ClientMessage = "Заявка создана." });
            foreach (var photo in request.Media) photo.ServiceRequestId = request.Id;
            db.ServiceRequests.Add(request);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task DiscardPhotoAsync(Guid company, Guid id, Func<ServiceRequestMedia, Task> delete, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var photo = (await db.ServiceRequestMedia.FromSql($"""
            SELECT * FROM "ServiceRequestMedia" WHERE "CompanyId"={company} AND "Id"={id}
                AND "ServiceRequestId" IS NULL FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct)).SingleOrDefault();
        if (photo == null) return;
        await delete(photo);
        db.ServiceRequestMedia.Remove(photo);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
