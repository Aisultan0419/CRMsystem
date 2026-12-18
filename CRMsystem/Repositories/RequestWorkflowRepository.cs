using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed record EmployeeChoice(Guid Id, string Name);
public sealed record BayChoice(Guid Id, int Number);
public sealed record RequestHistoryItem(Guid Id, ServiceRequestStatus Status, string? EmployeeName, string? Message,
    DateTimeOffset CreatedAt, ServiceProposalType? ProposalType, DateTimeOffset? PlannedStartAt, DateTimeOffset? PlannedEndAt);
public sealed record WorkflowView(ServiceRequestStatus Status, Guid? ProposalId, ServiceProposalType? ProposalType, DateTimeOffset? PlannedStartAt,
    DateTimeOffset? PlannedEndAt, Guid? ServiceBayId, bool HoldsBay, List<EmployeeChoice> Assigned, List<EmployeeChoice> Employees,
    List<BayChoice> Bays, List<RequestHistoryItem> Events);

public sealed class RequestWorkflowRepository(CRMsystemDbContext db, TimeProvider? timeProvider = null)
{
    public async Task<WorkflowView?> ReadAsync(Guid company, Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var view = await db.ServiceRequests.AsNoTracking().AsSplitQuery().Where(r => r.CompanyId == company && r.Id == id)
            .Select(r => new WorkflowView(r.Status, r.ProposalId, r.ProposalType, r.PlannedStartAt, r.PlannedEndAt, r.ServiceBayId,
                db.ServiceBays.Any(b => b.CompanyId == company && b.OccupiedByRequestId == id),
                r.Employees.OrderBy(e => e.Employee.FullName).Select(e => new EmployeeChoice(e.EmployeeId, e.Employee.FullName)).ToList(),
                db.Users.Where(u => u.CompanyId == company && u.IsActive).OrderBy(u => u.FullName).Select(u => new EmployeeChoice(u.Id, u.FullName)).ToList(),
                db.ServiceBays.Where(b => b.CompanyId == company && b.BranchId == r.BranchId && (b.IsActive || b.Id == r.ServiceBayId))
                    .OrderBy(b => b.Number).Select(b => new BayChoice(b.Id, b.Number)).ToList(),
                r.Events.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).Select(e => new RequestHistoryItem(e.Id, e.Status,
                    e.Employee == null ? null : e.Employee.FullName, e.Message, e.CreatedAt, e.ProposalType, e.PlannedStartAt, e.PlannedEndAt)).ToList()))
            .SingleOrDefaultAsync(ct);
        await transaction.CommitAsync(ct);
        return view;
    }

    public async Task<bool> ChangeAsync(Guid company, Guid id, Func<ServiceRequest, Task> change, CancellationToken ct,
        byte[]? clientTokenHash = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Invalid client secrets must not lock a real request before authentication.
        var query = clientTokenHash is null ? db.ServiceRequests.FromSql($"""
            SELECT * FROM "ServiceRequests" WHERE "CompanyId"={company} AND "Id"={id} FOR UPDATE
            """) : db.ServiceRequests.FromSql($"""
            SELECT * FROM "ServiceRequests" WHERE "CompanyId"={company} AND "Id"={id}
                AND "ClientTokenHash"={clientTokenHash} FOR UPDATE
            """);
        var request = (await query.ToListAsync(ct)).SingleOrDefault();
        if (request == null) return false;
        var previousStatus = request.Status;
        await change(request);
        if (request.Status != previousStatus)
            request.TerminalStatusAt = request.Status is ServiceRequestStatus.Closed or ServiceRequestStatus.RemotelySolved or ServiceRequestStatus.Rejected
                ? (timeProvider ?? TimeProvider.System).GetUtcNow() : null;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<ServiceBay?> LockBay(ServiceRequest r, Guid id, CancellationToken ct) =>
        (await db.ServiceBays.FromSql($"""
            SELECT * FROM "ServiceBays" WHERE "CompanyId"={r.CompanyId} AND "BranchId"={r.BranchId} AND "Id"={id} FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault();

    public Task<bool> HoldsBay(ServiceRequest r, CancellationToken ct) =>
        db.ServiceBays.AnyAsync(b => b.CompanyId == r.CompanyId && b.OccupiedByRequestId == r.Id, ct);

    public Task<bool> Overlaps(ServiceRequest r, Guid bay, CancellationToken ct) =>
        db.ServiceRequests.AnyAsync(x => x.CompanyId == r.CompanyId && x.Id != r.Id && x.ServiceBayId == bay
            && (x.Status == ServiceRequestStatus.Scheduled || x.Status == ServiceRequestStatus.InProcess)
            && x.PlannedStartAt < r.PlannedEndAt && r.PlannedStartAt < x.PlannedEndAt, ct);

    public async Task<int> LockEmployees(Guid company, Guid[] ids, CancellationToken ct) =>
        (await db.Users.FromSql($"""
            SELECT * FROM "Users" WHERE "CompanyId"={company} AND "IsActive" AND "Id"=ANY({ids}) ORDER BY "Id" FOR SHARE
            """).AsNoTracking().ToListAsync(ct)).Count;

    public async Task Assign(ServiceRequest r, Guid[] ids, CancellationToken ct)
    {
        await db.Entry(r).Collection(x => x.Employees).LoadAsync(ct);
        r.Employees.RemoveAll(e => !ids.Contains(e.EmployeeId));
        foreach (var id in ids.Except(r.Employees.Select(e => e.EmployeeId)).ToArray())
            r.Employees.Add(new() { CompanyId = r.CompanyId, ServiceRequestId = r.Id, EmployeeId = id });
    }
}
