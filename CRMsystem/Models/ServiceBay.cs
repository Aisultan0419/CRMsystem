namespace CRMsystem.Models;

public sealed class ServiceBay
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid BranchId { get; set; }
    public int Number { get; set; }
    public bool IsBusy { get; set; }
    public Guid? OccupiedByRequestId { get; set; }
    public bool IsActive { get; set; } = true;
}
