using CRMsystem.Models;
using CRMsystem.Repositories;

namespace CRMsystem.Services;

public sealed record BranchProfile(Guid Id, Guid CompanyId, string Name, string Address, string? Phone, bool IsActive, List<BayInfo> ServiceBays);
public sealed record BayOccupant(Guid Id, long Number, string VehicleMake, string VehicleModel, bool AwaitingDeparture);
public sealed record BayInfo(Guid Id, int Number, bool IsBusy, BayOccupant? Request);

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record BayChange(Guid? Id, int? Number, bool Delete = false);
public sealed class BayConflictException(string message) : Exception(message);

public sealed class BranchService(BranchRepository branches)
{
    public Task<List<Branch>> ListAsync(Guid companyId, CancellationToken ct) => branches.ListAsync(companyId, ct);

    public Task<BranchProfile?> GetAsync(Guid companyId, Guid id, CancellationToken ct) => branches.GetAsync(companyId, id, ct);

    private static string? NormalizePhone(string? phone) => string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

    public async Task<Branch> CreateAsync(Guid companyId, string name, string address, string? phone, int serviceBayCount, CancellationToken ct)
    {
        var branch = new Branch
        {
            Id = Guid.NewGuid(), CompanyId = companyId, Name = name.Trim(),
            Address = address.Trim(), Phone = NormalizePhone(phone)
        };
        await branches.AddAsync(branch, Enumerable.Range(1, serviceBayCount).Select(n => NewBay(branch, n)), ct);
        return branch;
    }

    public Task<bool> UpdateAsync(Guid companyId, Guid id, string name, string address, string? phone, CancellationToken ct) =>
        branches.UpdateAsync(companyId, id, name.Trim(), address.Trim(), NormalizePhone(phone), ct);

    private static ServiceBay NewBay(Branch branch, int number) => new()
    {
        Id = Guid.NewGuid(), CompanyId = branch.CompanyId, BranchId = branch.Id, Number = number
    };

    public Task<bool> ChangeBaysAsync(Guid companyId, Guid id, List<BayChange> changes, CancellationToken ct) =>
        branches.EditBaysAsync(companyId, id, (branch, bays) =>
        {
            if (changes.Count is 0 or > 1000)
                throw new BayConflictException("За один запрос можно изменить от 1 до 1000 боксов.");
            var additions = new List<ServiceBay>();
            var removals = new List<ServiceBay>();
            var last = bays.Select(b => b.Number).DefaultIfEmpty().Max();
            var seen = new HashSet<Guid>();
            foreach (var change in changes)
            {
                if (change is null) throw new BayConflictException("Некорректное изменение бокса.");
                if (change.Id is null)
                {
                    if (change.Delete || change.Number.HasValue || last == int.MaxValue)
                        throw new BayConflictException("Невозможно присвоить следующий номер бокса.");
                    additions.Add(NewBay(branch, ++last));
                    continue;
                }
                var bay = bays.FirstOrDefault(b => b.Id == change.Id && b.IsActive);
                if (bay is null || !seen.Add(bay.Id))
                    throw new BayConflictException("Бокс недоступен или указан дважды.");
                if (change.Delete)
                {
                    if (bay.IsBusy) throw new BayConflictException("Занятый бокс нельзя удалить.");
                    if (change.Number.HasValue) throw new BayConflictException("При удалении номер не указывается.");
                    removals.Add(bay);
                }
                else
                {
                    if (change.Number is not > 0 || bays.Concat(additions).Any(b => b.Id != bay.Id && b.Number == change.Number))
                        throw new BayConflictException("Укажите свободный положительный номер бокса.");
                    bay.Number = change.Number.Value;
                    last = Math.Max(last, bay.Number);
                }
            }
            return (additions, removals);
        }, ct);

    public Task<bool> DeleteAsync(Guid companyId, Guid id, CancellationToken ct) => branches.DeactivateAsync(companyId, id, ct);
}
