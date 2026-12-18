namespace CRMsystem.Models;

public sealed class ServiceRequest
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public byte[]? ClientTokenHash { get; set; }
    public Guid? ProposalId { get; set; }
    public long Number { get; set; }
    public Guid BranchId { get; set; }
    public ServiceProposalType? ProposalType { get; set; }
    public DateTimeOffset? PlannedStartAt { get; set; }
    public DateTimeOffset? PlannedEndAt { get; set; }
    public Guid? ServiceBayId { get; set; }
    public List<ServiceRequestEvent> Events { get; set; } = [];
    public List<ServiceRequestEmployee> Employees { get; set; } = [];
    public required string CustomerName { get; set; }
    public required string CustomerPhone { get; set; }
    public required string VehicleMake { get; set; }
    public required string VehicleModel { get; set; }
    public required string Description { get; set; }
    public ServiceRequestStatus Status { get; set; } = ServiceRequestStatus.New;
    public DateTimeOffset? TerminalStatusAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Branch Branch { get; set; } = null!;
    public ICollection<ServiceRequestMedia> Media { get; set; } = new List<ServiceRequestMedia>();
}
