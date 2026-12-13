namespace CRMsystem.Models;

public sealed class ServiceRequestEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid ServiceRequestId { get; set; }
    public Guid? EmployeeId { get; set; }
    public User? Employee { get; set; }
    public ServiceRequestStatus Status { get; set; }
    public string? ClientMessage { get; set; }
    public string? Message { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ServiceProposalType? ProposalType { get; set; }
    public DateTimeOffset? PlannedStartAt { get; set; }
    public DateTimeOffset? PlannedEndAt { get; set; }
}
