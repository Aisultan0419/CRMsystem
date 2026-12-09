using CRMsystem.Data;
using CRMsystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Repositories;

public sealed class UserRepository(CRMsystemDbContext dbContext) : IUserRepository
{
    public Task<List<User>> FindActiveByEmailAsync(string email, CancellationToken cancellationToken) =>
        dbContext.Users.AsNoTracking()
            .Where(user => user.Email == email && user.IsActive)
            .ToListAsync(cancellationToken);
}
