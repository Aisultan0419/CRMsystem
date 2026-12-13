using CRMsystem.Data;
using CRMsystem.Services;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed class BranchRepository(CRMsystemDbContext db)
{
    private IQueryable<Branch> Active(Guid companyId) =>
        db.Branches.Where(b => b.CompanyId == companyId && b.IsActive);

    public Task<List<Branch>> ListAsync(Guid companyId, CancellationToken ct) =>
        Active(companyId).AsNoTracking().OrderBy(b => b.Name).ThenBy(b => b.Id).ToListAsync(ct);

    public Task<BranchProfile?> GetAsync(Guid companyId, Guid id, CancellationToken ct) =>
        Active(companyId).AsNoTracking().Where(b => b.Id == id)
            .Select(b => new BranchProfile(b.Id, b.CompanyId, b.Name, b.Address, b.Phone, b.IsActive,
                db.ServiceBays.Where(bay => bay.CompanyId == companyId && bay.BranchId == b.Id && bay.IsActive)
                    .OrderBy(bay => bay.Number).Select(bay => new BayInfo(bay.Id, bay.Number, bay.IsBusy,
                        db.ServiceRequests.Where(r => bay.IsBusy && r.CompanyId == companyId && r.BranchId == id
                                && r.Id == bay.OccupiedByRequestId)
                            .Select(r => new BayOccupant(r.Id, r.Number, r.VehicleMake, r.VehicleModel,
                                r.Status == ServiceRequestStatus.Closed)).FirstOrDefault())).ToList()))
            .SingleOrDefaultAsync(ct);

    public async Task AddAsync(Branch branch, IEnumerable<ServiceBay> bays, CancellationToken ct)
    {
        db.Branches.Add(branch);
        db.ServiceBays.AddRange(bays);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> EditBaysAsync(Guid companyId, Guid id,
        Func<Branch, List<ServiceBay>, (List<ServiceBay> Added, List<ServiceBay> Removed)> edit, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var branch = (await db.Branches.FromSql($"""
            SELECT * FROM "Branches" WHERE "CompanyId" = {companyId} AND "Id" = {id} AND "IsActive" FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault();
        if (branch is null) return false;
        var bays = await db.ServiceBays.FromSql($"""
            SELECT * FROM "ServiceBays" WHERE "CompanyId" = {companyId} AND "BranchId" = {id} FOR UPDATE
            """).ToListAsync(ct);
        var (added, removed) = edit(branch, bays);
        var removedIds = removed.Select(b => b.Id).ToArray();
        if (removedIds.Length > 0 && await db.ServiceRequests.AnyAsync(r => r.CompanyId == companyId
                && r.ServiceBayId.HasValue && removedIds.Contains(r.ServiceBayId.Value), ct))
            throw new BayConflictException("Бокс связан с заявкой и не может быть удалён.");
        db.ServiceBays.RemoveRange(removed);
        db.ServiceBays.AddRange(added);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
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
