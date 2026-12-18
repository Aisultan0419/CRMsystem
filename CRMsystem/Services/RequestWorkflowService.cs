using CRMsystem.Models;
using CRMsystem.Repositories;
using static CRMsystem.Models.ServiceRequestStatus;

namespace CRMsystem.Services;

public sealed class WorkflowError(string message, bool conflict = false) : Exception(message)
{
    public bool Conflict => conflict;
}

public sealed class RequestWorkflowService(RequestWorkflowRepository repo)
{
    public Task<WorkflowView?> ReadAsync(Guid company, Guid id, CancellationToken ct) => repo.ReadAsync(company, id, ct);

    static void Require(ServiceRequest r, params ServiceRequestStatus[] statuses)
    {
        if (!statuses.Contains(r.Status)) throw new WorkflowError("Действие недоступно в текущем статусе заявки.", true);
    }

    static string Required(string? text) => !string.IsNullOrWhiteSpace(text) ? text.Trim()
        : throw new WorkflowError("Введите текст записи.");

    static void Record(ServiceRequest r, Guid? actor, string message, bool proposal = false, string? clientMessage = null, Guid? eventId = null)
    {
        r.Events.Add(new()
        {
            Id = eventId ?? Guid.NewGuid(),
            CompanyId = r.CompanyId,
            ServiceRequestId = r.Id,
            EmployeeId = actor,
            Status = r.Status,
            Message = message,
            ClientMessage = clientMessage,
            ProposalType = proposal ? r.ProposalType : null,
            PlannedStartAt = proposal ? r.PlannedStartAt : null,
            PlannedEndAt = proposal ? r.PlannedEndAt : null
        });
    }

    public void Review(ServiceRequest r, Guid actor)
    {
        if (r.Status != New) return;
        r.Status = UnderReview;
        Record(r, actor, "Начато рассмотрение заявки.", clientMessage: "Заявка на рассмотрении.");
    }

    public void Propose(ServiceRequest r, Guid actor, ServiceProposalType type, string? message, DateTimeOffset? start, DateTimeOffset? end)
    {
        Require(r, UnderReview);
        if (!Enum.IsDefined(type)) throw new WorkflowError("Неизвестный тип предложения.");
        if (type != ServiceProposalType.RemoteSolution && (start == null || end == null || end <= start))
            throw new WorkflowError("Укажите интервал: окончание должно быть позже начала.");
        var text = type == ServiceProposalType.RemoteSolution ? Required(message) : message?.Trim();
        r.ProposalId = Guid.NewGuid();
        r.ProposalType = type;
        r.PlannedStartAt = type == ServiceProposalType.RemoteSolution ? null : start?.ToUniversalTime();
        r.PlannedEndAt = type == ServiceProposalType.RemoteSolution ? null : end?.ToUniversalTime();
        r.Status = AwaitingCustomer;
        Record(r, actor, "Предложение сотрудника. " + text, true, text ?? "Предложение автосервиса", r.ProposalId);
    }

    async Task<ServiceBay> AvailableAssignment(ServiceRequest r, Guid bayId, bool checkTime, CancellationToken ct)
    {
        var bay = await repo.LockBay(r, bayId, ct);
        if (bay == null || !bay.IsActive) throw new WorkflowError("Выберите действующий бокс филиала.");
        if (checkTime && await repo.Overlaps(r, bayId, ct))
            throw new WorkflowError("На это время в боксе уже согласована другая заявка.", true);
        return bay;
    }

    public async Task Respond(ServiceRequest r, Guid? actor, Guid proposalId, bool accepted, string? message, CancellationToken ct)
    {
        if (proposalId == Guid.Empty || r.ProposalId != proposalId)
            throw new WorkflowError("Предложение изменилось. Проверьте актуальные условия.", true);
        Require(r, AwaitingCustomer);
        if (accepted && r.ProposalType != ServiceProposalType.RemoteSolution && r.ServiceBayId is Guid bay)
            await AvailableAssignment(r, bay, true, ct);
        r.Status = !accepted ? UnderReview : r.ProposalType == ServiceProposalType.RemoteSolution ? RemotelySolved : Scheduled;
        var outcome = accepted ? "Согласие" : "Отказ";
        var summary = actor.HasValue ? $"{outcome} клиента зафиксировал сотрудник." : $"{outcome} отправлен клиентом.";
        var entry = summary + " " + message?.Trim();
        Record(r, actor, entry.TrimEnd(), true, actor.HasValue ? summary : entry.TrimEnd());
        if (!accepted) ClearProposal(r);
    }

    static void ClearProposal(ServiceRequest r)
    {
        r.ProposalId = null;
        r.ProposalType = null;
        r.PlannedStartAt = null;
        r.PlannedEndAt = null;
    }

    public async Task Assign(ServiceRequest r, Guid actor, Guid[] ids, Guid? bay, CancellationToken ct)
    {
        Require(r, UnderReview, AwaitingCustomer, Scheduled);
        if (ids.Distinct().Count() != ids.Length || await repo.LockEmployees(r.CompanyId, ids, ct) != ids.Length)
            throw new WorkflowError("Выберите действующих сотрудников без повторов.");
        if (r.ServiceBayId != bay && await repo.HoldsBay(r, ct))
            throw new WorkflowError("Сначала освободите занятый заявкой бокс.", true);
        if (bay.HasValue) await AvailableAssignment(r, bay.Value, r.Status == Scheduled, ct);
        await repo.Assign(r, ids, ct);
        r.ServiceBayId = bay;
        Record(r, actor, "Обновлены назначения сотрудников и бокса.");
    }

    public async Task Start(ServiceRequest r, Guid actor, CancellationToken ct)
    {
        Require(r, Scheduled);
        if (r.ServiceBayId is Guid id)
        {
            var bay = await AvailableAssignment(r, id, false, ct);
            if (bay.IsBusy && bay.OccupiedByRequestId != r.Id) throw new WorkflowError("Бокс занят.", true);
            bay.IsBusy = true;
            bay.OccupiedByRequestId = r.Id;
        }
        r.Status = InProcess;
        Record(r, actor, "Работы начаты.", clientMessage: "Работы начаты.");
    }

    public void Complete(ServiceRequest r, Guid actor, string? message)
    {
        Require(r, InProcess);
        var diagnosis = r.ProposalType == ServiceProposalType.Diagnosis;
        r.Status = diagnosis ? UnderReview : Closed;
        Record(r, actor, (diagnosis ? "Результат диагностики: " : "Результат ремонта: ") + Required(message), true, diagnosis ? "Диагностика завершена." : "Ремонт завершён.");
        if (diagnosis) ClearProposal(r);
    }

    public async Task Release(ServiceRequest r, Guid actor, CancellationToken ct)
    {
        var bay = r.ServiceBayId is Guid id ? await repo.LockBay(r, id, ct) : null;
        if (bay == null || bay.OccupiedByRequestId != r.Id) throw new WorkflowError("Заявка не занимает бокс.", true);
        bay.IsBusy = false;
        bay.OccupiedByRequestId = null;
        Record(r, actor, $"Освобождён бокс № {bay.Number}.");
    }

    public void Reject(ServiceRequest r, Guid actor, string? reason)
    {
        Require(r, UnderReview, AwaitingCustomer, Scheduled);
        r.Status = Rejected;
        Record(r, actor, "Причина отклонения: " + Required(reason), clientMessage: "Автосервис отклонил заявку.");
    }

    public Task<bool> ChangeAsync(Guid company, Guid id, Func<ServiceRequest, Task> action, CancellationToken ct,
        byte[]? clientTokenHash = null) => repo.ChangeAsync(company, id, action, ct, clientTokenHash);
}
