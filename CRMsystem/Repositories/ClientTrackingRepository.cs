using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed class ClientTrackingRepository(CRMsystemDbContext db)
{
    public async Task<(ServiceRequest Request, string Company, int? Bay)?> ReadAsync(
        Guid company, Guid id, byte[] hash, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var request = await db.ServiceRequests.AsNoTracking().AsSplitQuery()
            .Where(r => r.CompanyId == company && r.Id == id && r.ClientTokenHash == hash)
            .Include(r => r.Branch).Include(r => r.Media)
            .Include(r => r.Events.Where(e => e.ClientMessage != null))
            .Include(r => r.Employees).ThenInclude(e => e.Employee)
            .SingleOrDefaultAsync(ct);
        if (request == null) return null;
        var name = await db.Companies.Where(c => c.Id == company).Select(c => c.Name).SingleAsync(ct);
        var bay = await db.ServiceBays.Where(b => b.CompanyId == company && b.Id == request.ServiceBayId)
            .Select(b => (int?)b.Number).SingleOrDefaultAsync(ct);
        await tx.CommitAsync(ct);
        return (request, name, bay);
    }
}
