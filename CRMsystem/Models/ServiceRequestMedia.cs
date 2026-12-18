namespace CRMsystem.Models;

public sealed class ServiceRequestMedia
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    // Null while a durably registered upload has not been attached to a saved request.
    public Guid? ServiceRequestId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public required string ObjectKey { get; set; }
    public ServiceRequest? ServiceRequest { get; set; }
}
