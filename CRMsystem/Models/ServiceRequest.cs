namespace CRMsystem.Models;

public sealed class ServiceRequest
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid BranchId { get; set; }
    public required string CustomerName { get; set; }
    public required string CustomerPhone { get; set; }
    public required string VehicleMake { get; set; }
    public required string VehicleModel { get; set; }
    public required string Description { get; set; }
    public ServiceRequestStatus Status { get; set; } = ServiceRequestStatus.New;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Branch Branch { get; set; } = null!;
    public ICollection<ServiceRequestMedia> Media { get; set; } = new List<ServiceRequestMedia>();
}
