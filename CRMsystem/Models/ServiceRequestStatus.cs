namespace CRMsystem.Models;

public enum ServiceRequestStatus
{
    New = 0,
    UnderReview = 1,
    InProcess = 2,
    RemotelySolved = 3,
    Rejected = 4,
    Closed = 5,
    AwaitingCustomer = 6,
    Scheduled = 7
}
