using CRMsystem.Data;
using CRMsystem.Models;
using CRMsystem.Services;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed class RequestRepository(CRMsystemDbContext db)
{
    public async Task<(List<RequestSummary> Items, int TotalCount)> ListAsync(Guid companyId, string? search,
        ServiceRequestStatus? status, Guid? branchId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.ServiceRequests.AsNoTracking().Where(r => r.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Treat SQL wildcard characters as literal search text.
            var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(r => EF.Functions.ILike(r.CustomerName, pattern, "\\")
                || EF.Functions.ILike(r.CustomerPhone, pattern, "\\")
                || EF.Functions.ILike(r.VehicleMake + " " + r.VehicleModel, pattern, "\\"));
        }
        if (status.HasValue) query = query.Where(r => r.Status == status.Value);
        if (branchId.HasValue) query = query.Where(r => r.BranchId == branchId.Value);
        var count = await query.CountAsync(ct);
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((int)((long)(page - 1) * pageSize)).Take(pageSize)
            .Select(r => new RequestSummary(r.Id, r.Number, r.CustomerName, r.CustomerPhone, r.VehicleMake, r.VehicleModel,
                new RequestBranch(r.Branch.Id, r.Branch.Name), r.Status, r.CreatedAt)).ToListAsync(ct);
        return (items, count);
    }

    public Task<List<RequestBranch>> BranchesAsync(Guid companyId, CancellationToken ct) =>
        db.Branches.AsNoTracking().Where(b => b.CompanyId == companyId)
            .OrderBy(b => b.Name).ThenBy(b => b.Id).Select(b => new RequestBranch(b.Id, b.Name)).ToListAsync(ct);

    public Task<ServiceRequest?> GetAsync(Guid companyId, Guid id, CancellationToken ct) =>
        db.ServiceRequests.AsNoTracking().Where(r => r.CompanyId == companyId && r.Id == id)
            .Include(r => r.Branch)
            .Include(r => r.Media.Where(m => m.CompanyId == companyId).OrderBy(m => m.Id))
            .SingleOrDefaultAsync(ct);

    // PostgreSQL locks and rechecks this predicate after any competing update, including client replies.
    // Updating only the hash avoids changing request data, status, assignments or history.
    public async Task<bool> ReplaceClientTokenAsync(Guid companyId, Guid id, Guid branchId,
        byte[]? previousHash, byte[] newHash, CancellationToken ct) =>
        await db.ServiceRequests.Where(r => r.CompanyId == companyId && r.Id == id
                && r.BranchId == branchId && r.ClientTokenHash == previousHash)
            .ExecuteUpdateAsync(update => update.SetProperty(r => r.ClientTokenHash, newHash), ct) == 1;
}
