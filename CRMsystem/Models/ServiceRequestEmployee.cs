namespace CRMsystem.Models;

public sealed class ServiceRequestEmployee
{
    public Guid CompanyId { get; set; }
    public Guid ServiceRequestId { get; set; }
    public Guid EmployeeId { get; set; }
    public User Employee { get; set; } = null!;
}
