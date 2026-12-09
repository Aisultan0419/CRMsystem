using Microsoft.EntityFrameworkCore;

namespace CRMsystem.Data;

public sealed class CRMsystemDbContext(DbContextOptions<CRMsystemDbContext> options)
    : DbContext(options);
