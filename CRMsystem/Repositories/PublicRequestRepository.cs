using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public record BranchOption(Guid Id, string Name, string Address);
public record PublicService(string Name, List<BranchOption> Branches);

public sealed class PublicRequestRepository(CRMsystemDbContext db)
{
    public Task<PublicService?> GetAsync(Guid company, CancellationToken ct) =>
        db.Companies.Where(c => c.Id == company)
            .Select(c => new PublicService(c.Name, db.Branches.Where(b => b.CompanyId == c.Id && b.IsActive)
                .OrderBy(b => b.Name).Select(b => new BranchOption(b.Id, b.Name, b.Address)).ToList()))
            .SingleOrDefaultAsync(ct);

    public Task<bool> IsActiveAsync(Guid company, Guid branch, CancellationToken ct) =>
        db.Branches.AnyAsync(b => b.CompanyId == company && b.Id == branch && b.IsActive, ct);

    public async Task SaveAsync(ServiceRequest request, CancellationToken ct)
    {
        db.ServiceRequests.Add(request);
        await db.SaveChangesAsync(ct);
    }
}
