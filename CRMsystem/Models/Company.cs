namespace CRMsystem.Models;

public class Company
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;
    public long LastServiceRequestNumber { get; set; }
}
