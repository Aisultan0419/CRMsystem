namespace CRMsystem.Models;

public sealed class Branch
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public required string Name { get; set; }
    public required string Address { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
}
