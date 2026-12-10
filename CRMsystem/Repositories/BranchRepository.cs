using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed class BranchRepository(CRMsystemDbContext db)
{
    private IQueryable<Branch> Active(Guid companyId) =>
        db.Branches.Where(b => b.CompanyId == companyId && b.IsActive);

    public Task<List<Branch>> ListAsync(Guid companyId, CancellationToken ct) =>
        Active(companyId).AsNoTracking().OrderBy(b => b.Name).ThenBy(b => b.Id).ToListAsync(ct);

    public Task<Branch?> GetAsync(Guid companyId, Guid id, CancellationToken ct) =>
        Active(companyId).AsNoTracking().SingleOrDefaultAsync(b => b.Id == id, ct);

    public async Task AddAsync(Branch branch, CancellationToken ct)
    {
        db.Branches.Add(branch);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> UpdateAsync(Guid companyId, Guid id, string name, string address, string? phone, CancellationToken ct) =>
        await Active(companyId).Where(b => b.Id == id).ExecuteUpdateAsync(set => set
            .SetProperty(b => b.Name, name)
            .SetProperty(b => b.Address, address)
            .SetProperty(b => b.Phone, phone), ct) == 1;

    public async Task<bool> DeactivateAsync(Guid companyId, Guid id, CancellationToken ct) =>
        await Active(companyId).Where(b => b.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(b => b.IsActive, false), ct) == 1;
}
