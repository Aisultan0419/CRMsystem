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

    public async Task SaveAsync(ServiceRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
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
        db.ServiceRequests.Add(request);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
