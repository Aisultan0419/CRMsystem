namespace CRMsystem.Models;

public sealed class ServiceRequestMedia
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid ServiceRequestId { get; set; }
    public required string ObjectKey { get; set; }
    public ServiceRequest ServiceRequest { get; set; } = null!;
}
