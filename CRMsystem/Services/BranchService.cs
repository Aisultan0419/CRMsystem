using CRMsystem.Models;
using CRMsystem.Repositories;

namespace CRMsystem.Services;

public sealed class BranchService(BranchRepository branches)
{
    public Task<List<Branch>> ListAsync(Guid companyId, CancellationToken ct) => branches.ListAsync(companyId, ct);

    public Task<Branch?> GetAsync(Guid companyId, Guid id, CancellationToken ct) => branches.GetAsync(companyId, id, ct);

    private static string? NormalizePhone(string? phone) => string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

    public async Task<Branch> CreateAsync(Guid companyId, string name, string address, string? phone, CancellationToken ct)
    {
        var branch = new Branch
        {
            Id = Guid.NewGuid(), CompanyId = companyId, Name = name.Trim(),
            Address = address.Trim(), Phone = NormalizePhone(phone)
        };
        await branches.AddAsync(branch, ct);
        return branch;
    }

    public Task<bool> UpdateAsync(Guid companyId, Guid id, string name, string address, string? phone, CancellationToken ct) =>
        branches.UpdateAsync(companyId, id, name.Trim(), address.Trim(), NormalizePhone(phone), ct);

    public Task<bool> DeleteAsync(Guid companyId, Guid id, CancellationToken ct) => branches.DeactivateAsync(companyId, id, ct);
}
