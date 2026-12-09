using CRMsystem.Models;

namespace CRMsystem.Repositories;

public interface IUserRepository
{
    Task<List<User>> FindActiveByEmailAsync(string email, CancellationToken cancellationToken);
}
